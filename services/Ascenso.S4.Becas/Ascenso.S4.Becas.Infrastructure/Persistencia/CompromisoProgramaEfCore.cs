using Ascenso.S4.Becas.Application.Puertos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Lee la configuración de compromiso del programa proyectada en <c>s4_becas.referencia_programas</c> (ADR-05).
/// </summary>
public sealed class ConsultaCompromisoProgramaEfCore(BecaDbContext db) : IConsultaCompromisoPrograma
{
    public async Task<CompromisoProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default) =>
        await db.ReferenciasProgramas
            .AsNoTracking()
            .Where(x => x.ProgramaId == programaId)
            .Select(x => new CompromisoProgramaDto(x.ProgramaId, x.ExigeCompromiso, x.CondicionesCompromiso))
            .FirstOrDefaultAsync(ct);
}
