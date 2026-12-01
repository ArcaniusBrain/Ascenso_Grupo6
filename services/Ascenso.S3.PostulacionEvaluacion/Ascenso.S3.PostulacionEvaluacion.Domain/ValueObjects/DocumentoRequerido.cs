using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

/// <summary>
/// Documento requerido para un ciclo de postulación con su marca de obligatoriedad (HU-02.1).
/// </summary>
public sealed record DocumentoRequerido
{
    public string Nombre { get; }
    public bool Obligatorio { get; }

    public DocumentoRequerido(string? nombre, bool obligatorio)
    {
        var nombreLimpio = (nombre ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nombreLimpio))
        {
            throw new ExcepcionDeDominio(
                "Indica el nombre del documento.",
                "CICLO_DOCUMENTO_SIN_NOMBRE");
        }

        Nombre = nombreLimpio;
        Obligatorio = obligatorio;
    }
}
