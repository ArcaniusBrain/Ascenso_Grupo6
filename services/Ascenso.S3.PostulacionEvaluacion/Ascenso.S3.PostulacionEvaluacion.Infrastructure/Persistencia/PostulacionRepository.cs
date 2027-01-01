using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

public sealed class PostulacionRepository : IPostulacionRepository
{
    private readonly PostulacionEvaluacionDbContext _db;

    public PostulacionRepository(PostulacionEvaluacionDbContext db) => _db = db;

    public async Task<Postulacion?> ObtenerPorIdAsync(Guid postulacionId, CancellationToken ct = default)
    {
        var caso = await _db.Postulaciones
            .Include(p => p.Documentos)
            .Include(p => p.EvaluadoresAsignados)
            .FirstOrDefaultAsync(p => p.Id == postulacionId, ct);
        if (caso is not null)
            caso.CargarConflictos(await _db.Conflictos.Where(c => c.PostulanteId == caso.PostulanteId)
                .Select(c => c.UsuarioId).ToListAsync(ct));
        return caso;
    }

    public async Task<IReadOnlyList<Postulacion>> ListarPorPostulanteAsync(
        Guid postulanteId,
        CancellationToken ct = default)
    {
        var lista = await _db.Postulaciones
            .AsNoTracking()
            .Include(p => p.Documentos)
            .Include(p => p.EvaluadoresAsignados)
            .Where(p => p.PostulanteId == postulanteId)
            .ToListAsync(ct);

        return lista
            .OrderByDescending(p => p.FechaPostulacionUtc)
            .ThenBy(p => p.Id)
            .ToList();
    }

    public async Task<IReadOnlyList<Postulacion>> ListarPorProgramasAsync(
        IReadOnlyCollection<Guid>? programasPermitidos = null,
        Guid? evaluadorUsuarioId = null,
        Guid? cicloId = null,
        CancellationToken ct = default)
    {
        IQueryable<Postulacion> query = _db.Postulaciones
            .AsNoTracking()
            .Include(p => p.Documentos)
            .Include(p => p.EvaluadoresAsignados);

        if (programasPermitidos is not null)
        {
            var idsPermitidos = programasPermitidos.ToArray();
            query = query.Where(p => idsPermitidos.Contains(p.ProgramaId));
        }

        if (evaluadorUsuarioId.HasValue)
        {
            var idEval = evaluadorUsuarioId.Value;
            query = query.Where(p => p.EvaluadoresAsignados.Any(a => a.EvaluadorUsuarioId == idEval && a.RetiradaEnUtc == null)
                && !_db.Conflictos.Any(c => c.UsuarioId == idEval && c.PostulanteId == p.PostulanteId));
        }

        if (cicloId.HasValue)
        {
            query = query.Where(p => p.CicloId == cicloId.Value);
        }

        var lista = await query.ToListAsync(ct);

        return lista
            .OrderByDescending(p => p.FechaPostulacionUtc)
            .ThenBy(p => p.Id)
            .ToList();
    }

    public async Task<IReadOnlyList<Postulacion>> ListarRetiradasPorCicloAsync(
        Guid cicloId,
        CancellationToken ct = default)
    {
        var lista = await _db.Postulaciones
            .AsNoTracking()
            .Include(p => p.Documentos)
            .Include(p => p.EvaluadoresAsignados)
            .Where(p => p.CicloId == cicloId && p.Estado == EstadoPostulacion.Retirada)
            .ToListAsync(ct);

        return lista
            .OrderByDescending(p => p.FechaRetiroUtc ?? p.FechaPostulacionUtc)
            .ThenBy(p => p.Id)
            .ToList();
    }

    public async Task AgregarAsync(Postulacion postulacion, CancellationToken ct = default)
    {
        await _db.Postulaciones.AddAsync(postulacion, ct);
    }

    public Task<int> GuardarCambiosAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}
