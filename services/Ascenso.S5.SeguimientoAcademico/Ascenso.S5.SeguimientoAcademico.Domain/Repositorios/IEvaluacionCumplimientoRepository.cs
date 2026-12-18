using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;

/// <summary>
/// Repositorio del agregado EvaluacionCumplimiento (DDD_v3.3 §12 y §19). Una evaluación por reporte: la escritura
/// concurrente de una segunda evaluación la rechaza el índice único (HU-25.1 FA-5).
/// </summary>
public interface IEvaluacionCumplimientoRepository
{
    Task<EvaluacionCumplimiento?> ObtenerPorReporteAsync(Guid reporteId, CancellationToken ct = default);

    Task<bool> ExisteParaReporteAsync(Guid reporteId, CancellationToken ct = default);

    Task AgregarAsync(EvaluacionCumplimiento evaluacion, CancellationToken ct = default);
}
