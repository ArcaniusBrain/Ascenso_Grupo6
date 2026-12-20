using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;

/// <summary>
/// Código de estudiante de una persona becaria en una universidad (ACL de S5, R40, DDD-23). Una persona tiene un solo
/// código por universidad y un código identifica a una sola persona.
/// </summary>
public sealed class CodigoEstudianteAsignado
{
    public Guid UniversidadId { get; set; }
    public Guid PostulanteId { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string CodigoNormalizado { get; set; } = string.Empty;
    public Guid AsignadoPor { get; set; }
    public DateTimeOffset AsignadoUtc { get; set; }
}

/// <summary>Recepción de los envíos por API (HU-24.3). Siempre filtra por la universidad dueña.</summary>
public sealed class AlmacenLotesEfCore(SeguimientoDbContext db) : IAlmacenLotes
{
    public Task<LoteReportes?> ObtenerAsync(Guid universidadId, Guid loteId, CancellationToken ct = default) =>
        db.LotesReportes.FirstOrDefaultAsync(l => l.UniversidadId == universidadId && l.LoteId == loteId, ct);

    public async Task AgregarAsync(LoteReportes lote, CancellationToken ct = default) =>
        await db.LotesReportes.AddAsync(lote, ct);

    public async Task<IReadOnlyList<int>> ListarPendientesAsync(
        Guid universidadId,
        Guid loteId,
        int maximo,
        CancellationToken ct = default) =>
        await DelLote(universidadId, loteId)
            .Where(f => !f.Completada)
            .OrderBy(f => f.Numero)
            .Select(f => f.Numero)
            .Take(maximo)
            .ToListAsync(ct);

    public Task<FilaLoteReportes?> ObtenerFilaAsync(Guid universidadId, Guid loteId, int numero, CancellationToken ct = default) =>
        DelLote(universidadId, loteId).FirstOrDefaultAsync(f => f.Numero == numero, ct);

    public async Task<IReadOnlyList<FilaLoteReportes>> ListarResueltasAsync(
        Guid universidadId,
        Guid loteId,
        CancellationToken ct = default) =>
        await DelLote(universidadId, loteId)
            .AsNoTracking()
            .Where(f => f.Completada)
            .OrderBy(f => f.Numero)
            .ToListAsync(ct);

    private IQueryable<FilaLoteReportes> DelLote(Guid universidadId, Guid loteId) =>
        db.FilasLoteReportes.Where(f => f.UniversidadId == universidadId && f.LoteId == loteId);
}

public sealed class CodigosEstudianteEfCore(SeguimientoDbContext db) : ICodigosEstudiante
{
    public Task<Guid?> ObtenerPersonaAsync(Guid universidadId, string codigoNormalizado, CancellationToken ct = default) =>
        db.CodigosEstudiante.AsNoTracking()
            .Where(c => c.UniversidadId == universidadId && c.CodigoNormalizado == codigoNormalizado)
            .Select(c => (Guid?)c.PostulanteId)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, string>> ListarPorUniversidadAsync(Guid universidadId, CancellationToken ct = default) =>
        await db.CodigosEstudiante.AsNoTracking()
            .Where(c => c.UniversidadId == universidadId)
            .ToDictionaryAsync(c => c.PostulanteId, c => c.Codigo, ct);

    public async Task AsignarAsync(
        Guid universidadId,
        Guid postulanteId,
        CodigoEstudiante codigo,
        Guid asignadoPor,
        DateTimeOffset asignadoUtc,
        CancellationToken ct = default)
    {
        var asignado = await db.CodigosEstudiante
            .FirstOrDefaultAsync(c => c.UniversidadId == universidadId && c.PostulanteId == postulanteId, ct);
        if (asignado is null)
        {
            asignado = new CodigoEstudianteAsignado { UniversidadId = universidadId, PostulanteId = postulanteId };
            await db.CodigosEstudiante.AddAsync(asignado, ct);
        }

        asignado.Codigo = codigo.Valor;
        asignado.CodigoNormalizado = codigo.Normalizado;
        asignado.AsignadoPor = asignadoPor;
        asignado.AsignadoUtc = asignadoUtc;
    }
}
