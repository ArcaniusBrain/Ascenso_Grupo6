namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Detalle de un beneficio vigente reportado por S4 para un postulante (HU-01.2, C2, C3, S6).
/// </summary>
public sealed record BeneficioVigenteS4(
    Guid? BecaId,
    Guid? OfertaId,
    Guid? ProgramaId,
    string CodigoPeriodo,
    string Alcance,
    decimal MontoPeriodo,
    string Moneda,
    string Estado);

/// <summary>
/// Resultado consolidado de la consulta síncrona de beneficios vigentes en S4 (R39, fail closed).
/// </summary>
public sealed record ResultadoBeneficiosPersonaS4(
    bool TieneBecaActiva,
    DateTimeOffset ConsultadoEnUtc,
    IReadOnlyList<BeneficioVigenteS4> Beneficios,
    bool DetalleIncompletoConBecaActiva = false);

/// <summary>
/// Puerto síncrono S3 -> S4 para comprobar beneficios vigentes antes de registrar una postulación (HU-01.2, R39, ADR-02).
/// </summary>
public interface IConsultaBeneficiosPersona
{
    Task<ResultadoBeneficiosPersonaS4> ConsultarBeneficiosVigentesAsync(
        Guid postulanteId,
        string codigoPeriodo,
        CancellationToken ct = default);
}
