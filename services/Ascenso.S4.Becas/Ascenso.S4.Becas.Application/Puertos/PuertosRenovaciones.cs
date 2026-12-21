using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>Última evaluación de cumplimiento conocida de una beca, proyectada desde S5 (RF-25, HU-26.2).</summary>
public sealed record CumplimientoBecaDto(
    Guid EvaluacionCumplimientoId,
    ResultadoCumplimiento Resultado,
    string CodigoPeriodo,
    DateTimeOffset EvaluadoUtc);

/// <summary>
/// Consulta de la proyección local <c>referencia_cumplimiento_becas</c>, alimentada por <c>CumplimientoEvaluado.v1</c>.
/// S4 no consulta a S5 de forma síncrona (ADR-02).
/// </summary>
public interface IConsultaCumplimientoBeca
{
    Task<CumplimientoBecaDto?> ObtenerUltimaAsync(Guid becaId, CancellationToken ct = default);
}

/// <summary>Fila de la lista de solicitudes de renovación del coordinador (HU-26.2 paso 1).</summary>
public sealed record SolicitudRenovacionResumenDto(
    Guid SolicitudId,
    Guid BecaId,
    Guid ProgramaId,
    string NombreBecario,
    string CodigoPeriodo,
    string Estado,
    decimal MontoComprometido,
    string Moneda,
    bool ExcedeDuracionOriginal,
    DateTimeOffset SolicitadaUtc,
    string? ResultadoCumplimiento,
    string? PeriodoCumplimiento);

/// <summary>
/// Lista de solicitudes de renovación de los programas indicados; el filtro por programa se aplica en SQL
/// (Anexo A HU-26.2, RF-37).
/// </summary>
public interface IConsultaSolicitudesRenovacion
{
    Task<IReadOnlyList<SolicitudRenovacionResumenDto>> ListarAsync(
        IReadOnlyCollection<Guid> programaIds,
        EstadoSolicitudRenovacion? estado,
        CancellationToken ct = default);
}

/// <summary>Beca del programa sin solicitud de renovación para el periodo de la ventana (HU-26.2 paso 6, E6).</summary>
public sealed record BecaSinSolicitudDto(
    Guid BecaId,
    string NombreBecario,
    string Estado,
    bool TieneExcepcion);

/// <summary>
/// Consultas del cierre de ventanas de renovación (RF-26, HU-26.2; design.md §3 de inactivar-becas-no-renovadas).
/// Paginadas y filtradas en SQL; el dominio repite las reglas antes de escribir (Anexo A HU-26.2).
/// </summary>
public interface IConsultaCierreRenovacion
{
    /// <summary>Ventanas cuyo día de cierre ya pasó (UTC-4) y que aún no completaron el cierre.</summary>
    Task<IReadOnlyList<Guid>> ListarVentanasPorCompletarAsync(DateTimeOffset ahoraUtc, CancellationToken ct = default);

    /// <summary>
    /// Becas Activa del programa sin solicitud Pendiente o Aprobada, sin excepción y sin tramo para el periodo,
    /// ordenadas por Id y posteriores a <paramref name="despuesDe"/>.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListarIdsCandidatasInactivacionAsync(
        Guid programaId,
        string codigoPeriodo,
        Guid? despuesDe,
        int tamano,
        CancellationToken ct = default);

    Task<bool> ExisteSolicitudPendienteAsync(Guid programaId, string codigoPeriodo, CancellationToken ct = default);

    /// <summary>Becas del programa sin solicitud para el periodo: Activa (con o sin excepción) o inactivadas por el cierre.</summary>
    Task<IReadOnlyList<BecaSinSolicitudDto>> ListarBecasSinSolicitudAsync(
        Guid programaId,
        string codigoPeriodo,
        CancellationToken ct = default);
}

/// <summary>
/// Inicio de periodo pendiente de aplicar (HU-38.2): S4 lo guarda al recibir <c>PeriodoMarcadoActual.v1</c> de S2 y el
/// proceso programado pasa a Activa las becas Renovada para ese periodo.
/// </summary>
public sealed record InicioPeriodoPendiente(Guid Id, string CodigoPeriodo, DateTimeOffset MarcadoEnUtc);

/// <summary>Inicios de periodo recibidos de S2 (activar-becas-renovadas-al-iniciar-periodo, design decisión 3 y 4).</summary>
public interface IInicioPeriodoRepositorio
{
    /// <summary>Inicios sin completar ni reemplazar, del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<InicioPeriodoPendiente>> ListarPendientesAsync(CancellationToken ct = default);

    /// <summary>Marca de tiempo del periodo marcado más reciente que S4 recibió, esté o no completado.</summary>
    Task<DateTimeOffset?> ObtenerUltimoMarcadoUtcAsync(CancellationToken ct = default);

    Task MarcarCompletadoAsync(Guid id, DateTimeOffset ahoraUtc, CancellationToken ct = default);

    /// <summary>Otro periodo se marcó después: este inicio ya no se aplica (HU-38.2 E6).</summary>
    Task MarcarReemplazadoAsync(Guid id, DateTimeOffset ahoraUtc, CancellationToken ct = default);
}

/// <summary>Becas candidatas a volver a Activa al iniciar el periodo (HU-38.2).</summary>
public interface IConsultaInicioPeriodo
{
    /// <summary>
    /// Becas Renovada con un tramo de renovación para el periodo, ordenadas por Id y posteriores a
    /// <paramref name="despuesDe"/>. El dominio repite el filtro antes de escribir.
    /// </summary>
    Task<IReadOnlyList<Guid>> ListarIdsCandidatasInicioPeriodoAsync(
        string codigoPeriodo,
        Guid? despuesDe,
        int tamano,
        CancellationToken ct = default);
}
