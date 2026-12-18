using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>
/// Consultas del cierre de ventanas de renovación en <c>s4_becas</c> (RF-26, HU-26.2). Los filtros por programa, estado,
/// solicitudes, excepciones y tramos se aplican en SQL; el dominio los repite antes de escribir (Anexo A HU-26.2).
/// </summary>
public sealed class ConsultaCierreRenovacionEfCore(BecaDbContext db) : IConsultaCierreRenovacion
{
    public async Task<IReadOnlyList<Guid>> ListarVentanasPorCompletarAsync(DateTimeOffset ahoraUtc, CancellationToken ct = default)
    {
        // Cerrada = ya empezó el día siguiente al de cierre en UTC-4 (cierre < hoy en Caracas).
        var hoyCaracas = DateOnly.FromDateTime(RelojSistemaCaracas.ConvertirACaracas(ahoraUtc).DateTime);

        return await db.VentanasRenovacion
            .AsNoTracking()
            .Where(v => v.CierreCompletadoUtc == null && v.Fechas.Cierre < hoyCaracas)
            .Select(v => v.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> ListarIdsCandidatasInactivacionAsync(
        Guid programaId,
        string codigoPeriodo,
        Guid? despuesDe,
        int tamano,
        CancellationToken ct = default)
    {
        var periodo = new CodigoPeriodo(codigoPeriodo);

        var consulta = db.Becas
            .AsNoTracking()
            .Where(b => b.ProgramaId == programaId && b.Estado == EstadoBeca.Activa)
            .Where(b => !b.Tramos.Any(t => t.Periodo == periodo))
            .Where(b => !b.ExcepcionesRenovacion.Any(e => e.Periodo == periodo))
            .Where(b => !b.SolicitudesRenovacion.Any(s => s.Periodo == periodo && s.Estado != EstadoSolicitudRenovacion.Rechazada));

        if (despuesDe is { } ultimo)
        {
            // Paginación por clave: el orden y la comparación los resuelve la base con el mismo criterio.
            consulta = consulta.Where(b => b.Id.CompareTo(ultimo) > 0);
        }

        return await consulta
            .OrderBy(b => b.Id)
            .Select(b => b.Id)
            .Take(tamano)
            .ToListAsync(ct);
    }

    public Task<bool> ExisteSolicitudPendienteAsync(Guid programaId, string codigoPeriodo, CancellationToken ct = default)
    {
        var periodo = new CodigoPeriodo(codigoPeriodo);
        return db.Becas
            .AsNoTracking()
            .Where(b => b.ProgramaId == programaId)
            .AnyAsync(b => b.SolicitudesRenovacion.Any(s => s.Periodo == periodo && s.Estado == EstadoSolicitudRenovacion.Pendiente), ct);
    }

    public async Task<IReadOnlyList<BecaSinSolicitudDto>> ListarBecasSinSolicitudAsync(
        Guid programaId,
        string codigoPeriodo,
        CancellationToken ct = default)
    {
        var periodo = new CodigoPeriodo(codigoPeriodo);

        var filas = await (
            from b in db.Becas.AsNoTracking()
            join p in db.ReferenciasPersonas.AsNoTracking() on b.PostulanteId equals p.PersonaId into personas
            from p in personas.DefaultIfEmpty()
            where b.ProgramaId == programaId &&
                  (b.Estado == EstadoBeca.Activa || b.Estado == EstadoBeca.Inactiva) &&
                  !b.SolicitudesRenovacion.Any(s => s.Periodo == periodo) &&
                  !b.Tramos.Any(t => t.Periodo == periodo)
            select new
            {
                b.Id,
                b.Estado,
                Nombre = p == null ? null : p.NombreCompleto,
                TieneExcepcion = b.ExcepcionesRenovacion.Any(e => e.Periodo == periodo)
            })
            .ToListAsync(ct);

        // Las becas Inactiva solo se listan si las inactivó el cierre de esta ventana (INACTIVACION con el periodo),
        // no si llegaron a Inactiva por otro motivo (por ejemplo, una pausa vencida, RF-27).
        var inactivas = filas.Where(f => f.Estado == EstadoBeca.Inactiva).Select(f => f.Id.ToString("D")).ToList();
        var marcaPeriodo = $"\"codigoPeriodo\":\"{periodo.Valor}\"";
        var inactivadasPorCierre = inactivas.Count == 0
            ? []
            : (await db.RegistrosDecision
                .AsNoTracking()
                .Where(r => r.Tipo == TipoDecision.INACTIVACION &&
                            r.Sujeto.Tipo == TipoSujeto.BECA &&
                            inactivas.Contains(r.Sujeto.Id) &&
                            r.DatosJson != null &&
                            r.DatosJson.Contains(marcaPeriodo))
                .Select(r => r.Sujeto.Id)
                .ToListAsync(ct))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return filas
            .Where(f => f.Estado == EstadoBeca.Activa || inactivadasPorCierre.Contains(f.Id.ToString("D")))
            .OrderBy(f => f.Nombre, StringComparer.CurrentCulture)
            .Select(f => new BecaSinSolicitudDto(f.Id, f.Nombre ?? "Becario", f.Estado.ToString(), f.TieneExcepcion))
            .ToList();
    }
}
