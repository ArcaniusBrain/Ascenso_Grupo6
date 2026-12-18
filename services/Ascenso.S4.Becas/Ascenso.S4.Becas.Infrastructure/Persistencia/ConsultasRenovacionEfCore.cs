using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>Última evaluación de cumplimiento de una beca desde <c>s4_becas.referencia_cumplimiento_becas</c> (RF-26).</summary>
public sealed class ConsultaCumplimientoBecaEfCore(BecaDbContext db) : IConsultaCumplimientoBeca
{
    public async Task<CumplimientoBecaDto?> ObtenerUltimaAsync(Guid becaId, CancellationToken ct = default)
    {
        var fila = await db.CumplimientosBecas
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.BecaId == becaId, ct);

        return fila is null ? null : ADto(fila);
    }

    internal static CumplimientoBecaDto ADto(ReferenciaCumplimientoBeca fila) =>
        new(
            fila.EvaluacionCumplimientoId,
            InterpretarResultado(fila.Resultado),
            fila.CodigoPeriodo,
            fila.EvaluadoUtc);

    /// <summary>"CUMPLE" es el único resultado favorable; cualquier otro valor cuenta como no favorable (fail closed).</summary>
    internal static ResultadoCumplimiento InterpretarResultado(string resultado) =>
        string.Equals(resultado?.Trim(), "CUMPLE", StringComparison.OrdinalIgnoreCase)
            ? ResultadoCumplimiento.Cumple
            : ResultadoCumplimiento.NoCumple;
}

/// <summary>
/// Solicitudes de renovación de los programas del coordinador con el nombre del becario y la última evaluación
/// (HU-26.2 pasos 1–2). El filtro por programa se aplica en SQL (Anexo A HU-26.2).
/// </summary>
public sealed class ConsultaSolicitudesRenovacionEfCore(BecaDbContext db) : IConsultaSolicitudesRenovacion
{
    public async Task<IReadOnlyList<SolicitudRenovacionResumenDto>> ListarAsync(
        IReadOnlyCollection<Guid> programaIds,
        EstadoSolicitudRenovacion? estado,
        CancellationToken ct = default)
    {
        var ids = programaIds.ToList();

        var filas = await (
            from s in db.SolicitudesRenovacion.AsNoTracking()
            join b in db.Becas.AsNoTracking() on EF.Property<Guid>(s, "beca_id") equals b.Id
            join p in db.ReferenciasPersonas.AsNoTracking() on b.PostulanteId equals p.PersonaId into personas
            from p in personas.DefaultIfEmpty()
            join c in db.CumplimientosBecas.AsNoTracking() on b.Id equals c.BecaId into cumplimientos
            from c in cumplimientos.DefaultIfEmpty()
            where ids.Contains(b.ProgramaId) && (estado == null || s.Estado == estado)
            select new
            {
                s.Id,
                BecaId = b.Id,
                b.ProgramaId,
                Nombre = p == null ? null : p.NombreCompleto,
                s.Periodo,
                s.Estado,
                Monto = s.MontoComprometido.Cantidad,
                Moneda = s.MontoComprometido.Moneda,
                s.ExcedeDuracionOriginal,
                s.SolicitadaUtc,
                Resultado = c == null ? null : c.Resultado,
                PeriodoCumplimiento = c == null ? null : c.CodigoPeriodo
            })
            .ToListAsync(ct);

        return filas
            .OrderBy(f => f.SolicitadaUtc)
            .Select(f => new SolicitudRenovacionResumenDto(
                f.Id,
                f.BecaId,
                f.ProgramaId,
                f.Nombre ?? "Becario",
                f.Periodo.Valor,
                f.Estado.ToString().ToUpperInvariant(),
                f.Monto,
                f.Moneda,
                f.ExcedeDuracionOriginal,
                f.SolicitadaUtc,
                f.Resultado,
                f.PeriodoCumplimiento))
            .ToList();
    }
}
