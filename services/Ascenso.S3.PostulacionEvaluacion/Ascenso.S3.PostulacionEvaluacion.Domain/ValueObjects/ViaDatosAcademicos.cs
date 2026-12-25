namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

/// <summary>
/// Vía de entrada del promedio académico evaluado en la verificación de elegibilidad (C5, R35).
/// </summary>
public enum ViaDatosAcademicos
{
    API_UNIVERSIDAD = 1,
    REGISTRO_MANUAL = 2,
    NO_APLICA = 3
}
