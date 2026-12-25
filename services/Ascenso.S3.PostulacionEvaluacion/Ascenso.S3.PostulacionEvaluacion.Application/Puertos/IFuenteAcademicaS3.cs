using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Puerto de obtención de promedio académico certificado para verificación de elegibilidad en S3 (C5, R35, ADR-02).
/// Garantiza precedencia estricta API_UNIVERSIDAD > REGISTRO_MANUAL sin llamadas síncronas a S5.
/// </summary>
public interface IFuenteAcademicaS3
{
    Task<PromedioCertificado?> ObtenerPromedioAsync(
        Guid postulanteId,
        Guid universidadId,
        string codigoPeriodo,
        CancellationToken ct = default);
}
