using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Consulta la proyección local del presupuesto aprobado del programa en <c>s4_becas.referencia_programas</c>
/// y lo suma contra los pagos confirmados reales del programa sin leer el schema de S2 (ADR-05, HU-20.1 E5).
/// </summary>
public sealed class ConsultaPresupuestoProgramaDesembolsoEfCore(BecaDbContext db) : IConsultaPresupuestoProgramaDesembolso
{
    public async Task<EstadoPresupuestoProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default)
    {
        var programa = await db.ReferenciasProgramas
            .AsNoTracking()
            .Where(p => p.ProgramaId == programaId)
            .Select(p => new { p.PresupuestoAprobado, p.DesembolsadoBase })
            .FirstOrDefaultAsync(ct);

        if (programa is null)
        {
            return null;
        }

        var montosConfirmados = await (
            from b in db.Becas.AsNoTracking()
            join d in db.Desembolsos.AsNoTracking() on b.Id equals EF.Property<Guid>(d, "beca_id")
            join p in db.Pagos.AsNoTracking() on d.Id equals EF.Property<Guid>(p, "desembolso_id")
            where b.ProgramaId == programaId && p.Estado == EstadoPago.Confirmado
            select p.Monto.Cantidad)
            .ToListAsync(ct);

        var totalPagado = programa.DesembolsadoBase + montosConfirmados.Sum();
        return new EstadoPresupuestoProgramaDto(programa.PresupuestoAprobado, totalPagado, "USD");
    }
}
