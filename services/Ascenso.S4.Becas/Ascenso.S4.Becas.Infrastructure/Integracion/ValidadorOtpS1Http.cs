using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.SharedKernel.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.S4.Becas.Infrastructure.Integracion;

/// <summary>
/// Adaptador de <see cref="IValidadorOtp"/> hacia la frontera privada de S1
/// (<c>POST /internal/v1/otp/validar-y-consumir</c>, contracts/openapi-interno.yaml; llamada n.º 3 de la lista cerrada).
/// Timeout de 3 s y sin reintentos (consume el código; la idempotencia la da <c>operationId</c> en S1). Fail closed:
/// ante timeout, 5xx o falta de configuración la revocación no procede. Nunca registra el token ni el código.
/// </summary>
public sealed class ValidadorOtpS1Http(
    HttpClient httpClient,
    IConfiguration configuration,
    IProveedorTokenServicio proveedorToken,
    ILogger<ValidadorOtpS1Http> logger) : IValidadorOtp
{
    public const string ClaveBaseUrl = "ServiciosInternos:S1IdentidadBaseUrl";
    public const string Ruta = "/internal/v1/otp/validar-y-consumir";
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    // S1 deserializa TipoOperacionSensible con las opciones web por defecto (valor numérico).
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task ValidarYConsumirAsync(
        Guid usuarioId,
        TipoOperacionSensible operacion,
        Guid recursoId,
        Guid challengeId,
        string codigo,
        Guid operationId,
        CancellationToken ct = default)
    {
        var baseUrl = configuration[ClaveBaseUrl]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            logger.LogError("No está configurada {Clave}; no se puede validar el código de un solo uso (fail closed).", ClaveBaseUrl);
            throw ErroresOtp.NoDisponible();
        }

        var token = await proveedorToken.ObtenerTokenAsync(ct);
        if (string.IsNullOrWhiteSpace(token))
        {
            logger.LogError("S4 no tiene token de servicio para S1; no se puede validar el código de un solo uso (fail closed).");
            throw ErroresOtp.NoDisponible();
        }

        var cuerpo = new SolicitudOtpInterna(usuarioId, operacion, recursoId.ToString("D"), challengeId, codigo, operationId);

        HttpResponseMessage respuesta;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(Timeout);

            using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}{Ruta}")
            {
                Content = JsonContent.Create(cuerpo, options: JsonOptions)
            };
            solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            respuesta = await httpClient.SendAsync(solicitud, cts.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning("S1 no respondió al validar el código de la operación {OperationId}: {Tipo}.", operationId, ex.GetType().Name);
            throw ErroresOtp.NoDisponible();
        }

        using (respuesta)
        {
            switch (respuesta.StatusCode)
            {
                case HttpStatusCode.OK:
                    var resultado = await LeerAsync<RespuestaOtpInterna>(respuesta, ct);
                    if (resultado is { Consumido: true })
                    {
                        return;
                    }

                    throw ErroresOtp.Invalido();

                case HttpStatusCode.UnprocessableEntity:
                case HttpStatusCode.Conflict:
                    throw ErroresOtp.Invalido();

                case HttpStatusCode.TooManyRequests:
                    var problema = await LeerAsync<ProblemaS1>(respuesta, ct);
                    throw ErroresOtp.Bloqueado(problema?.Detail);

                default:
                    logger.LogWarning(
                        "S1 respondió {Estado} al validar el código de la operación {OperationId} (fail closed).",
                        (int)respuesta.StatusCode,
                        operationId);
                    throw ErroresOtp.NoDisponible();
            }
        }
    }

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

    private sealed record SolicitudOtpInterna(
        Guid UsuarioId,
        TipoOperacionSensible Operacion,
        string RecursoId,
        Guid ChallengeId,
        string Codigo,
        Guid OperationId);

    private sealed record RespuestaOtpInterna(bool Consumido, Guid ChallengeId);

    private sealed record ProblemaS1(string? Detail);
}
