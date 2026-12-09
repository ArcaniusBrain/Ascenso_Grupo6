using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;

/// <summary>
/// Repositorio del agregado raíz Postulante (DDD §9b, ADR-30).
/// </summary>
public interface IPostulanteRepository
{
    Task<Postulante?> ObtenerPorIdAsync(Guid postulanteId, CancellationToken ct = default);

    Task<Postulante?> ObtenerPorCedulaAsync(string cedulaNormalizada, CancellationToken ct = default);

    Task<bool> ExisteCedulaAsync(
        string cedulaNormalizada,
        Guid? excluirPostulanteId = null,
        CancellationToken ct = default);

    Task AgregarAsync(Postulante postulante, CancellationToken ct = default);

    Task<int> GuardarCambiosAsync(CancellationToken ct = default);
}
