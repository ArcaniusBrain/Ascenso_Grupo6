using Ascenso.S4.Becas.Application.Puertos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Lee las proyecciones locales de programa, persona y universidad en <c>s4_becas</c> (ADR-05, RF-19).
/// </summary>
public sealed class ConsultaReferenciasCalendarioEfCore(BecaDbContext db) : IConsultaReferenciasCalendario
{
    public async Task<ReferenciasCalendarioDto?> ObtenerAsync(
        Guid programaId,
        Guid postulanteId,
        Guid? universidadId,
        CancellationToken ct = default)
    {
        var programa = await db.ReferenciasProgramas
            .AsNoTracking()
            .Where(p => p.ProgramaId == programaId)
            .Select(p => new { p.Nombre, p.MontoPorPeriodo, p.Modalidad })
            .FirstOrDefaultAsync(ct);

        if (programa is null)
        {
            return null;
        }

        var nombreBecario = await db.ReferenciasPersonas
            .AsNoTracking()
            .Where(p => p.PersonaId == postulanteId)
            .Select(p => p.NombreCompleto)
            .FirstOrDefaultAsync(ct) ?? "Becario";

        string? nombreUniversidad = null;
        if (universidadId is { } uid && uid != Guid.Empty)
        {
            nombreUniversidad = await db.ReferenciasUniversidades
                .AsNoTracking()
                .Where(u => u.UniversidadId == uid)
                .Select(u => u.Nombre)
                .FirstOrDefaultAsync(ct);
        }

        return new ReferenciasCalendarioDto(
            programa.Nombre,
            programa.MontoPorPeriodo,
            programa.Modalidad,
            nombreBecario,
            nombreUniversidad);
    }
}
