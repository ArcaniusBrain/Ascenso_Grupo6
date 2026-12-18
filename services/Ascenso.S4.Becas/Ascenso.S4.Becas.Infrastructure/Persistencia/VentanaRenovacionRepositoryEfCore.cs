using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>Repositorio EF Core de <see cref="VentanaRenovacion"/> en <c>s4_becas.ventanas_renovacion</c> (RF-26).</summary>
public sealed class VentanaRenovacionRepositoryEfCore(BecaDbContext db) : IVentanaRenovacionRepository
{
    public Task<VentanaRenovacion?> ObtenerPorIdAsync(Guid ventanaId, CancellationToken ct = default) =>
        db.VentanasRenovacion.FirstOrDefaultAsync(v => v.Id == ventanaId, ct);

    public Task<VentanaRenovacion?> ObtenerPorProgramaYPeriodoAsync(Guid programaId, CodigoPeriodo periodo, CancellationToken ct = default) =>
        db.VentanasRenovacion.FirstOrDefaultAsync(v => v.ProgramaId == programaId && v.Periodo == periodo, ct);

    public async Task<VentanaRenovacion?> ObtenerVigenteDelProgramaAsync(Guid programaId, DateTimeOffset ahoraUtc, CancellationToken ct = default)
    {
        // Pocas ventanas por programa (una por periodo): se filtran en SQL por programa y se elige en el dominio.
        var ventanas = await db.VentanasRenovacion
            .AsNoTracking()
            .Where(v => v.ProgramaId == programaId)
            .ToListAsync(ct);

        return VentanaRenovacion.ElegirVigente(ventanas, ahoraUtc);
    }

    public async Task GuardarNuevaAsync(VentanaRenovacion ventana, CancellationToken ct = default)
    {
        db.VentanasRenovacion.Add(ventana);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            db.Entry(ventana).State = EntityState.Detached;

            if (await db.VentanasRenovacion.AsNoTracking()
                    .AnyAsync(v => v.ProgramaId == ventana.ProgramaId && v.Periodo == ventana.Periodo, ct))
            {
                // Índice único (programa, periodo): otra ventana ganó la carrera (HU-26.1 FA-2).
                throw new ExcepcionDeDominio(MensajesBeca.VentanaRenovacionYaDefinida, "VENTANA_YA_DEFINIDA");
            }

            throw new InvalidOperationException("No se pudo guardar la ventana de renovación.", ex);
        }
    }
}
