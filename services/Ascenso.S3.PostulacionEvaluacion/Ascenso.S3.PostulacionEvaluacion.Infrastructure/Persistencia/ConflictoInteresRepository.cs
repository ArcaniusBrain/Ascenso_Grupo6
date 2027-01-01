using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

public sealed class ConflictoInteresRepository(PostulacionEvaluacionDbContext db, IPostulacionRepository postulaciones)
    : IConflictoInteresRepository
{
    public void Agregar(ConflictoInteres conflicto) => db.Conflictos.Add(conflicto);

    public Task<ConflictoInteres?> BuscarAsync(Guid usuario, Guid postulante, CancellationToken ct) =>
        db.Conflictos.AsNoTracking().SingleOrDefaultAsync(c => c.UsuarioId == usuario && c.PostulanteId == postulante, ct);

    public async Task<IReadOnlyList<Guid>> PendientesAsync(Guid usuario, Guid postulante, CancellationToken ct) =>
        await db.Postulaciones.Where(p => p.PostulanteId == postulante &&
            p.EvaluadoresAsignados.Any(a => a.EvaluadorUsuarioId == usuario && a.RetiradaEnUtc == null))
            .Select(p => p.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<Postulacion>> BandejaAsync(Guid usuario, Guid[]? programas, Guid? ciclo, CancellationToken ct)
    {
        var query = db.Postulaciones.AsNoTracking().Include(p => p.EvaluadoresAsignados).AsQueryable();
        if (ciclo.HasValue) query = query.Where(p => p.CicloId == ciclo.Value);
        if (programas is null)
            query = query.Where(p => p.Estado == EstadoPostulacion.EnEvaluacion &&
                p.EvaluadoresAsignados.Any(a => a.EvaluadorUsuarioId == usuario && a.RetiradaEnUtc == null)
                && !db.Conflictos.Any(c => c.UsuarioId == usuario && c.PostulanteId == p.PostulanteId));
        else
            query = query.Where(p => programas.Contains(p.ProgramaId) &&
                (p.Estado == EstadoPostulacion.EnEvaluacion || p.Estado == EstadoPostulacion.NoElegible));

        var lista = await query.OrderBy(p => p.Id).ToListAsync(ct);
        var ids = lista.Select(p => p.PostulanteId).Distinct().ToArray();
        var conflictos = (await db.Conflictos.Where(c => ids.Contains(c.PostulanteId))
            .Select(c => new { c.PostulanteId, c.UsuarioId }).ToListAsync(ct)).ToLookup(c => c.PostulanteId, c => c.UsuarioId);
        foreach (var p in lista) p.CargarConflictos(conflictos[p.PostulanteId]);
        return lista;
    }

    public async Task<T> EnCasoAsync<T>(Guid postulacion, Func<Postulacion, Task<T>> operacion, CancellationToken ct)
    {
        // Bloquear por persona, no por convocatoria. Releer conflictos y versión después de adquirir el bloqueo.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var persona = await db.Postulaciones.Where(p => p.Id == postulacion).Select(p => p.PostulanteId).SingleOrDefaultAsync(ct);
        if (persona == Guid.Empty) throw new ExcepcionDeDominio("La postulación no existe.", "POSTULACION_NO_ENCONTRADA");
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT id FROM s3_postulacion_evaluacion.postulantes WHERE id = {persona} FOR UPDATE", ct);
        var actual = await postulaciones.ObtenerPorIdAsync(postulacion, ct)
            ?? throw new ExcepcionDeDominio("La postulación no existe.", "POSTULACION_NO_ENCONTRADA");
        var resultado = await operacion(actual);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return resultado;
    }
}
