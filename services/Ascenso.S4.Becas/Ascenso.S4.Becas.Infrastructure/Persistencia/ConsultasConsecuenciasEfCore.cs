using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Política de consecuencias vigente desde la proyección local <c>referencia_politicas_consecuencias</c> (RF-25,
/// HU-25.2 E8). Ignora códigos que S4 no reconoce, de modo que nunca se ofrece una consecuencia desconocida.
/// </summary>
public sealed class ConsultaPoliticasConsecuenciasEfCore(BecaDbContext db) : IConsultaPoliticasConsecuencias
{
    public async Task<IReadOnlyCollection<Consecuencia>?> ObtenerContempladasAsync(Guid programaId, CancellationToken ct = default)
    {
        var politica = await db.PoliticasConsecuencias
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProgramaId == programaId, ct);

        if (politica is null)
        {
            return null;
        }

        return politica.Contempladas
            .Select(codigo => Enum.TryParse<Consecuencia>(codigo, ignoreCase: false, out var tipo) && Enum.IsDefined(tipo)
                ? (Consecuencia?)tipo
                : null)
            .OfType<Consecuencia>()
            .Distinct()
            .ToList();
    }
}

/// <summary>
/// Casos "No cumple" desde la proyección local <c>casos_incumplimiento</c> (RF-25, HU-25.2). Los pendientes se filtran
/// por programa en SQL con un <i>anti join</i> contra <c>consecuencias_permanencia</c> (design.md §4).
/// </summary>
public sealed class ConsultaCasosIncumplimientoEfCore(BecaDbContext db) : IConsultaCasosIncumplimiento
{
    public async Task<CasoIncumplimientoProyectado?> ObtenerAsync(Guid evaluacionCumplimientoId, CancellationToken ct = default)
    {
        var caso = await db.CasosIncumplimiento
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.EvaluacionCumplimientoId == evaluacionCumplimientoId, ct);

        return caso is null
            ? null
            : new CasoIncumplimientoProyectado(
                caso.EvaluacionCumplimientoId,
                caso.ReporteId,
                caso.BecaId,
                caso.CodigoPeriodo,
                caso.CondicionesIncumplidas,
                caso.DetectadoUtc);
    }

    public async Task<IReadOnlyList<CasoPendienteConsecuencia>> ListarPendientesAsync(
        IReadOnlyCollection<Guid> programaIds,
        CancellationToken ct = default)
    {
        if (programaIds.Count == 0)
        {
            return [];
        }

        var programas = programaIds.ToList();
        var filas = await (
            from c in db.CasosIncumplimiento.AsNoTracking()
            join b in db.Becas.AsNoTracking() on c.BecaId equals b.Id
            where programas.Contains(b.ProgramaId) &&
                  !db.ConsecuenciasPermanencia.Any(k =>
                      EF.Property<Guid>(k, "beca_id") == b.Id &&
                      k.EvaluacionCumplimientoId == c.EvaluacionCumplimientoId)
            join p in db.ReferenciasPersonas.AsNoTracking() on b.PostulanteId equals p.PersonaId into personas
            from p in personas.DefaultIfEmpty()
            select new
            {
                c.EvaluacionCumplimientoId,
                BecaId = b.Id,
                b.ProgramaId,
                b.PostulanteId,
                NombreBecario = p == null ? null : p.NombreCompleto,
                b.Estado,
                c.CodigoPeriodo,
                c.CondicionesIncumplidas,
                c.DetectadoUtc
            })
            .ToListAsync(ct);

        // SQLite (pruebas) no ordena DateTimeOffset en SQL: el orden se aplica en memoria.
        return filas
            .OrderBy(f => f.DetectadoUtc)
            .ThenBy(f => f.EvaluacionCumplimientoId)
            .Select(f => new CasoPendienteConsecuencia(
                f.EvaluacionCumplimientoId,
                f.BecaId,
                f.ProgramaId,
                f.PostulanteId,
                f.NombreBecario,
                f.Estado.ToString(),
                f.CodigoPeriodo,
                f.CondicionesIncumplidas,
                f.DetectadoUtc))
            .ToList();
    }
}
