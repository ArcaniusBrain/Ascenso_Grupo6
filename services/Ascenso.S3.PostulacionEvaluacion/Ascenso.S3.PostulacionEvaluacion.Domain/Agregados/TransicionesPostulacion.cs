namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

/// <summary>
/// Máquina de estados explícita de la postulación (DDD v3.3 §15.1, patrón TransicionesBeca).
/// </summary>
public static class TransicionesPostulacion
{
    private static readonly IReadOnlySet<(EstadoPostulacion Origen, EstadoPostulacion Destino)> Permitidas =
        new HashSet<(EstadoPostulacion, EstadoPostulacion)>
        {
            (EstadoPostulacion.Recibida, EstadoPostulacion.EnVerificacion),
            (EstadoPostulacion.Recibida, EstadoPostulacion.Retirada),
            (EstadoPostulacion.EnVerificacion, EstadoPostulacion.EnEvaluacion),
            (EstadoPostulacion.EnVerificacion, EstadoPostulacion.NoElegible),
            (EstadoPostulacion.EnVerificacion, EstadoPostulacion.Retirada),
            (EstadoPostulacion.NoElegible, EstadoPostulacion.EnEvaluacion),
            (EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Otorgada),
            (EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Retirada),
            (EstadoPostulacion.EnEvaluacion, EstadoPostulacion.Rechazada)
        };

    public static bool Permite(EstadoPostulacion origen, EstadoPostulacion destino)
        => Permitidas.Contains((origen, destino));

    public static bool EsFinal(EstadoPostulacion estado)
        => estado is EstadoPostulacion.Otorgada or EstadoPostulacion.Rechazada or EstadoPostulacion.Retirada;

    public static bool PermiteRetiroVoluntario(EstadoPostulacion estado)
        => estado is EstadoPostulacion.Recibida or EstadoPostulacion.EnVerificacion;
}
