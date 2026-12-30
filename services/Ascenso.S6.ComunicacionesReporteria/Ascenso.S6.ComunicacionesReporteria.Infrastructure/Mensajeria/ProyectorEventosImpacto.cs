using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Impacto;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

public enum ResultadoConsumoEvento
{
    PROCESADO = 1,
    DUPLICADO_OMITIDO = 2,
    EVENTO_NO_RELEVANTE = 3
}

/// <summary>
/// Proyector CQRS idempotente de S6 para reportes de impacto a donantes (RF-33, ADR-07, ADR-13):
/// alimenta el modelo de lectura (MongoDB cuando <c>LecturaMongo</c> está habilitado o EF Core en entornos sin MongoDB)
/// garantizando procesamiento efectivamente único mediante Inbox e idempotencia ante llegada fuera de orden.
/// </summary>
public sealed class ProyectorEventosImpacto
{
    public const string NombreConsumidor = "s6.proyeccion-impacto";
    public const string EventoPeriodoAbierto = "PeriodoAbierto.v1";
    public const string EventoPeriodoMarcadoActual = "PeriodoMarcadoActual.v1";
    public const string EventoAporteRegistrado = "AporteRegistrado.v1";
    public const string EventoPagoConfirmado = "PagoConfirmado.v1";
    public const string EventoPagoFallido = "PagoFallido.v1";
    public const string EventoPagoDevuelto = "PagoDevuelto.v1";

    public static readonly IReadOnlyList<string> EventosConsumidos =
    [
        EventoPeriodoAbierto,
        EventoPeriodoMarcadoActual,
        EventoAporteRegistrado,
        EventoPagoConfirmado,
        EventoPagoFallido,
        EventoPagoDevuelto
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IAlmacenProyeccionImpacto _almacen;
    private readonly IRelojNegocio _reloj;

    public ProyectorEventosImpacto(IAlmacenProyeccionImpacto almacen, IRelojNegocio reloj)
    {
        _almacen = almacen;
        _reloj = reloj;
    }

    public ProyectorEventosImpacto(ComunicacionesDbContext db, IRelojNegocio reloj)
        : this(new RepositorioProyeccionImpactoEfCore(db), reloj)
    {
    }

    public async Task<ResultadoConsumoEvento> ProcesarEventoAsync(
        Guid eventId,
        string eventType,
        string payloadJson,
        CancellationToken ct = default)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("EventId obligatorio para idempotencia Inbox.", nameof(eventId));
        }

        if (await _almacen.ExisteInboxAsync(NombreConsumidor, eventId, ct))
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        var tipoNormalizado = eventType.Trim();
        switch (tipoNormalizado)
        {
            case EventoPeriodoAbierto:
                await ProyectarPeriodoAbiertoAsync(payloadJson, ct);
                break;

            case EventoPeriodoMarcadoActual:
                await ProyectarPeriodoMarcadoActualAsync(payloadJson, ct);
                break;

            case EventoAporteRegistrado:
                await ProyectarAporteRegistradoAsync(payloadJson, ct);
                break;

            case EventoPagoConfirmado:
                await ProyectarPagoConfirmadoAsync(payloadJson, ct);
                break;

            case EventoPagoFallido:
                await ProyectarPagoFallidoAsync(payloadJson, ct);
                break;

            case EventoPagoDevuelto:
                await ProyectarPagoDevueltoAsync(payloadJson, ct);
                break;

            default:
                return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        await _almacen.RegistrarInboxAsync(NombreConsumidor, eventId, tipoNormalizado, _reloj.AhoraUtc, ct);
        await _almacen.GuardarCambiosSiAplicaAsync(ct);

        return ResultadoConsumoEvento.PROCESADO;
    }

    private async Task ProyectarPeriodoAbiertoAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<PeriodoAbiertoV1>(payloadJson);
        await _almacen.AsegurarPeriodoAsync(evento.CodigoPeriodo, ct);
    }

    private async Task ProyectarPeriodoMarcadoActualAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<PeriodoMarcadoActualV1>(payloadJson);

        await _almacen.AsegurarPeriodoAsync(evento.CodigoPeriodo, ct);

        if (!string.IsNullOrWhiteSpace(evento.CodigoPeriodoAnterior))
        {
            await _almacen.AsegurarPeriodoAsync(evento.CodigoPeriodoAnterior, ct);
        }
    }

    private async Task ProyectarAporteRegistradoAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<AporteRegistradoV1>(payloadJson);

        await _almacen.AsegurarPeriodoAsync(evento.CodigoPeriodo, ct);
        await _almacen.UpsertAporteAsync(
            evento.AporteId,
            evento.DonanteId,
            evento.NombreDonante,
            evento.ProgramaId,
            evento.CodigoPeriodo,
            evento.Monto,
            evento.Moneda,
            ct);
    }

    private async Task ProyectarPagoConfirmadoAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<PagoConfirmadoV1>(payloadJson);

        string codigoPeriodo;
        if (!string.IsNullOrWhiteSpace(evento.CodigoPeriodo))
        {
            codigoPeriodo = evento.CodigoPeriodo.Trim();
        }
        else
        {
            var periodoMasReciente = await _almacen.ObtenerPeriodoMasRecienteAsync(ct);
            var semestre = evento.FechaPago.Month <= 6 ? 1 : 2;
            codigoPeriodo = !string.IsNullOrWhiteSpace(periodoMasReciente)
                ? periodoMasReciente
                : $"{evento.FechaPago.Year}-{semestre}";
        }

        await _almacen.UpsertPagoConfirmadoAsync(
            evento.PagoId,
            evento.ProgramaId,
            codigoPeriodo,
            evento.Monto,
            evento.Moneda,
            ct);
    }

    private Task ProyectarPagoFallidoAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<PagoFallidoV1>(payloadJson);
        return _almacen.MarcarIncidenciaPagoAsync(
            evento.PagoId,
            EstadoDesembolsoProyectado.FALLIDO,
            evento.CodigoPeriodo,
            ct);
    }

    private Task ProyectarPagoDevueltoAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<PagoDevueltoV1>(payloadJson);
        return _almacen.MarcarIncidenciaPagoAsync(
            evento.PagoId,
            EstadoDesembolsoProyectado.DEVUELTO,
            evento.CodigoPeriodo,
            ct);
    }

    /// <summary>
    /// Deserializa tanto mensajes envueltos en <c>IntegrationEventEnvelope</c> (propiedad raíz <c>payload</c>,
    /// como los emitidos por S4) como JSON plano directo (emitidos por S2 o pruebas locales).
    /// </summary>
    internal static T DeserializarPayload<T>(string payloadJson) =>
        LectorEventoIntegracion.Deserializar<T>(payloadJson, JsonOptions);
}
