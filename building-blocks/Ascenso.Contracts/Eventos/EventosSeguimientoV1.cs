namespace Ascenso.Contracts.Eventos;

public sealed record ReporteAcademicoRegistradoV1(
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    decimal Promedio,
    int MateriasAprobadas,
    int MateriasReprobadas,
    string EstadoMatriculaOriginal,
    string EstadoMatriculaClasificado,
    string OrigenReporte,
    bool Tardio);

public sealed record IncumplimientoDetectadoV1(
    Guid EvaluacionCumplimientoId,
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    IReadOnlyList<string> CondicionesIncumplidas);

/// <summary>
/// Resultado de cada evaluación de cumplimiento, favorable o no (RF-25, HU-25.1). Lo consume S4 para conocer la última
/// evaluación de cada beca al aprobar una renovación (RF-26, HU-26.2). <c>Resultado</c> es <c>CUMPLE</c> o
/// <c>NO_CUMPLE</c>. <c>IncumplimientoDetectado.v1</c> sigue publicándose aparte para las consecuencias (HU-25.2).
/// </summary>
public sealed record CumplimientoEvaluadoV1(
    Guid EvaluacionCumplimientoId,
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    string Resultado,
    DateTimeOffset EvaluadoUtc);

/// <summary>
/// Envío de reportes por API recibido y guardado (RF-24, HU-24.3). Interno de S5: lo publica al aceptar el lote y lo
/// consume su propio proceso en segundo plano. No lleva datos académicos.
/// </summary>
public sealed record LoteAcademicoRecibidoV1(
    Guid UniversidadId,
    Guid LoteId,
    DateTimeOffset RecibidoUtc);
