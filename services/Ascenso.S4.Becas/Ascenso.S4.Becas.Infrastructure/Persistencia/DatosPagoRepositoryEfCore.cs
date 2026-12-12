using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>Repositorio EF Core del agregado <see cref="DatosPago"/> y su bitácora append-only de lectura.</summary>
public sealed class DatosPagoRepositoryEfCore(BecaDbContext db) : IDatosPagoRepository
{
    public Task<DatosPago?> ObtenerPorBecarioAsync(Guid becarioId, CancellationToken ct = default) =>
        db.DatosPagos
            .Include(d => d.Consultas)
            .FirstOrDefaultAsync(d => d.BecarioId == becarioId, ct);

    public async Task AgregarAsync(DatosPago datosPago, CancellationToken ct = default) =>
        await db.DatosPagos.AddAsync(datosPago, ct);

    public async Task AgregarConsultaAsync(ConsultaDatosPago consulta, CancellationToken ct = default)
    {
        await db.BitacoraConsultasDatosPago.AddAsync(consulta, ct);
        await db.SaveChangesAsync(ct);
    }
}
