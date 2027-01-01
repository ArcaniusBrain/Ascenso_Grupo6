using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

// HU-09.1 R15: no normalizar ni sumar puntos hasta acordar la fórmula individual.
internal sealed class TotalPorDefinir : IPoliticaTotal
{
    public decimal? Calcular(RubricaAplicada rubrica, Evaluacion evaluacion) => null;
}

internal sealed class CasosSeleccion(PostulacionEvaluacionDbContext db) : ICasosSeleccion
{
    public Task<Evaluacion[]> NotasAsync(Guid caso, CancellationToken ct) =>
        db.Set<Evaluacion>().AsNoTracking().Where(e => e.PostulacionId == caso && e.EnviadaUtc != null).ToArrayAsync(ct);

    public async Task<T> LeerAsync<T>(Guid ciclo, bool escritura,
        Func<CicloPostulacion, Postulacion[], Task<T>> ejecutar, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (escritura && db.Database.IsNpgsql())
        {
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT id FROM s3_postulacion_evaluacion.ciclos_postulacion WHERE id = {ciclo} FOR UPDATE", ct);
            // Mismo orden de bloqueo por persona que la declaración de conflicto.
            var personas = await db.Postulaciones.Where(p => p.CicloId == ciclo).Select(p => p.PostulanteId)
                .Distinct().Order().ToArrayAsync(ct);
            foreach (var persona in personas)
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT id FROM s3_postulacion_evaluacion.postulantes WHERE id = {persona} FOR UPDATE", ct);
        }
        var c = await db.CiclosPostulacion.SingleOrDefaultAsync(x => x.Id == ciclo, ct)
            ?? throw new ExcepcionDeDominio("Ciclo inexistente.", "CICLO_NO_ENCONTRADO");
        var casos = await Cargar(db, ciclo, ct);
        var resultado = await ejecutar(c, casos);
        await tx.CommitAsync(ct);
        return resultado;
    }

    internal static async Task<Postulacion[]> Cargar(PostulacionEvaluacionDbContext db, Guid ciclo, CancellationToken ct)
    {
        var casos = await db.Postulaciones.Include(p => p.EvaluadoresAsignados)
            .Where(p => p.CicloId == ciclo).ToArrayAsync(ct);
        var ids = casos.Select(p => p.PostulanteId).ToArray();
        var conflictos = (await db.Conflictos.Where(c => ids.Contains(c.PostulanteId))
            .Select(c => new { c.PostulanteId, c.UsuarioId }).ToListAsync(ct)).ToLookup(c => c.PostulanteId, c => c.UsuarioId);
        foreach (var p in casos) p.CargarConflictos(conflictos[p.PostulanteId]);
        return casos;
    }
}