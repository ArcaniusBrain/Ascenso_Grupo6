namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

/// <summary>
/// Estados del ciclo de vida de una postulación (DDD v3.3 §15.1, HU-01.1, HU-05.1).
/// </summary>
public enum EstadoPostulacion
{
    Recibida = 1,
    EnVerificacion = 2,
    NoElegible = 3,
    EnEvaluacion = 4,
    Otorgada = 5,
    Rechazada = 6,
    Retirada = 7
}
