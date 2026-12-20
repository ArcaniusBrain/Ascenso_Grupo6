using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;

/// <summary>
/// Contrato de escritura idempotente usado por <c>ProyectorEstadoFinanciero</c> sobre las colecciones <c>ef_*</c>.
/// Permite probar la lógica de proyección y desorden tanto en memoria como sobre MongoDB real.
/// </summary>
public interface IEscritorProyeccionEstadoFinanciero
{
    Task<bool> ExisteInboxAsync(string idInbox, CancellationToken ct = default);

    Task RegistrarInboxAsync(string idInbox, string consumidor, Guid eventId, string eventType, DateTime procesadoEnUtc, CancellationToken ct = default);

    Task UpsertAporteAsync(Guid aporteId, Guid programaId, string codigoPeriodo, decimal monto, string moneda, DateTime registradoEnUtc, CancellationToken ct = default);

    Task UpsertOfertaEmitidaAsync(Guid ofertaId, Guid programaId, decimal montoTotalReservado, string moneda, DateTime ocurridoEnUtc, CancellationToken ct = default);

    Task MarcarOfertaFinalAsync(Guid ofertaId, Guid programaId, EstadoOfertaFinanciera estadoFinal, decimal montoTotal, string moneda, DateTime ocurridoEnUtc, CancellationToken ct = default);

    Task AgregarTransicionBecaAsync(Guid becaId, Guid programaId, Guid eventId, EstadoBecaFinanciera estado, DateTime ocurridoEnUtc, decimal? montoNoDesembolsadoRevocado, string? moneda, CancellationToken ct = default);

    Task UpsertRenovacionSolicitadaAsync(Guid solicitudRenovacionId, Guid becaId, Guid programaId, string codigoPeriodo, bool excedeDuracionOriginal, decimal monto, string moneda, CancellationToken ct = default);

    Task MarcarRenovacionFinalAsync(Guid solicitudRenovacionId, Guid becaId, Guid programaId, string codigoPeriodo, bool excedeDuracionOriginal, decimal monto, string moneda, EstadoRenovacionFinanciera estadoFinal, CancellationToken ct = default);

    Task UpsertPagoConfirmadoAsync(
        Guid pagoId,
        Guid becaId,
        Guid programaId,
        decimal monto,
        string moneda,
        CancellationToken ct = default,
        Guid? desembolsoId = null,
        DateOnly? fechaPago = null,
        string? destinatario = null,
        string? codigoPeriodo = null);

    Task MarcarIncidenciaPagoAsync(Guid pagoId, Guid becaId, string incidencia, CancellationToken ct = default);
}
