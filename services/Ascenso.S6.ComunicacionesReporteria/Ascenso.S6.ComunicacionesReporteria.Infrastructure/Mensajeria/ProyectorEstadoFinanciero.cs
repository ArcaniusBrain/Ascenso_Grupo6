using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;
using Ascenso.SharedKernel.Tiempo;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

/// <summary>
/// Proyector idempotente y tolerante a desorden de llegada del estado financiero por programa
/// (RF-23, HU-23.1, design D2–D3). Escribe primero el efecto idempotente y luego la marca Inbox en <c>ef_inbox</c>.
/// </summary>
public sealed class ProyectorEstadoFinanciero
{
    public const string NombreConsumidor = "s6.estado-financiero";

    public const string EventoAporteRegistrado = "AporteRegistrado.v1";
    public const string EventoOfertaEmitida = "OfertaEmitida.v1";
    public const string EventoOfertaAceptada = "OfertaAceptada.v1";
    public const string EventoOfertaRechazada = "OfertaRechazada.v1";
    public const string EventoOfertaExpirada = "OfertaExpirada.v1";
    public const string EventoBecaActivada = "BecaActivada.v1";
    public const string EventoBecaSuspendida = "BecaSuspendida.v1";
    public const string EventoBecaInactivada = "BecaInactivada.v1";
    public const string EventoBecaRevocada = "BecaRevocada.v1";
    public const string EventoRenovacionSolicitada = "RenovacionSolicitada.v1";
    public const string EventoRenovacionAprobada = "RenovacionAprobada.v1";
    public const string EventoRenovacionRechazada = "RenovacionRechazada.v1";
    public const string EventoPagoConfirmado = "PagoConfirmado.v1";
    public const string EventoPagoFallido = "PagoFallido.v1";
    public const string EventoPagoDevuelto = "PagoDevuelto.v1";

    /// <summary>Los 15 eventos v1 que consume la cola durable <c>s6.estado-financiero</c>.</summary>
    public static readonly IReadOnlyList<string> EventosConsumidos =
    [
        EventoAporteRegistrado,
        EventoOfertaEmitida,
        EventoOfertaAceptada,
        EventoOfertaRechazada,
        EventoOfertaExpirada,
        EventoBecaActivada,
        EventoBecaSuspendida,
        EventoBecaInactivada,
        EventoBecaRevocada,
        EventoRenovacionSolicitada,
        EventoRenovacionAprobada,
        EventoRenovacionRechazada,
        EventoPagoConfirmado,
        EventoPagoFallido,
        EventoPagoDevuelto
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IEscritorProyeccionEstadoFinanciero _escritor;
    private readonly IRelojNegocio _reloj;

    public ProyectorEstadoFinanciero(IEscritorProyeccionEstadoFinanciero escritor, IRelojNegocio reloj)
    {
        _escritor = escritor;
        _reloj = reloj;
    }

    public async Task<ResultadoConsumoEvento> ProcesarEventoAsync(
        Guid eventId,
        string eventType,
        string payloadJson,
        DateTimeOffset ocurridoEnUtc,
        CancellationToken ct = default)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("EventId obligatorio para idempotencia Inbox.", nameof(eventId));
        }

        var tipo = (eventType ?? string.Empty).Trim();
        if (!EventosConsumidos.Contains(tipo))
        {
            return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        var idInbox = $"{NombreConsumidor}:{eventId}";
        if (await _escritor.ExisteInboxAsync(idInbox, ct))
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        var instante = ocurridoEnUtc.UtcDateTime;
        switch (tipo)
        {
            case EventoAporteRegistrado:
                var aporte = Leer<AporteRegistradoV1>(payloadJson);
                await _escritor.UpsertAporteAsync(
                    aporte.AporteId, aporte.ProgramaId, aporte.CodigoPeriodo, aporte.Monto, aporte.Moneda,
                    aporte.RegistradoEnUtc.UtcDateTime, ct);
                break;

            case EventoOfertaEmitida:
                var emitida = Leer<OfertaEmitidaV1>(payloadJson);
                await _escritor.UpsertOfertaEmitidaAsync(
                    emitida.OfertaId, emitida.ProgramaId, emitida.MontoTotalReservado, emitida.Moneda, instante, ct);
                break;

            case EventoOfertaAceptada:
                var aceptada = Leer<OfertaAceptadaV1>(payloadJson);
                await _escritor.MarcarOfertaFinalAsync(
                    aceptada.OfertaId, aceptada.ProgramaId, EstadoOfertaFinanciera.ACEPTADA, aceptada.MontoTotal,
                    aceptada.Moneda, instante, ct);
                break;

            case EventoOfertaRechazada:
                var rechazada = Leer<OfertaRechazadaV1>(payloadJson);
                await _escritor.MarcarOfertaFinalAsync(
                    rechazada.OfertaId, rechazada.ProgramaId, EstadoOfertaFinanciera.RECHAZADA, rechazada.MontoLiberado,
                    rechazada.Moneda, instante, ct);
                break;

            case EventoOfertaExpirada:
                var expirada = Leer<OfertaExpiradaV1>(payloadJson);
                await _escritor.MarcarOfertaFinalAsync(
                    expirada.OfertaId, expirada.ProgramaId, EstadoOfertaFinanciera.EXPIRADA, expirada.MontoLiberado,
                    expirada.Moneda, instante, ct);
                break;

            case EventoBecaActivada:
                var activada = Leer<BecaActivadaV1>(payloadJson);
                await _escritor.AgregarTransicionBecaAsync(
                    activada.BecaId, activada.ProgramaId, eventId, EstadoBecaFinanciera.Activa, instante,
                    montoNoDesembolsadoRevocado: null, moneda: null, ct);
                break;

            case EventoBecaSuspendida:
                var suspendida = Leer<BecaSuspendidaV1>(payloadJson);
                await _escritor.AgregarTransicionBecaAsync(
                    suspendida.BecaId, suspendida.ProgramaId, eventId, EstadoBecaFinanciera.Suspendida, instante,
                    montoNoDesembolsadoRevocado: null, moneda: null, ct);
                break;

            case EventoBecaInactivada:
                var inactivada = Leer<BecaInactivadaV1>(payloadJson);
                await _escritor.AgregarTransicionBecaAsync(
                    inactivada.BecaId, inactivada.ProgramaId, eventId, EstadoBecaFinanciera.Inactiva, instante,
                    montoNoDesembolsadoRevocado: null, moneda: null, ct);
                break;

            case EventoBecaRevocada:
                var revocada = Leer<BecaRevocadaV1>(payloadJson);
                await _escritor.AgregarTransicionBecaAsync(
                    revocada.BecaId, revocada.ProgramaId, eventId, EstadoBecaFinanciera.Revocada, instante,
                    revocada.MontoNoDesembolsado, revocada.Moneda, ct);
                break;

            case EventoRenovacionSolicitada:
                var rSolicitada = Leer<RenovacionSolicitadaV1>(payloadJson);
                await _escritor.UpsertRenovacionSolicitadaAsync(
                    rSolicitada.SolicitudRenovacionId, rSolicitada.BecaId, rSolicitada.ProgramaId,
                    rSolicitada.CodigoPeriodo, rSolicitada.ExcedeDuracionOriginal, rSolicitada.Monto,
                    rSolicitada.Moneda, ct);
                break;

            case EventoRenovacionAprobada:
                var rAprobada = Leer<RenovacionAprobadaV1>(payloadJson);
                await _escritor.MarcarRenovacionFinalAsync(
                    rAprobada.SolicitudRenovacionId, rAprobada.BecaId, rAprobada.ProgramaId,
                    rAprobada.CodigoPeriodo, rAprobada.ExcedeDuracionOriginal, rAprobada.Monto,
                    rAprobada.Moneda, EstadoRenovacionFinanciera.APROBADA, ct);
                break;

            case EventoRenovacionRechazada:
                var rRechazada = Leer<RenovacionRechazadaV1>(payloadJson);
                await _escritor.MarcarRenovacionFinalAsync(
                    rRechazada.SolicitudRenovacionId, rRechazada.BecaId, rRechazada.ProgramaId,
                    rRechazada.CodigoPeriodo, rRechazada.ExcedeDuracionOriginal, rRechazada.Monto,
                    rRechazada.Moneda, EstadoRenovacionFinanciera.RECHAZADA, ct);
                break;

            case EventoPagoConfirmado:
                var pago = Leer<PagoConfirmadoV1>(payloadJson);
                await _escritor.UpsertPagoConfirmadoAsync(
                    pago.PagoId,
                    pago.BecaId,
                    pago.ProgramaId,
                    pago.Monto,
                    pago.Moneda,
                    ct,
                    pago.DesembolsoId,
                    pago.FechaPago,
                    pago.Destinatario,
                    pago.CodigoPeriodo);
                break;

            case EventoPagoFallido:
                var fallido = Leer<PagoFallidoV1>(payloadJson);
                await _escritor.MarcarIncidenciaPagoAsync(fallido.PagoId, fallido.BecaId, "FALLIDO", ct);
                break;

            case EventoPagoDevuelto:
                var devuelto = Leer<PagoDevueltoV1>(payloadJson);
                await _escritor.MarcarIncidenciaPagoAsync(devuelto.PagoId, devuelto.BecaId, "DEVUELTO", ct);
                break;
        }

        await _escritor.RegistrarInboxAsync(idInbox, NombreConsumidor, eventId, tipo, _reloj.AhoraUtc.UtcDateTime, ct);
        return ResultadoConsumoEvento.PROCESADO;
    }

    /// <summary>Acepta el sobre IntegrationEventEnvelope (S4, S5) o el evento solo (S2, S3).</summary>
    private static T Leer<T>(string payloadJson) =>
        LectorEventoIntegracion.Deserializar<T>(payloadJson, JsonOptions);
}
