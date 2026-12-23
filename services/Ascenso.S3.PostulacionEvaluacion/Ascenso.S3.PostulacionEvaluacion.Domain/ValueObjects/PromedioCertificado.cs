using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

/// <summary>
/// Promedio académico certificado obtenido por API universitaria o registro manual para verificación de elegibilidad (C5, R35).
/// </summary>
public sealed record PromedioCertificado
{
    public Promedio Valor { get; }
    public ViaDatosAcademicos ViaEntrada { get; }
    public string Origen { get; }
    public DateTimeOffset FechaRegistroUtc { get; }

    public PromedioCertificado(
        Promedio valor,
        ViaDatosAcademicos viaEntrada,
        string origen,
        DateTimeOffset fechaRegistroUtc)
    {
        ArgumentNullException.ThrowIfNull(valor);

        if (viaEntrada is not (ViaDatosAcademicos.API_UNIVERSIDAD or ViaDatosAcademicos.REGISTRO_MANUAL))
        {
            throw new ExcepcionDeDominio(
                "La vía de entrada del promedio certificado debe ser API_UNIVERSIDAD o REGISTRO_MANUAL.",
                "VIA_PROMEDIO_INVALIDA");
        }

        var origenLimpio = (origen ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(origenLimpio))
        {
            throw new ExcepcionDeDominio(
                "El origen del promedio certificado es obligatorio.",
                "ORIGEN_PROMEDIO_OBLIGATORIO");
        }

        Valor = valor;
        ViaEntrada = viaEntrada;
        Origen = origenLimpio;
        FechaRegistroUtc = fechaRegistroUtc;
    }
}
