using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.S4.Becas.Infrastructure.Integracion;

/// <summary>
/// Adaptador HTTP privado S4 -> S2 (ADR-02, contracts/openapi-interno.yaml):
/// - <c>POST /internal/v1/fondos/reservas</c> (scope <c>fondos.reservar</c>)
/// - <c>POST /internal/v1/fondos/reservas/renovaciones</c> (scope <c>fondos.reservar</c>, solo el exceso sobre la duración original, RF-26)
/// - <c>POST /internal/v1/fondos/reservas/{reservaId}/liberar</c> (scope <c>fondos.liberar</c>)
/// Timeout de 3 s y sin reintentos (la idempotencia la da <c>operationId</c> en S2). Política fail closed.
/// </summary>
public sealed class ClienteReservasS2Http(
    HttpClient httpClient,
    IConfiguration configuration,
    IProveedorTokenServicio proveedorToken,
    ILogger<ClienteReservasS2Http> logger) : IClienteReservasS2
{
    public const string ClaveBaseUrl = "ServiciosInternos:S2CatalogoBaseUrl";
    public const string RutaReservar = "/internal/v1/fondos/reservas";
    public const string RutaReservarRenovacion = "/internal/v1/fondos/reservas/renovaciones";
    public const string ScopeReservar = "fondos.reservar";
    public const string ScopeLiberar = "fondos.liberar";
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<ResultadoReservaS2> ReservarOfertaAsync(
        Guid programaId,
        Guid postulacionId,
        Guid cicloId,
        Guid operationId,
        string? codigoPeriodo,
        CancellationToken ct = default)
    {
        var cuerpo = new SolicitudReservaS2(programaId, postulacionId, cicloId, operationId, codigoPeriodo);
        return EnviarAsync(RutaReservar, ScopeReservar, cuerpo, operationId, "reservar presupuesto", ct);
    }

    public Task<ResultadoReservaS2> ReservarRenovacionAsync(
        Guid programaId,
        Guid becaId,
        string codigoPeriodo,
        decimal monto,
        string moneda,
        Guid operationId,
        CancellationToken ct = default)
    {
        var cuerpo = new SolicitudReservaRenovacionS2(programaId, becaId, codigoPeriodo, monto, moneda, operationId);
        return EnviarAsync(
            RutaReservarRenovacion,
            ScopeReservar,
            cuerpo,
            operationId,
            "reservar la renovación",
            ct,
            TraducirErrorRenovacion);
    }

    /// <summary>
    /// Traduce el rechazo de S2 al reservar una renovación (RF-26): sin disponible → literal de HU-26.2 FA-2;
    /// reserva duplicada para la beca y el periodo → solicitud duplicada.
    /// </summary>
    private static ExcepcionDeDominio? TraducirErrorRenovacion(HttpStatusCode estado, string? codigo, string? detalle) =>
        (estado, codigo) switch
        {
            (HttpStatusCode.Conflict, "RESERVA_DUPLICADA") => new ExcepcionDeDominio(
                detalle ?? "Ya existe una reserva de renovación para esta beca en este periodo.",
                "SOLICITUD_RENOVACION_DUPLICADA"),
            (HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity, _) when codigo is not "CONCURRENCIA_PRESUPUESTO" =>
                new ExcepcionDeDominio(MensajesBeca.ProgramaSinPresupuestoParaRenovar, "PRESUPUESTO_RENOVACION_INSUFICIENTE"),
            _ => null
        };

    public Task<ResultadoReservaS2> LiberarReservaAsync(
        Guid reservaId,
        Guid operationId,
        string motivo,
        CancellationToken ct = default)
    {
        var ruta = $"/internal/v1/fondos/reservas/{reservaId:D}/liberar";
        var cuerpo = new SolicitudLiberacionS2(operationId, motivo);
        return EnviarAsync(ruta, ScopeLiberar, cuerpo, operationId, "liberar reserva", ct);
    }

    private async Task<ResultadoReservaS2> EnviarAsync<TBody>(
        string ruta,
        string scope,
        TBody cuerpo,
        Guid operationId,
        string accion,
        CancellationToken ct,
        Func<HttpStatusCode, string?, string?, ExcepcionDeDominio?>? traducirError = null)
    {
        var baseUrl = configuration[ClaveBaseUrl]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            logger.LogError("No está configurada {Clave}; no se puede {Accion} en S2 (fail closed).", ClaveBaseUrl, accion);
            throw NoDisponible();
        }

        var token = await proveedorToken.ObtenerTokenAsync(scope, ProveedorTokenServicioKeycloak.ClaveTokenEstaticoS2, ct);
        if (string.IsNullOrWhiteSpace(token))
        {
            logger.LogError("S4 no tiene token de servicio para {Scope}; no se puede {Accion} en S2 (fail closed).", scope, accion);
            throw NoDisponible();
        }

        HttpResponseMessage respuesta;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Timeout);

            using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}{ruta}")
            {
                Content = JsonContent.Create(cuerpo, options: JsonOptions)
            };
            solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            respuesta = await httpClient.SendAsync(solicitud, cts.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("S2 no respondió al {Accion} (op {OperationId}): {Tipo}.", accion, operationId, ex.GetType().Name);
            throw NoDisponible();
        }

        using (respuesta)
        {
            if (respuesta.StatusCode == HttpStatusCode.OK)
            {
                var dto = await LeerAsync<ResultadoReservaS2>(respuesta, ct);
                if (dto is not null)
                {
                    return dto;
                }

                throw NoDisponible();
            }

            var problema = await LeerAsync<ProblemaS2>(respuesta, ct);
            if (traducirError?.Invoke(respuesta.StatusCode, problema?.Code, problema?.Detail) is { } traducida)
            {
                throw traducida;
            }

            var detalle = !string.IsNullOrWhiteSpace(problema?.Detail)
                ? problema.Detail!
                : "El presupuesto o cupo disponible del programa no es suficiente para emitir la oferta.";

            switch (respuesta.StatusCode)
            {
                case HttpStatusCode.Conflict:
                case HttpStatusCode.UnprocessableEntity:
                    throw new ExcepcionDeDominio(detalle, "PRESUPUESTO_O_CUPO_INSUFICIENTE");

                case HttpStatusCode.NotFound:
                    throw new ExcepcionDeDominio(detalle, "PROGRAMA_NO_ENCONTRADO");

                default:
                    logger.LogWarning(
                        "S2 respondió {Estado} al {Accion} (op {OperationId}, fail closed).",
                        (int)respuesta.StatusCode,
                        accion,
                        operationId);
                    throw NoDisponible();
            }
        }
    }

    private static ExcepcionDeDominio NoDisponible() =>
        new("El servicio de presupuesto y cupos no está disponible en este momento. Intenta de nuevo.", "RESERVA_S2_NO_DISPONIBLE");

    private static async Task<T?> LeerAsync<T>(HttpResponseMessage respuesta, CancellationToken ct)
    {
        try
        {
            return await respuesta.Content.ReadFromJsonAsync<T>(JsonOptions, ct);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private sealed record SolicitudReservaS2(
        Guid ProgramaId,
        Guid PostulacionId,
        Guid CicloId,
        Guid OperationId,
        string? CodigoPeriodo);

    private sealed record SolicitudReservaRenovacionS2(
        Guid ProgramaId,
        Guid BecaId,
        string CodigoPeriodo,
        decimal MontoSolicitado,
        string Moneda,
        Guid OperationId);

    private sealed record SolicitudLiberacionS2(
        Guid OperationId,
        string Motivo);

    private sealed record ProblemaS2(string? Title, string? Detail, string? Code);
}
