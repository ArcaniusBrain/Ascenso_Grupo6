using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.S4.Becas.Application.Ofertas;
using Ascenso.S4.Becas.Domain.Becas;
using Ascenso.S4.Becas.Domain.Ofertas;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>Repositorio EF Core del agregado <see cref="Oferta"/> en el schema s4_becas (RF-16).</summary>
public sealed class OfertaRepositoryEfCore(BecaDbContext db) : IOfertaRepository
{
    public Task<Oferta?> ObtenerPorIdAsync(Guid ofertaId, CancellationToken ct = default) =>
        db.Ofertas.FirstOrDefaultAsync(o => o.Id == ofertaId, ct);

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
            .Select(p => new ReferenciaProgramaOfertaDto(p.ProgramaId, p.Nombre, p.Alcance, p.Modalidad))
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
/// Adaptador por defecto mientras S3 no sincronice el agregado Postulacion hacia S4:
/// asume que la postulación continúa En evaluación salvo integración/doble explícito en pruebas (HU-16.1 FA-6).
/// </summary>
public sealed class ConsultaEstadoPostulacionPorDefecto : IConsultaEstadoPostulacion
{
    public Task<bool> EstaEnEvaluacionAsync(Guid postulacionId, CancellationToken ct = default) =>
        Task.FromResult(true);
}

/// <summary>
/// Unidad de trabajo para transacciones de ofertas y becas derivadas (ADR-12, ADR-13, D-3).
/// Reutiliza <see cref="UnidadAtomicaDecisiones"/> y la traducción de concurrencia de S4.
/// </summary>
public sealed class UnidadTrabajoOfertasEfCore(BecaDbContext db) : IUnidadTrabajoOfertas
{
    private readonly UnidadTrabajoBecasEfCore _unidadBecas = new(db);

    public Task ConfirmarDecisionAsync(
        RegistroDecision registro,
        IReadOnlyCollection<EventoIntegracionSaliente> eventos,
        CancellationToken ct = default) =>
        _unidadBecas.ConfirmarDecisionAsync(registro, eventos, ct);

    public Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default) =>
        _unidadBecas.ConfirmarAsync(eventos, ct);
}
