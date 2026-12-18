using System.Globalization;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Agregados;

/// <summary>
/// Condiciones de permanencia de un programa tal como las conoce S5 (copia de <c>CondicionesPermanencia</c> de S2,
/// HU-11.2, recibida por <c>CondicionesPermanenciaConfiguradas.v1</c>). Value object inmutable: solo enumera las
/// condiciones que el coordinador debe marcar al evaluar un reporte (RF-25, HU-25.1; design.md §2).
/// </summary>
public sealed class CondicionesPermanenciaPrograma
{
    private static readonly NumberFormatInfo FormatoComaDecimal = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = string.Empty
    };

    public decimal PromedioMinimo { get; }
    public bool ExigeHorasServicio { get; }
    public int? HorasServicio { get; }
    public IReadOnlyList<string> ReportesExigidos { get; }

    private CondicionesPermanenciaPrograma(
        decimal promedioMinimo,
        bool exigeHorasServicio,
        int? horasServicio,
        IReadOnlyList<string> reportesExigidos)
    {
        PromedioMinimo = promedioMinimo;
        ExigeHorasServicio = exigeHorasServicio;
        HorasServicio = horasServicio;
        ReportesExigidos = reportesExigidos;
    }

    public static CondicionesPermanenciaPrograma Crear(
        decimal promedioMinimo,
        bool exigeHorasServicio,
        int? horasServicio,
        IEnumerable<string>? reportesExigidos)
    {
        if (promedioMinimo < 0m)
        {
            throw new ExcepcionDeDominio("El promedio mínimo no puede ser negativo.", "PROMEDIO_MINIMO_NEGATIVO");
        }

        if (exigeHorasServicio && (horasServicio is null || horasServicio.Value < 0))
        {
            throw new ExcepcionDeDominio("Las horas de servicio no pueden ser negativas.", "HORAS_SERVICIO_NEGATIVAS");
        }

        var reportes = (reportesExigidos ?? [])
            .Select(r => (r ?? string.Empty).Trim())
            .Where(r => r.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new CondicionesPermanenciaPrograma(
            decimal.Round(promedioMinimo, 2, MidpointRounding.AwayFromZero),
            exigeHorasServicio,
            exigeHorasServicio ? horasServicio : null,
            reportes);
    }

    /// <summary>
    /// Etiquetas ordenadas de las condiciones a marcar (design.md §2): promedio mínimo siempre, horas de servicio
    /// solo si se exigen y cada reporte exigido con el texto que escribió el coordinador en HU-11.2.
    /// </summary>
    public IReadOnlyList<string> Enumerar()
    {
        var condiciones = new List<string> { $"Promedio mínimo {FormatearNumero(PromedioMinimo)}" };

        if (ExigeHorasServicio && HorasServicio is { } horas)
        {
            condiciones.Add($"Horas de servicio {horas}");
        }

        condiciones.AddRange(ReportesExigidos);
        return condiciones;
    }

    /// <summary>Formato del ejemplo de la HU: coma decimal y sin ceros sobrantes (14 → "14", 14.5 → "14,5").</summary>
    public static string FormatearNumero(decimal valor) => valor.ToString("0.##", FormatoComaDecimal);
}
