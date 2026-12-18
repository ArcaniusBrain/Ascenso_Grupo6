using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Eventos;

/// <summary>Reporte académico registrado (DDD_v3.3 §12). Insumo de la evaluación de permanencia (RF-25).</summary>
public sealed record ReporteAcademicoRegistrado(
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    OrigenReporte Origen,
    bool Tardio,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>
/// Incumplimiento de permanencia detectado al evaluar un reporte (DDD_v3.3 §12, HU-25.1). No cambia por sí solo el
/// estado de la beca: deja el caso pendiente de consecuencia (HU-25.2).
/// </summary>
public sealed record IncumplimientoDetectado(
    Guid EvaluacionCumplimientoId,
    Guid ReporteId,
    Guid BecaId,
    string CodigoPeriodo,
    IReadOnlyList<string> CondicionesIncumplidas,
    DateTimeOffset Fecha) : IEventoDeDominio;
