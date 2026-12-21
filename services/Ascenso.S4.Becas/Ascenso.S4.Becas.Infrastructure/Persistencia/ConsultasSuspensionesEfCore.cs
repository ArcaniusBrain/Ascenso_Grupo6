using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Suspensiones vigentes de los programas del coordinador (RF-21, HU-21.3), leídas del schema propio de S4 sin cargar
/// el agregado. Los nombres salen de las proyecciones locales (<c>referencia_personas</c>, <c>referencia_programas</c>).
/// </summary>
public sealed class ConsultasSuspensionesEfCore(BecaDbContext db) : IConsultaSuspensionesBeca
{
    public async Task<IReadOnlyList<SuspensionVigenteProgramaDto>> ListarSuspensionesVigentesAsync(
        IReadOnlyCollection<Guid> programas,
        DateOnly hoyCaracas,
        CancellationToken ct = default)
    {
        var filas = await (
            from s in db.Set<Suspension>().AsNoTracking()
            join b in db.Becas.AsNoTracking() on EF.Property<Guid>(s, "beca_id") equals b.Id
            join p in db.ReferenciasPersonas.AsNoTracking() on b.PostulanteId equals p.PersonaId into personas
            from persona in personas.DefaultIfEmpty()
            join r in db.ReferenciasProgramas.AsNoTracking() on b.ProgramaId equals r.ProgramaId into referencias
            from programa in referencias.DefaultIfEmpty()
            where s.FinUtc == null &&
                  s.Tipo == TipoSuspension.Suspension &&
                  b.Estado == EstadoBeca.Suspendida &&
                  programas.Contains(b.ProgramaId)
            select new
            {
                BecaId = b.Id,
                b.ProgramaId,
                NombrePrograma = programa == null ? null : programa.Nombre,
                b.PostulanteId,
                Nombre = persona == null ? null : persona.NombreCompleto,
                Cedula = persona == null ? null : persona.Cedula,
                SuspensionId = s.Id,
                s.Motivo,
                s.AccionRequerida,
                s.FechaRevision,
                s.InicioUtc,
                s.AvisoRevisionEnviadoUtc
            })
            .ToListAsync(ct);

        // Mismo criterio que el proceso programado de HU-21.3 (ListarIdsConRevisionAlcanzadaAsync): el día de la fecha
        // de revisión cuenta completo en UTC-4 (R20). El orden de la bandeja lo aplica la interfaz.
        return filas
            .OrderBy(f => f.FechaRevision is null)
            .ThenBy(f => f.FechaRevision)
            .ThenBy(f => f.InicioUtc)
            .Select(f => new SuspensionVigenteProgramaDto(
                f.BecaId,
                f.ProgramaId,
                f.NombrePrograma,
                f.PostulanteId,
                f.Nombre,
                f.Cedula,
                f.SuspensionId,
                f.Motivo.Texto,
                f.AccionRequerida,
                f.FechaRevision,
                f.FechaRevision is null,
                f.InicioUtc,
                f.FechaRevision is { } fecha && fecha <= hoyCaracas,
                f.AvisoRevisionEnviadoUtc))
            .ToList();
    }
}
