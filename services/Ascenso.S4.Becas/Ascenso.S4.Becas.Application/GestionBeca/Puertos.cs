using Ascenso.S4.Becas.Domain.Becas;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;

namespace Ascenso.S4.Becas.Application.GestionBeca;

/// <summary>
/// Actor autenticado resuelto en el borde HTTP de S4 (claims o cabeceras X-Actor-* detrás de YARP).
/// </summary>
public sealed record ActorActual(
    Guid UsuarioId,
    string Rol,
    IReadOnlyCollection<Guid>? ProgramasAsignados = null,
    string? Cedula = null);

/// <summary>Repositorio del agregado <see cref="Beca"/> con sus tramos y suspensiones (DDD_v3.3 §11b).</summary>
public interface IBecaRepository
{
    Task<Beca?> ObtenerPorIdAsync(Guid becaId, CancellationToken ct = default);

    /// <summary>
    /// Becas suspendidas cuya suspensión vigente tiene fecha de revisión igual o anterior a <paramref name="hoyCaracas"/>
    /// y todavía no avisó al coordinador (HU-21.3).
    /// </summary>
    Task<IReadOnlyList<Guid>> ListarIdsConRevisionAlcanzadaAsync(DateOnly hoyCaracas, CancellationToken ct = default);

    /// <summary>
    /// Indica si la beca ya tiene una decisión REVOCACION confirmada con ese <paramref name="operationId"/> como
    /// CorrelationId: el comando de revocación es idempotente por operationId (SEGURIDAD_INTERSERVICIOS §OTP).
    /// </summary>
    Task<bool> ExisteRevocacionConOperacionAsync(Guid becaId, Guid operationId, CancellationToken ct = default);
}

/// <summary>Proyección local de personas en S4, sin datos socioeconómicos (RF-18).</summary>
public interface IReferenciaPersonasBeca
{
    Task<string?> ObtenerCedulaAsync(Guid personaId, CancellationToken ct = default);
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
