using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Copia inmutable de las condiciones de permanencia incluidas en la oferta (DDD_v3.3 §11a).
/// </summary>
public sealed class CondicionesPermanencia
{
    public decimal PromedioMinimo { get; private set; }
    public int HorasServicio { get; private set; }
    public string ReportesExigidos { get; private set; } = string.Empty;

    private CondicionesPermanencia()
    {
    }

    public CondicionesPermanencia(decimal promedioMinimo, int horasServicio, string? reportesExigidos)
    {
        if (promedioMinimo < 0m)
        {
            throw new ExcepcionDeDominio("El promedio mínimo de permanencia no puede ser negativo.", "CONDICIONES_PROMEDIO_INVALIDO");
        }

        if (horasServicio < 0)
        {
            throw new ExcepcionDeDominio("Las horas de servicio exigidas no pueden ser negativas.", "CONDICIONES_HORAS_INVALIDAS");
        }

        PromedioMinimo = promedioMinimo;
        HorasServicio = horasServicio;
        ReportesExigidos = reportesExigidos?.Trim() ?? string.Empty;
    }
}
