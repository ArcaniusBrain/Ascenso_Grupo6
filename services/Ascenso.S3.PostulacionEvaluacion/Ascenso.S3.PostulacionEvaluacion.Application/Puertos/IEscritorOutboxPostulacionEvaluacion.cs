namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Puerto de Application para registrar eventos de integración en el Outbox de S3
/// dentro de la misma transacción de escritura del agregado (ADR-13).
/// </summary>
public interface IEscritorOutboxPostulacionEvaluacion
{
    Task RegistrarEventoAsync<TEvento>(
        Guid eventId,
        string eventType,
        int schemaVersion,
        TEvento payload,
        Guid correlationId,
        Guid causationId,
        DateTimeOffset occurredAtUtc,
        CancellationToken ct = default);
}
