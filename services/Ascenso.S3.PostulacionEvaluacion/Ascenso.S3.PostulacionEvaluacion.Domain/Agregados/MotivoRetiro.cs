namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

/// <summary>
/// Motivo por el cual una postulación pasó a estado Retirada (DDD v3.3 D-9, HU-05.1).
/// </summary>
public enum MotivoRetiro
{
    Voluntario = 1,
    OfertaRechazada = 2,
    OfertaExpirada = 3
}
