using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

/// <summary>
/// Resultado estructurado de la verificación automática de elegibilidad sobre una postulación (HU-04.1, C5, R35).
/// </summary>
public sealed record ResultadoVerificacionElegibilidad
{
    public const string MensajePromedioPendientePorDefecto =
        "El promedio certificado aún no está disponible. La postulación permanece en verificación.";

    public bool EsElegible { get; }
    public bool PendientePromedio { get; }
    public MotivoNoElegibilidad? MotivoNoElegibilidad { get; }
    public ViaDatosAcademicos ViaEntradaPromedio { get; }
    public string? OrigenPromedio { get; }
    public Promedio? PromedioEvaluado { get; }
    public string? MensajeInformativo { get; }

    private ResultadoVerificacionElegibilidad(
        bool esElegible,
        bool pendientePromedio,
        MotivoNoElegibilidad? motivoNoElegibilidad,
        ViaDatosAcademicos viaEntradaPromedio,
        string? origenPromedio,
        Promedio? promedioEvaluado,
        string? mensajeInformativo)
    {
        EsElegible = esElegible;
        PendientePromedio = pendientePromedio;
        MotivoNoElegibilidad = motivoNoElegibilidad;
        ViaEntradaPromedio = viaEntradaPromedio;
        OrigenPromedio = origenPromedio;
        PromedioEvaluado = promedioEvaluado;
        MensajeInformativo = mensajeInformativo;
    }

    public static ResultadoVerificacionElegibilidad Elegible(
        ViaDatosAcademicos viaEntradaPromedio = ViaDatosAcademicos.NO_APLICA,
        string? origenPromedio = null,
        Promedio? promedioEvaluado = null)
        => new(
            esElegible: true,
            pendientePromedio: false,
            motivoNoElegibilidad: null,
            viaEntradaPromedio: viaEntradaPromedio,
            origenPromedio: string.IsNullOrWhiteSpace(origenPromedio) ? null : origenPromedio.Trim(),
            promedioEvaluado: promedioEvaluado,
            mensajeInformativo: null);

    public static ResultadoVerificacionElegibilidad NoElegible(
        MotivoNoElegibilidad motivo,
        ViaDatosAcademicos viaEntradaPromedio = ViaDatosAcademicos.NO_APLICA,
        string? origenPromedio = null,
        Promedio? promedioEvaluado = null)
    {
        if (motivo is null)
        {
            throw new ExcepcionDeDominio(
                "El motivo de no elegibilidad es obligatorio.",
                "MOTIVO_NO_ELEGIBILIDAD_OBLIGATORIO");
        }

        return new ResultadoVerificacionElegibilidad(
            esElegible: false,
            pendientePromedio: false,
            motivoNoElegibilidad: motivo,
            viaEntradaPromedio: viaEntradaPromedio,
            origenPromedio: string.IsNullOrWhiteSpace(origenPromedio) ? null : origenPromedio.Trim(),
            promedioEvaluado: promedioEvaluado,
            mensajeInformativo: null);
    }

    public static ResultadoVerificacionElegibilidad PendienteDePromedio(string? mensajeInformativo = null)
        => new(
            esElegible: false,
            pendientePromedio: true,
            motivoNoElegibilidad: null,
            viaEntradaPromedio: ViaDatosAcademicos.NO_APLICA,
            origenPromedio: null,
            promedioEvaluado: null,
            mensajeInformativo: string.IsNullOrWhiteSpace(mensajeInformativo)
                ? MensajePromedioPendientePorDefecto
                : mensajeInformativo.Trim());
}
