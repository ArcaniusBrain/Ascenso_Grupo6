using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Inicios de periodo y becas candidatas en <c>s4_becas</c> (HU-38.2; activar-becas-renovadas-al-iniciar-periodo). Las
/// marcas se escriben con una actualización directa: no tocan ningún agregado ni generan RegistroDecision.
/// </summary>
public sealed class InicioPeriodoEfCore(BecaDbContext db) : IInicioPeriodoRepositorio, IConsultaInicioPeriodo
{
    // La tabla crece una fila por cada periodo marcado como actual (pocas por año): el orden y el máximo se calculan en
    // memoria, lo que además funciona igual en PostgreSQL y en el SQLite de las pruebas.
    public async Task<IReadOnlyList<InicioPeriodoPendiente>> ListarPendientesAsync(CancellationToken ct = default)
    {
        var pendientes = await db.IniciosPeriodo
            .AsNoTracking()
            .Where(i => i.CompletadoUtc == null && i.ReemplazadoUtc == null)
            .Select(i => new InicioPeriodoPendiente(i.Id, i.CodigoPeriodo, i.MarcadoEnUtc))
            .ToListAsync(ct);

        return pendientes.OrderByDescending(i => i.MarcadoEnUtc).ToList();
    }

    public async Task<DateTimeOffset?> ObtenerUltimoMarcadoUtcAsync(CancellationToken ct = default)
    {
        var marcas = await db.IniciosPeriodo.AsNoTracking().Select(i => i.MarcadoEnUtc).ToListAsync(ct);
        return marcas.Count == 0 ? null : marcas.Max();
    }

    public Task MarcarCompletadoAsync(Guid id, DateTimeOffset ahoraUtc, CancellationToken ct = default) =>
        db.IniciosPeriodo
            .Where(i => i.Id == id && i.CompletadoUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.CompletadoUtc, ahoraUtc), ct);

    public Task MarcarReemplazadoAsync(Guid id, DateTimeOffset ahoraUtc, CancellationToken ct = default) =>
        db.IniciosPeriodo
            .Where(i => i.Id == id && i.ReemplazadoUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.ReemplazadoUtc, ahoraUtc), ct);

    public async Task<IReadOnlyList<Guid>> ListarIdsCandidatasInicioPeriodoAsync(
        string codigoPeriodo,
        Guid? despuesDe,
        int tamano,
        CancellationToken ct = default)
    {
        var periodo = new CodigoPeriodo(codigoPeriodo);

        var consulta = db.Becas
            .AsNoTracking()
            .Where(b => b.Estado == EstadoBeca.Renovada)
            .Where(b => b.Tramos.Any(t => t.Periodo == periodo && t.Origen == OrigenTramo.Renovacion));

        if (despuesDe is { } ultimo)
        {
            consulta = consulta.Where(b => b.Id.CompareTo(ultimo) > 0);
        }

        return await consulta
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .Take(tamano)
            .ToListAsync(ct);
    }
}
