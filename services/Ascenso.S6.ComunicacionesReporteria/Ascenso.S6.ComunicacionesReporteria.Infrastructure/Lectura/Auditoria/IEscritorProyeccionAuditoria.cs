namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;

/// <summary>
/// Contrato de escritura append-only e idempotente para <c>ProyectorAuditoriaDecisiones</c> (RF-36, design D2–D3).
/// No expone operaciones de actualización ni borrado sobre <c>aud_decisiones</c>.
/// </summary>
public interface IEscritorProyeccionAuditoria
{
    Task<bool> ExisteInboxAsync(string idInbox, CancellationToken ct = default);

    Task RegistrarInboxAsync(
        string idInbox,
        string consumidor,
        Guid eventId,
        string eventType,
        DateTime procesadoEnUtc,
        CancellationToken ct = default);

    Task InsertarDecisionSiNoExisteAsync(DecisionAuditoriaDocumento documento, CancellationToken ct = default);
}
