using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

internal sealed class FuenteRubricaPendiente : IFuenteRubrica
{
    public Task<RubricaAplicada?> VigenteAsync(Guid programa, Guid ciclo, CancellationToken ct)
        => Task.FromResult<RubricaAplicada?>(null);
}

internal sealed class EvaluacionesRepository(PostulacionEvaluacionDbContext db) : IEvaluaciones
{
    public Task<Evaluacion?> PropiaAsync(Guid caso, Guid usuario, CancellationToken ct) =>
        db.Set<Evaluacion>().SingleOrDefaultAsync(e => e.PostulacionId == caso && e.EvaluadorId == usuario, ct);
    public Task<Evaluacion[]> EnviadasAsync(Guid caso, Guid excepto, CancellationToken ct) =>
        db.Set<Evaluacion>().AsNoTracking().Where(e => e.PostulacionId == caso && e.EvaluadorId != excepto
            && e.EnviadaUtc != null).ToArrayAsync(ct);
    public void Agregar(Evaluacion evaluacion) => db.Add(evaluacion);
    public Task GuardarAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}