using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

/// <summary>
/// Detalle individual de una regla o criterio de elegibilidad incumplido (HU-04.1).
/// </summary>
public sealed record DetalleIncumplimientoElegibilidad
{
    public string CodigoRegla { get; }
    public string Mensaje { get; }

    public DetalleIncumplimientoElegibilidad(string codigoRegla, string mensaje)
    {
        var codigoLimpio = (codigoRegla ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(codigoLimpio))
        {
            throw new ExcepcionDeDominio(
                "El código de regla del incumplimiento es obligatorio.",
                "INCUMPLIMIENTO_CODIGO_OBLIGATORIO");
        }

        var mensajeLimpio = (mensaje ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(mensajeLimpio))
        {
            throw new ExcepcionDeDominio(
                "El mensaje del incumplimiento es obligatorio.",
                "INCUMPLIMIENTO_MENSAJE_OBLIGATORIO");
        }

        CodigoRegla = codigoLimpio;
        Mensaje = mensajeLimpio;
    }
}

/// <summary>
/// Objeto de valor inmutable que agrupa todos los criterios incumplidos al declarar una postulación NoElegible (HU-04.1, DDD §9b).
/// </summary>
public sealed record MotivoNoElegibilidad
{
    public IReadOnlyList<DetalleIncumplimientoElegibilidad> Detalles { get; }
    public IReadOnlyList<string> CriteriosIncumplidos { get; }
    public string Resumen { get; }

    public MotivoNoElegibilidad(IEnumerable<DetalleIncumplimientoElegibilidad> detalles)
    {
        ArgumentNullException.ThrowIfNull(detalles);

        var lista = detalles.ToList();
        if (lista.Count == 0)
        {
            throw new ExcepcionDeDominio(
                "Debe registrarse al menos un criterio incumplido para el motivo de no elegibilidad.",
                "MOTIVO_NO_ELEGIBILIDAD_VACIO");
        }

        Detalles = lista.AsReadOnly();
        CriteriosIncumplidos = lista.Select(d => d.Mensaje).ToList().AsReadOnly();
        Resumen = string.Join(" ", CriteriosIncumplidos);
    }

    public static MotivoNoElegibilidad DesdeMensajes(IEnumerable<string> mensajes)
    {
        ArgumentNullException.ThrowIfNull(mensajes);

        var detalles = mensajes
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => new DetalleIncumplimientoElegibilidad("REGLA_ELEGIBILIDAD", m.Trim()))
            .ToList();

        return new MotivoNoElegibilidad(detalles);
    }
}
