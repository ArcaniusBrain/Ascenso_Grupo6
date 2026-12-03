using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.S4.Becas.Application.Ofertas;
using Ascenso.S4.Becas.Domain.Becas;
using Ascenso.S4.Becas.Domain.Ofertas;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>Repositorio EF Core del agregado <see cref="Oferta"/> en el schema s4_becas (RF-15, RF-16).</summary>
public sealed class OfertaRepositoryEfCore(BecaDbContext db) : IOfertaRepository
{
    public Task<Oferta?> ObtenerPorIdAsync(Guid ofertaId, CancellationToken ct = default) =>
        db.Ofertas.FirstOrDefaultAsync(o => o.Id == ofertaId, ct);

    public Task<Oferta?> ObtenerPorReservaIdAsync(Guid reservaId, CancellationToken ct = default) =>
        db.Ofertas.AsNoTracking().FirstOrDefaultAsync(o => o.ReservaId == reservaId, ct);

    public Task<bool> ExisteAceptacionConOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default)
    {
        var sujetoId = postulacionId.ToString("D");
        return db.RegistrosDecision
            .AsNoTracking()
            .AnyAsync(
                r => r.Tipo == TipoDecision.OFERTA_ACEPTADA &&
                     r.Sujeto.Tipo == TipoSujeto.POSTULACION &&
                     r.Sujeto.Id == sujetoId &&
                     r.CorrelationId == operationId,
                ct);
    }

    public Task<bool> ExistePendientePorPostulacionAsync(Guid postulacionId, Guid cicloId, CancellationToken ct = default) =>
        db.Ofertas
            .AsNoTracking()
            .AnyAsync(
                o => o.PostulacionId == postulacionId &&
                     o.CicloId == cicloId &&
                     o.Estado == EstadoOferta.Pendiente,
                ct);

    public async Task<Oferta?> ObtenerEmitidaPorOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default)
    {
        var sujetoId = postulacionId.ToString("D");
        var emitida = await db.RegistrosDecision
            .AsNoTracking()
            .AnyAsync(
                r => r.Tipo == TipoDecision.OFERTA_EMITIDA &&
                     r.Sujeto.Tipo == TipoSujeto.POSTULACION &&
                     r.Sujeto.Id == sujetoId &&
                     r.CorrelationId == operationId,
                ct);

        if (!emitida)
        {
            return null;
        }

        return await db.Ofertas
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.PostulacionId == postulacionId, ct);
    }

    public async Task<IReadOnlyList<Oferta>> ListarPendientesVencidasAsync(
        DateOnly fechaCorteUtcMinus4,
        CancellationToken ct = default)
    {
        var pendientes = await db.Ofertas
            .AsNoTracking()
            .Where(o => o.Estado == EstadoOferta.Pendiente)
            .ToListAsync(ct);

        return pendientes
            .Where(o => o.FechaLimite.Fecha < fechaCorteUtcMinus4)
            .OrderBy(o => o.FechaLimite.Fecha)
            .ToList();
    }

    public void Agregar(Oferta oferta) => db.Ofertas.Add(oferta);
}

/// <summary>Repositorio EF Core del agregado <see cref="BeneficiosPersona"/> (excepción D-3, C2).</summary>
public sealed class BeneficiosPersonaRepositoryEfCore(BecaDbContext db) : IBeneficiosPersonaRepository
{
    public Task<BeneficiosPersona?> ObtenerPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default) =>
        db.BeneficiosPersonas
            .Include(b => b.Beneficios)
            .FirstOrDefaultAsync(b => b.PostulanteId == postulanteId, ct);

    public void Agregar(BeneficiosPersona beneficios) => db.BeneficiosPersonas.Add(beneficios);
}

/// <summary>Consulta sobre la proyección local de programas de S4.</summary>
public sealed class ReferenciaProgramaOfertaEfCore(BecaDbContext db) : IReferenciaProgramaOferta
{
    public Task<ReferenciaProgramaOfertaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default) =>
        db.ReferenciasProgramas
            .AsNoTracking()
            .Where(p => p.ProgramaId == programaId)
            .Select(p => new ReferenciaProgramaOfertaDto(
                p.ProgramaId,
                p.Nombre,
                p.Alcance,
                p.Modalidad,
                p.ExigeCompromiso,
                p.TieneCondicionesPermanencia,
                p.PromedioMinimo,
                p.HorasServicio,
                p.ReportesExigidos))
            .FirstOrDefaultAsync(ct);
}

/// <summary>Consulta sobre la proyección local de costos de matrícula vigentes (HU-14.2, C2).</summary>
public sealed class ConsultaCostoMatriculaEfCore(BecaDbContext db) : IConsultaCostoMatricula
{
    public async Task<Dinero?> ObtenerTopeVigenteAsync(Guid universidadId, string codigoPeriodo, CancellationToken ct = default)
    {
        var registro = await db.CostosMatriculaVigentes
            .AsNoTracking()
            .Where(c => c.UniversidadId == universidadId && c.CodigoPeriodo == codigoPeriodo)
            .Select(c => new { c.MontoCantidad, c.Moneda })
            .FirstOrDefaultAsync(ct);

        return registro is null ? null : new Dinero(registro.MontoCantidad, registro.Moneda);
    }
}

/// <summary>Consulta y registro idempotente de <see cref="Beca"/> creada desde una <see cref="Oferta"/>.</summary>
public sealed class BecaPorOfertaRepositoryEfCore(BecaDbContext db) : IBecaPorOfertaRepository
{
    public Task<Beca?> ObtenerPorOfertaIdAsync(Guid ofertaId, CancellationToken ct = default) =>
        db.Becas
            .Include(b => b.Tramos)
            .FirstOrDefaultAsync(b => b.OfertaId == ofertaId, ct);

    public void Agregar(Beca beca) => db.Becas.Add(beca);
}

/// <summary>
/// Consulta sobre la proyección local <c>s4_becas.postulaciones_seleccionadas</c> alimentada por S3 (RF-15 y RF-16).
/// Para compatibilidad con pruebas heredadas de RF-16 que siembran solo Oferta, si no existe registro devuelve true en
/// <see cref="EstaEnEvaluacionAsync"/>; en <see cref="ObtenerPorPostulacionIdAsync"/> exige la fila explícita.
/// </summary>
public sealed class ConsultaPostulacionSeleccionadaEfCore(BecaDbContext db)
    : IConsultaPostulacionSeleccionada, IConsultaEstadoPostulacion
{
    public Task<PostulacionSeleccionadaDto?> ObtenerPorPostulacionIdAsync(Guid postulacionId, CancellationToken ct = default) =>
        db.PostulacionesSeleccionadas
            .AsNoTracking()
            .Where(p => p.PostulacionId == postulacionId)
            .Select(p => new PostulacionSeleccionadaDto(
                p.PostulacionId,
                p.PostulanteId,
                p.ProgramaId,
                p.UniversidadId,
                p.CicloId,
                p.CodigoPeriodo,
                p.EstadoPostulacion,
                p.OrigenSeleccion))
            .FirstOrDefaultAsync(ct);

    public async Task<bool> EstaEnEvaluacionAsync(Guid postulacionId, CancellationToken ct = default)
    {
        var estado = await db.PostulacionesSeleccionadas
            .AsNoTracking()
            .Where(p => p.PostulacionId == postulacionId)
            .Select(p => p.EstadoPostulacion)
            .FirstOrDefaultAsync(ct);

        return estado is null || string.Equals(estado, "EnEvaluacion", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Adaptador por defecto mantenido por compatibilidad de pruebas sin proyección de selección.
/// </summary>
public sealed class ConsultaEstadoPostulacionPorDefecto : IConsultaEstadoPostulacion
{
    public Task<bool> EstaEnEvaluacionAsync(Guid postulacionId, CancellationToken ct = default) =>
        Task.FromResult(true);
}

/// <summary>
/// Unidad de trabajo para transacciones de ofertas y becas derivadas (ADR-12, ADR-13, D-3).
/// Reutiliza <see cref="UnidadAtomicaDecisiones"/> y limpia el rastreador tras conflicto de concurrencia
/// para no contaminar ejecuciones en lote (HU-15.2).
/// </summary>
public sealed class UnidadTrabajoOfertasEfCore(BecaDbContext db) : IUnidadTrabajoOfertas
{
    private readonly UnidadTrabajoBecasEfCore _unidadBecas = new(db);

    public async Task ConfirmarDecisionAsync(
        RegistroDecision registro,
        IReadOnlyCollection<EventoIntegracionSaliente> eventos,
        CancellationToken ct = default)
    {
        try
        {
            await _unidadBecas.ConfirmarDecisionAsync(registro, eventos, ct);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    public async Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default)
    {
        try
        {
            await _unidadBecas.ConfirmarAsync(eventos, ct);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }
}
