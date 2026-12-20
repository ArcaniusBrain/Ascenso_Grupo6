using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;

namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>Proyección local de personas en S4, sin datos socioeconómicos (RF-18).</summary>
public interface IReferenciaPersonasBeca
{
    Task<string?> ObtenerCedulaAsync(Guid personaId, CancellationToken ct = default);
}

/// <summary>
/// Nombres y cédula del resumen de la beca, leídos de las proyecciones locales de S4 (programas y personas, ADR-05).
/// Cada dato es nulo si la proyección todavía no lo tiene.
/// </summary>
public sealed record ReferenciasResumenBecaDto(
    string? NombrePrograma,
    string? NombreTitular,
    string? CedulaTitular);

/// <summary>Consulta las proyecciones locales que necesita el resumen de la beca (design §5).</summary>
public interface IConsultaReferenciasResumenBeca
{
    Task<ReferenciasResumenBecaDto> ObtenerAsync(Guid programaId, Guid postulanteId, CancellationToken ct = default);
}

/// <summary>Evento de integración que se escribe en el Outbox junto con el cambio del agregado (ADR-13).</summary>
public sealed record EventoIntegracionSaliente(
    string EventType,
    int SchemaVersion,
    Guid AggregateId,
    object Payload,
    Guid CorrelationId,
    DateTimeOffset OccurredAtUtc);

/// <summary>
/// Confirma en una sola transacción local el agregado modificado, su <see cref="RegistroDecision"/> y sus
/// mensajes de Outbox (ADR-12, D-6). Lanza <see cref="ExcepcionConflictoConcurrencia"/> si la versión cambió.
/// </summary>
public interface IUnidadTrabajoBecas
{
    Task ConfirmarDecisionAsync(
        RegistroDecision registro,
        IReadOnlyCollection<EventoIntegracionSaliente> eventos,
        CancellationToken ct = default);

    /// <summary>Confirma un cambio que no es una decisión (por ejemplo, la marca de aviso de revisión, HU-21.3).</summary>
    Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default);
}

/// <summary>Otro usuario o proceso modificó la beca entre la lectura y la escritura (ADR-16, ADR-25).</summary>
public sealed class ExcepcionConflictoConcurrencia(Exception? causa = null)
    : ExcepcionDeDominio(MensajeConflicto, "CONCURRENCIA_BECA")
{
    public const string MensajeConflicto = "La beca fue modificada por otro usuario. Recarga e intenta nuevamente.";

    public Exception? Causa { get; } = causa;
}
