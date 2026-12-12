using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

/// <summary>
/// Estado de un documento requerido dentro de una postulación (DDD v3.3 §9b, §17).
/// </summary>
public enum EstadoDocumentoCargado
{
    Faltante = 1,
    Cargado = 2,
    Validado = 3,
    Rechazado = 4
}

/// <summary>
/// Entidad interna de Postulacion que representa cada documento requerido del ciclo en estado inicial Faltante (HU-01.1, DDD §17).
/// </summary>
public sealed class DocumentoCargado : Entidad<Guid>
{
    public Guid PostulacionId { get; private set; }
    public string Nombre { get; private set; } = null!;
    public bool Obligatorio { get; private set; }
    public EstadoDocumentoCargado Estado { get; private set; }

    private DocumentoCargado()
    {
    }

    internal DocumentoCargado(
        Guid id,
        Guid postulacionId,
        string nombre,
        bool obligatorio)
        : base(id)
    {
        if (postulacionId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador de la postulación es obligatorio para el documento.",
                "DOCUMENTO_POSTULACION_INVALIDO");
        }

        var nombreLimpio = (nombre ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nombreLimpio))
        {
            throw new ExcepcionDeDominio(
                "El nombre del documento requerido es obligatorio.",
                "DOCUMENTO_NOMBRE_OBLIGATORIO");
        }

        PostulacionId = postulacionId;
        Nombre = nombreLimpio;
        Obligatorio = obligatorio;
        Estado = EstadoDocumentoCargado.Faltante;
    }
}
