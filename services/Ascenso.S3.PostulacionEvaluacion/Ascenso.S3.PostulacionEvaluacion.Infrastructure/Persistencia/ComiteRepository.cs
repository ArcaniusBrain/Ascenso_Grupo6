using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

public sealed class ComiteRepository(PostulacionEvaluacionDbContext db) : IComiteRepository
{
    public Task<Comite?> ObtenerAsync(Guid programaId, CancellationToken ct) =>
        db.Set<Comite>().AsNoTracking().SingleOrDefaultAsync(c => c.ProgramaId == programaId, ct);

    public void Agregar(Comite comite) => db.Add(comite);

    public static bool EsDuplicado(DbUpdateException ex) =>
        ex.InnerException is Npgsql.PostgresException { SqlState: "23505", ConstraintName: "ux_comites_programa" }
        || ex.InnerException?.Message.Contains("UNIQUE constraint failed: comites.programa_id", StringComparison.Ordinal) == true;
}
