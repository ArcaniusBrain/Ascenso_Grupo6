using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;

/// <summary>
/// Repositorio del agregado raíz Postulacion (DDD §9b).
/// </summary>
public interface IPostulacionRepository
{
    Task<Postulacion?> ObtenerPorIdAsync(Guid postulacionId, CancellationToken ct = default);

    Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(
        Guid postulanteId,
        CancellationToken ct = default);

    Task<IReadOnlyList<Postulacion>> ListarPorProgramasAsync(
        IReadOnlyCollection<Guid>? programasPermitidos = null,
        Guid? evaluadorUsuarioId = null,
        Guid? cicloId = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<Postulacion>> ListarRetiradasPorCicloAsync(
        Guid cicloId,
        CancellationToken ct = default);

    Task AgregarAsync(Postulacion postulacion, CancellationToken ct = default);

    Task<int> GuardarCambiosAsync(CancellationToken ct = default);
}
