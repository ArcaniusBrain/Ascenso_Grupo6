using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.Trazabilidad;

namespace Ascenso.S4.Becas.Domain.Repositorios;

/// <summary>Repositorio del agregado <see cref="Beca"/> con tramos, suspensiones, desembolsos y pagos (DDD_v3.3 §11b).</summary>
public interface IBecaRepository
{
    Task<Beca?> ObtenerPorIdAsync(Guid becaId, CancellationToken ct = default);

    Task<Beca?> ObtenerPorDesembolsoIdAsync(Guid desembolsoId, CancellationToken ct = default);

    /// <summary>Beca dueña de la solicitud de renovación con esa reserva de S2 (vínculo ADR-26, RF-26).</summary>
    Task<Beca?> ObtenerPorReservaRenovacionAsync(Guid reservaId, CancellationToken ct = default);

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

    Task<bool> ExisteDecisionConOperacionAsync(
        TipoDecision tipo,
        TipoSujeto tipoSujeto,
        Guid sujetoId,
        Guid operationId,
        CancellationToken ct = default);
}
