using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.S4.Becas.Domain.Becas;
using Ascenso.S4.Becas.Domain.Ofertas;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Application.Ofertas;

/// <summary>Repositorio de <see cref="Oferta"/> en el schema s4_becas (DDD_v3.3 §11a).</summary>
public interface IOfertaRepository
{
    Task<Oferta?> ObtenerPorIdAsync(Guid ofertaId, CancellationToken ct = default);

    Task<bool> ExisteAceptacionConOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default);
}

/// <summary>Repositorio de <see cref="BeneficiosPersona"/> para la regla C2 y excepción D-3.</summary>
public interface IBeneficiosPersonaRepository
{
    Task<BeneficiosPersona?> ObtenerPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default);

    void Agregar(BeneficiosPersona beneficios);
}

/// <summary>Datos mínimos de la proyección local de programa necesarios al aceptar una oferta.</summary>
public sealed record ReferenciaProgramaOfertaDto(
    Guid ProgramaId,
    string Nombre,
    Alcance Alcance,
    ModalidadPago Modalidad);

/// <summary>Consulta de la proyección local de programas en s4_becas (sin leer schema s2).</summary>
public interface IReferenciaProgramaOferta
{
    Task<ReferenciaProgramaOfertaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default);
}

/// <summary>
/// Consulta el costo de matrícula vigente de la universidad para el periodo (HU-14.2, C2).
/// Se proyecta localmente en s4_becas mediante <c>CostoMatriculaVigente.v1</c>.
/// </summary>
public interface IConsultaCostoMatricula
{
    Task<Dinero?> ObtenerTopeVigenteAsync(Guid universidadId, string codigoPeriodo, CancellationToken ct = default);
}

/// <summary>
/// Verifica si la postulación asociada sigue En evaluación (HU-16.1 FA-6 / Escenario 9).
/// Puerto desacoplado hasta que S3 exponga y sincronice el agregado Postulacion.
/// </summary>
public interface IConsultaEstadoPostulacion
{
    Task<bool> EstaEnEvaluacionAsync(Guid postulacionId, CancellationToken ct = default);
}

/// <summary>Acceso para crear de forma idempotente la <see cref="Beca"/> a partir de una oferta aceptada.</summary>
public interface IBecaPorOfertaRepository
{
    Task<Beca?> ObtenerPorOfertaIdAsync(Guid ofertaId, CancellationToken ct = default);

    void Agregar(Beca beca);
}

/// <summary>
/// Unidad de trabajo para transacciones de ofertas y creación de beca con RegistroDecision y Outbox (ADR-12, ADR-13).
/// </summary>
public interface IUnidadTrabajoOfertas
{
    Task ConfirmarDecisionAsync(
        RegistroDecision registro,
        IReadOnlyCollection<EventoIntegracionSaliente> eventos,
        CancellationToken ct = default);

    Task ConfirmarAsync(
        IReadOnlyCollection<EventoIntegracionSaliente> eventos,
        CancellationToken ct = default);
}
