using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;

public interface IComiteRepository
{
    Task<Comite?> ObtenerAsync(Guid programaId, CancellationToken ct);
    void Agregar(Comite comite);
}
