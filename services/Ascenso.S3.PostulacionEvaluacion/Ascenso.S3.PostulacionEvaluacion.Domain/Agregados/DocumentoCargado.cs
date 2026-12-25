using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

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
/// Entidad interna de Postulacion que representa cada documento requerido del ciclo en estado inicial Faltante (HU-01.1, HU-03.1, HU-03.2, DDD §17).
/// Toda mutación ocurre únicamente a través de la raíz Postulacion para garantizar el incremento de Version (ADR-25).
/// </summary>
public sealed class DocumentoCargado : Entidad<Guid>
{
    public Guid PostulacionId { get; private set; }
    public string Nombre { get; private set; } = null!;
    public bool Obligatorio { get; private set; }
    public EstadoDocumentoCargado Estado { get; private set; }

    public ReferenciaArchivo? Referencia { get; private set; }
    public string? NombreArchivoOriginal { get; private set; }
    public string? TipoMime { get; private set; }
    public long? TamanoBytes { get; private set; }
    public DateTimeOffset? CargadoEnUtc { get; private set; }

    public Justificacion? MotivoRechazo { get; private set; }
    public FechaLimite? FechaLimiteResubida { get; private set; }
    public DateTimeOffset? RechazadoEnUtc { get; private set; }
    public Guid? RechazadoPorUsuarioId { get; private set; }

    public bool EstaCargadoOValidado =>
        Estado is EstadoDocumentoCargado.Cargado or EstadoDocumentoCargado.Validado;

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

    internal bool RegistrarCarga(
        ReferenciaArchivo referencia,
        string nombreArchivoOriginal,
        string? tipoMime,
        long tamanoBytes,
        DateOnly hoyNegocioUtc4,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(referencia);

        var nombreOriginalLimpio = (nombreArchivoOriginal ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nombreOriginalLimpio))
        {
            throw new ExcepcionDeDominio(
                "El nombre del archivo original es obligatorio.",
                "DOCUMENTO_NOMBRE_ARCHIVO_OBLIGATORIO");
        }

        if (nombreOriginalLimpio.Length > 255)
        {
            throw new ExcepcionDeDominio(
                "El nombre del archivo original no puede superar los 255 caracteres.",
                "DOCUMENTO_NOMBRE_ARCHIVO_INVALIDO");
        }

        if (tamanoBytes <= 0)
        {
            throw new ExcepcionDeDominio(
                "El archivo del documento no puede estar vacío.",
                "DOCUMENTO_ARCHIVO_VACIO");
        }

        // Tolerancia a reintento de confirmación tras interrupción de conexión (HU-03.1 E7).
        if (Estado == EstadoDocumentoCargado.Cargado && Referencia == referencia)
        {
            return false;
        }

        if (Estado is not (EstadoDocumentoCargado.Faltante or EstadoDocumentoCargado.Rechazado))
        {
            throw new ExcepcionDeDominio(
                $"El documento '{Nombre}' ya fue cargado y no admite una nueva carga en estado {Estado}.",
                "DOCUMENTO_YA_CARGADO");
        }

        if (Estado == EstadoDocumentoCargado.Rechazado && FechaLimiteResubida is not null)
        {
            if (hoyNegocioUtc4 > FechaLimiteResubida.Fecha || FechaLimiteResubida.Vencida(ahoraUtc))
            {
                throw new ExcepcionDeDominio(
                    $"La fecha límite para volver a subir este documento venció el {PoliticaVentanaPostulacion.FormatearFechaEspanol(FechaLimiteResubida.Fecha)}.",
                    "RESUBIDA_DOCUMENTO_VENCIDA");
            }
        }

        Referencia = referencia;
        NombreArchivoOriginal = nombreOriginalLimpio;
        TipoMime = string.IsNullOrWhiteSpace(tipoMime) ? null : tipoMime.Trim();
        TamanoBytes = tamanoBytes;
        CargadoEnUtc = ahoraUtc;
        Estado = EstadoDocumentoCargado.Cargado;

        // El historial inmutable de rechazos previos permanece en RegistroDecision (ADR-12).
        MotivoRechazo = null;
        FechaLimiteResubida = null;
        RechazadoEnUtc = null;
        RechazadoPorUsuarioId = null;

        return true;
    }

    internal void RegistrarRechazo(
        Justificacion motivo,
        FechaLimite fechaLimiteResubida,
        Guid coordinadorId,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(motivo);
        ArgumentNullException.ThrowIfNull(fechaLimiteResubida);

        if (coordinadorId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador del coordinador es obligatorio para rechazar el documento.",
                "COORDINADOR_INVALIDO");
        }

        if (Estado != EstadoDocumentoCargado.Cargado)
        {
            throw new ExcepcionDeDominio(
                $"Solo se puede rechazar un documento que esté en estado Cargado (estado actual: {Estado}).",
                "DOCUMENTO_NO_RECHAZABLE");
        }

        Estado = EstadoDocumentoCargado.Rechazado;
        MotivoRechazo = motivo;
        FechaLimiteResubida = fechaLimiteResubida;
        RechazadoEnUtc = ahoraUtc;
        RechazadoPorUsuarioId = coordinadorId;
    }
}
