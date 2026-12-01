namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Puerto de Application para consultar el catálogo de S2 (periodos académicos, programas
/// y fechas de inicio de inscripciones por universidad y periodo) sin leer su schema de PostgreSQL (ADR-05, ADR-26).
/// </summary>
public interface IConsultorCatalogoS2
{
    Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default);

    Task<bool> ProgramaExisteAsync(Guid programaId, CancellationToken ct = default);

    Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(
        Guid universidadId,
        string codigoPeriodo,
        CancellationToken ct = default);
}
