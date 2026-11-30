using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;

/// <summary>
/// Repositorio del agregado raíz CicloPostulacion (DDD §9a).
/// </summary>
public interface ICicloPostulacionRepository
{
    Task<CicloPostulacion?> ObtenerPorIdAsync(Guid cicloId, CancellationToken ct = default);

    Task<IReadOnlyList<CicloPostulacion>> ListarAsync(
        Guid? programaId = null,
        string? codigoPeriodo = null,
        bool soloPublicados = false,
        IReadOnlyCollection<Guid>? programasPermitidos = null,
        CancellationToken ct = default);

    Task AgregarAsync(CicloPostulacion ciclo, CancellationToken ct = default);

    Task<int> GuardarCambiosAsync(CancellationToken ct = default);
}
