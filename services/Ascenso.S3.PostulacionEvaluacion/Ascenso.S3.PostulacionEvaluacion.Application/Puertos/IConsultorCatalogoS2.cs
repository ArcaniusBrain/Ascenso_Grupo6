using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;

namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Resumen de programa consultado en S2 para evaluar elegibilidad y prevención de doble beneficio (HU-01.2, C2, C17).
/// </summary>
public sealed record ResumenProgramaS2(
    Guid ProgramaId,
    string Nombre,
    AlcancePrograma Alcance,
    bool PermiteAcumulacion,
    decimal MontoPeriodo,
    string Moneda,
    IReadOnlyCollection<Guid>? UniversidadesPermitidas = null,
    IReadOnlyCollection<string>? CarrerasPermitidas = null,
    bool Activo = true)
{
    public int? DuracionPeriodos { get; init; }
}

/// <summary>
/// Resumen de universidad aliada consultada en S2 incluyendo costo de matrícula vigente del periodo (HU-01.1, HU-01.2, C3, C4).
/// </summary>
public sealed record ResumenUniversidadS2(
    Guid UniversidadId,
    string Nombre,
    bool Activa,
    IReadOnlyCollection<string>? CarrerasHabilitadas = null,
    decimal? CostoMatriculaVigente = null,
    string? MonedaMatricula = null,
    DateOnly? InicioInscripciones = null);

/// <summary>
/// Puerto de Application para consultar el catálogo de S2 (periodos académicos, programas,
/// universidades aliadas y fechas de inicio de inscripciones por universidad y periodo)
/// sin leer su schema de PostgreSQL (ADR-05, ADR-26).
/// </summary>
public interface IConsultorCatalogoS2
{
    Task<bool> PeriodoExisteAsync(string codigoPeriodo, CancellationToken ct = default);

    Task<bool> ProgramaExisteAsync(Guid programaId, CancellationToken ct = default);

    Task<DateOnly?> ObtenerInicioInscripcionesUniversidadAsync(
        Guid universidadId,
        string codigoPeriodo,
        CancellationToken ct = default);

    Task<ResumenProgramaS2?> ObtenerProgramaAsync(
        Guid programaId,
        CancellationToken ct = default);

    Task<ResumenUniversidadS2?> ObtenerUniversidadAliadaAsync(
        Guid universidadId,
        string codigoPeriodo,
        CancellationToken ct = default);
}
