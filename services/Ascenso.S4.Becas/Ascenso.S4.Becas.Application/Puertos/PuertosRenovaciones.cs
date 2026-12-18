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
