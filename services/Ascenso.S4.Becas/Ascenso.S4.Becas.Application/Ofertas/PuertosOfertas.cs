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

    Task<Oferta?> ObtenerPorReservaIdAsync(Guid reservaId, CancellationToken ct = default);

    Task<bool> ExisteAceptacionConOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default);

    Task<bool> ExistePendientePorPostulacionAsync(Guid postulacionId, Guid cicloId, CancellationToken ct = default);

    Task<Oferta?> ObtenerEmitidaPorOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default);

    Task<IReadOnlyList<Oferta>> ListarPendientesVencidasAsync(DateOnly fechaCorteUtcMinus4, CancellationToken ct = default);

    void Agregar(Oferta oferta);
}

/// <summary>Repositorio de <see cref="BeneficiosPersona"/> para la regla C2 y excepción D-3.</summary>
public interface IBeneficiosPersonaRepository
{
    Task<BeneficiosPersona?> ObtenerPorPostulanteAsync(Guid postulanteId, CancellationToken ct = default);

    void Agregar(BeneficiosPersona beneficios);
}

/// <summary>Datos mínimos de la proyección local de programa necesarios al emitir y aceptar una oferta.</summary>
public sealed record ReferenciaProgramaOfertaDto(
    Guid ProgramaId,
    string Nombre,
    Alcance Alcance,
    ModalidadPago Modalidad,
    bool ExigeCompromiso = false,
    bool TieneCondicionesPermanencia = true,
    string? PromedioMinimo = null,
    int? HorasServicio = null,
    string? ReportesExigidos = null);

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

/// <summary>Datos proyectados de una postulación seleccionada recibida desde S3 (RF-15).</summary>
public sealed record PostulacionSeleccionadaDto(
    Guid PostulacionId,
    Guid PostulanteId,
    Guid ProgramaId,
    Guid UniversidadId,
    Guid CicloId,
    string CodigoPeriodo,
    string EstadoPostulacion,
    string OrigenSeleccion = "Ranking");

/// <summary>Consulta sobre la proyección local de postulaciones seleccionadas en s4_becas (alimentada desde S3).</summary>
public interface IConsultaPostulacionSeleccionada
{
    Task<PostulacionSeleccionadaDto?> ObtenerPorPostulacionIdAsync(Guid postulacionId, CancellationToken ct = default);
}

/// <summary>Respuesta autoritativa de S2 al reservar o liberar presupuesto para una oferta (R32, ADR-02).</summary>
public sealed record ResultadoReservaS2(
    Guid ReservaId,
    string Estado,
    decimal MontoCalculado,
    int DuracionPeriodos,
    string Moneda);

/// <summary>Cliente privado S4 -> S2 para reservar y liberar fondos y cupos (ADR-02, contracts/openapi-interno.yaml).</summary>
public interface IClienteReservasS2
{
    Task<ResultadoReservaS2> ReservarOfertaAsync(
        Guid programaId,
        Guid postulacionId,
        Guid cicloId,
        Guid operationId,
        string? codigoPeriodo,
        CancellationToken ct = default);

    Task<ResultadoReservaS2> LiberarReservaAsync(
        Guid reservaId,
        Guid operationId,
        string motivo,
        CancellationToken ct = default);
}

/// <summary>Solicitud de generación y guardado de carta de otorgamiento en almacenamiento privado (ADR-06).</summary>
public sealed record SolicitudCartaOferta(
    Guid OfertaId,
    Guid PostulacionId,
    Guid PostulanteId,
    Guid ProgramaId,
    string NombrePrograma,
    string CodigoPeriodo,
    decimal MontoPorPeriodo,
    int DuracionPeriodos,
    string Moneda,
    CondicionesPermanencia Condiciones,
    DateOnly FechaLimite);

/// <summary>Adaptador ACL de almacenamiento privado de archivos de la Fundación (Firebase Storage, DDD §5).</summary>
public interface IAlmacenamientoArchivos
{
    Task<ReferenciaArchivo> GuardarCartaOfertaAsync(SolicitudCartaOferta solicitud, CancellationToken ct = default);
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
