using Ascenso.S4.Becas.Application.Puertos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Lee de las proyecciones locales de <c>s4_becas</c> el nombre del programa y el nombre y la cédula del titular
/// para el resumen de la beca (ADR-05, design §5). No lee el schema de otro servicio.
/// </summary>
public sealed class ConsultaReferenciasResumenBecaEfCore(BecaDbContext db) : IConsultaReferenciasResumenBeca
{
    public async Task<ReferenciasResumenBecaDto> ObtenerAsync(Guid programaId, Guid postulanteId, CancellationToken ct = default)
    {
        var nombrePrograma = await db.ReferenciasProgramas
            .AsNoTracking()
            .Where(p => p.ProgramaId == programaId)
            .Select(p => (string?)p.Nombre)
            .FirstOrDefaultAsync(ct);

        var persona = await db.ReferenciasPersonas
            .AsNoTracking()
            .Where(p => p.PersonaId == postulanteId)
            .Select(p => new { p.NombreCompleto, p.Cedula })
            .FirstOrDefaultAsync(ct);

        return new ReferenciasResumenBecaDto(nombrePrograma, persona?.NombreCompleto, persona?.Cedula);
    }
}
