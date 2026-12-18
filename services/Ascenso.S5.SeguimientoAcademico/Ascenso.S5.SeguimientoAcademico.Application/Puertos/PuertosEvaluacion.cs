using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S5.SeguimientoAcademico.Application.Puertos;

/// <summary>
/// Condiciones de permanencia vigentes de cada programa, según la referencia local que alimenta
/// <c>CondicionesPermanenciaConfiguradas.v1</c> de S2 (design.md §3). <c>null</c> si S5 no las conoce.
/// </summary>
public interface IConsultaCondicionesPrograma
{
    Task<CondicionesPermanenciaPrograma?> ObtenerAsync(Guid programaId, CancellationToken ct = default);
}

/// <summary>Reporte académico de un programa que todavía no tiene evaluación de cumplimiento (HU-25.1 paso 4).</summary>
public sealed record ReportePendienteEvaluacion(
    Guid ReporteId,
    Guid BecaId,
    Guid ProgramaId,
    Guid PostulanteId,
    string CodigoPeriodo,
    OrigenReporte Origen,
    bool Tardio,
    DateTimeOffset EntregadoUtc);

/// <summary>
/// Lectura de los reportes pendientes de evaluación. El filtro por programas se aplica en la consulta de datos
/// (Anexo A HU-25.1) y no se filtra por origen del reporte (HU-25.1 E11).
/// </summary>
public interface IConsultaEvaluacionesSeguimiento
{
    Task<IReadOnlyList<ReportePendienteEvaluacion>> ListarPendientesAsync(
        IReadOnlyCollection<Guid> programaIds,
        string? codigoPeriodo,
        CancellationToken ct = default);
}

/// <summary>
/// Otra sesión registró la evaluación del mismo reporte entre la comprobación y la escritura (índice único;
/// HU-25.1 FA-5, design.md §7).
/// </summary>
public sealed class ExcepcionEvaluacionDuplicada(Exception? causa = null)
    : ExcepcionDeDominio(MensajesSeguimiento.EvaluacionYaRegistrada, "EVALUACION_YA_REGISTRADA")
{
    public Exception? Causa { get; } = causa;
}
