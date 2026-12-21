using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Listados de solo lectura de ofertas en <c>s4_becas</c> (mostrar-ofertas-compromiso-historial, design D4): todo sale
/// del schema propio (ofertas, postulaciones_seleccionadas, referencia_personas, referencia_programas), sin tracking.
/// </summary>
public sealed class ConsultaListadosOfertasEfCore(BecaDbContext db) : IConsultaListadosOfertas
{
    public async Task<IReadOnlyList<OfertaConProgramaLectura>> ListarPorPostulanteAsync(
        Guid postulanteId,
        CancellationToken ct = default)
    {
        var ofertas = await db.Ofertas
            .AsNoTracking()
            .Where(o => o.PostulanteId == postulanteId)
            .ToListAsync(ct);

        var nombres = await NombresProgramasAsync(ofertas.Select(o => o.ProgramaId), ct);

        return ofertas
            .Select(o => new OfertaConProgramaLectura(o, nombres.GetValueOrDefault(o.ProgramaId)))
            .ToList();
    }

    public async Task<IReadOnlyList<PostulacionCandidataLectura>> ListarCandidatasPorProgramaAsync(
        Guid programaId,
        CancellationToken ct = default)
    {
        var selecciones = await db.PostulacionesSeleccionadas
            .AsNoTracking()
            .Where(p => p.ProgramaId == programaId)
            .ToListAsync(ct);

        if (selecciones.Count == 0)
        {
            return [];
        }

        var postulacionIds = selecciones.Select(s => s.PostulacionId).ToList();
        var ofertas = await db.Ofertas
            .AsNoTracking()
            .Where(o => postulacionIds.Contains(o.PostulacionId))
            .ToListAsync(ct);
        var ofertasPorPostulacion = ofertas.ToLookup(o => o.PostulacionId);

        var postulanteIds = selecciones.Select(s => s.PostulanteId).Distinct().ToList();
        var personas = await db.ReferenciasPersonas
            .AsNoTracking()
            .Where(p => postulanteIds.Contains(p.PersonaId))
            .ToDictionaryAsync(p => p.PersonaId, ct);

        return selecciones
            .Select(s =>
            {
                var persona = personas.GetValueOrDefault(s.PostulanteId);
                return new PostulacionCandidataLectura(
                    new PostulacionSeleccionadaDto(
                        s.PostulacionId,
                        s.PostulanteId,
                        s.ProgramaId,
                        s.UniversidadId,
                        s.CicloId,
                        s.CodigoPeriodo,
                        s.EstadoPostulacion,
                        s.OrigenSeleccion),
                    persona?.NombreCompleto,
                    persona?.Cedula,
                    ofertasPorPostulacion[s.PostulacionId].ToList());
            })
            .ToList();
    }

    private async Task<Dictionary<Guid, string>> NombresProgramasAsync(IEnumerable<Guid> programaIds, CancellationToken ct)
    {
        var ids = programaIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.ReferenciasProgramas
            .AsNoTracking()
            .Where(p => ids.Contains(p.ProgramaId))
            .ToDictionaryAsync(p => p.ProgramaId, p => p.Nombre, ct);
    }
}
