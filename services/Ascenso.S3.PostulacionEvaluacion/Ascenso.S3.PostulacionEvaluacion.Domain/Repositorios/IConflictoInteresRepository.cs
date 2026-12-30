using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;

public interface IConflictoInteresRepository
{
    Task<ConflictoInteres?> BuscarAsync(Guid usuario, Guid postulante, CancellationToken ct);
    Task<IReadOnlyList<Guid>> PendientesAsync(Guid usuario, Guid postulante, CancellationToken ct);
    Task<IReadOnlyList<Postulacion>> BandejaAsync(Guid usuario, Guid[]? programas, Guid? ciclo, CancellationToken ct);
    Task<T> EnCasoAsync<T>(Guid postulacion, Func<Postulacion, Task<T>> operacion, CancellationToken ct);
    void Agregar(ConflictoInteres conflicto);
}
