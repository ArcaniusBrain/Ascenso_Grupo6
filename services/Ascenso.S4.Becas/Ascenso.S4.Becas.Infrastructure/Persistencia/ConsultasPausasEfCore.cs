using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>Duración máxima de pausa proyectada desde S2 en <c>s4_becas.referencia_pausa_programas</c> (RF-27).</summary>
public sealed class ConsultaDuracionMaxPausaEfCore(BecaDbContext db) : IConsultaDuracionMaxPausa
{
    public Task<int?> ObtenerAsync(Guid programaId, CancellationToken ct = default) =>
        db.ReferenciasPausaProgramas
            .AsNoTracking()
            .Where(r => r.ProgramaId == programaId)
            .Select(r => (int?)r.DuracionMaxPausaMeses)
            .FirstOrDefaultAsync(ct);
}

/// <summary>Lecturas de la pausa en el schema propio de S4, sin cargar agregados (RF-27; design.md §9).</summary>
public sealed class ConsultaPausasBecaEfCore(BecaDbContext db) : IConsultaPausasBeca
{
    public async Task<IReadOnlyList<Guid>> ListarIdsConPausaPorAvisarOVencidaAsync(DateOnly hoyCaracas, CancellationToken ct = default) =>
        await (
            from s in db.Set<Suspension>().AsNoTracking()
            join b in db.Becas.AsNoTracking() on EF.Property<Guid>(s, "beca_id") equals b.Id
            where s.FinUtc == null &&
                  s.Tipo == TipoSuspension.Pausa &&
                  s.FechaRevision != null &&
                  s.FechaRevision <= hoyCaracas &&
                  b.Estado == EstadoBeca.Suspendida
            select b.Id)
            .Distinct()
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SolicitudPausaPendienteDto>> ListarSolicitudesPendientesAsync(
        IReadOnlyCollection<Guid> programas,
        CancellationToken ct = default)
    {
        var filas = await (
            from s in db.SolicitudesPausa.AsNoTracking()
            join b in db.Becas.AsNoTracking() on EF.Property<Guid>(s, "beca_id") equals b.Id
            join p in db.ReferenciasPersonas.AsNoTracking() on b.PostulanteId equals p.PersonaId into personas
            from persona in personas.DefaultIfEmpty()
            where s.Estado == EstadoSolicitudPausa.Pendiente && programas.Contains(b.ProgramaId)
            select new
            {
                s.Id,
                BecaId = b.Id,
                b.ProgramaId,
                b.PostulanteId,
                Nombre = persona == null ? null : persona.NombreCompleto,
                Cedula = persona == null ? null : persona.Cedula,
                s.Motivo,
                s.DuracionMeses,
                s.Explicacion,
                s.SolicitadaUtc
            })
            .ToListAsync(ct);

        return filas
            .OrderBy(f => f.SolicitadaUtc)
            .Select(f => new SolicitudPausaPendienteDto(
                f.Id,
                f.BecaId,
                f.ProgramaId,
                f.PostulanteId,
                f.Nombre,
                f.Cedula,
                f.Motivo == MotivoPausa.LicenciaMedica ? "LICENCIA_MEDICA" : "RETIRO_TEMPORAL",
                f.DuracionMeses,
                f.Explicacion,
                f.SolicitadaUtc))
            .ToList();
    }

    public async Task<IReadOnlyList<BecaEnPausaDto>> ListarBecasEnPausaAsync(
        IReadOnlyCollection<Guid> programas,
        CancellationToken ct = default)
    {
        var filas = await (
            from s in db.Set<Suspension>().AsNoTracking()
            join b in db.Becas.AsNoTracking() on EF.Property<Guid>(s, "beca_id") equals b.Id
            join p in db.ReferenciasPersonas.AsNoTracking() on b.PostulanteId equals p.PersonaId into personas
            from persona in personas.DefaultIfEmpty()
            where s.FinUtc == null &&
                  s.Tipo == TipoSuspension.Pausa &&
                  b.Estado == EstadoBeca.Suspendida &&
                  programas.Contains(b.ProgramaId)
            select new
            {
                BecaId = b.Id,
                b.ProgramaId,
                b.PostulanteId,
                Nombre = persona == null ? null : persona.NombreCompleto,
                Cedula = persona == null ? null : persona.Cedula,
                SuspensionId = s.Id,
                s.InicioUtc,
                s.FechaRevision
            })
            .ToListAsync(ct);

        return filas
            .Where(f => f.FechaRevision is not null)
            .OrderBy(f => f.FechaRevision)
            .Select(f => new BecaEnPausaDto(
                f.BecaId,
                f.ProgramaId,
                f.PostulanteId,
                f.Nombre,
                f.Cedula,
                f.SuspensionId,
                f.InicioUtc,
                f.FechaRevision!.Value))
            .ToList();
    }
}
