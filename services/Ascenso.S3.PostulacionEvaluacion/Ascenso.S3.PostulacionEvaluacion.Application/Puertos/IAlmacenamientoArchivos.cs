using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Solicitud de guardado privado de un archivo de soporte de postulación (HU-03.1, ADR-06).
/// </summary>
public sealed record SolicitudGuardadoArchivo(
    Guid PostulacionId,
    Guid DocumentoId,
    string NombreArchivoOriginal,
    string? TipoMime,
    byte[] Contenido);

/// <summary>
/// Enlace temporal firmado de corta vigencia para descarga autorizada (HU-03.1, ADR-06).
/// Nunca se persiste ni se expone como ruta pública permanente.
/// </summary>
public sealed record EnlaceDescargaTemporal(
    string UrlTemporal,
    DateTimeOffset ExpiraEnUtc);

/// <summary>
/// Puerto desacoplado de almacenamiento privado de archivos en S3 (ADR-06, compatible con D3).
/// </summary>
public interface IAlmacenamientoArchivos
{
    Task<ReferenciaArchivo> GuardarAsync(
        SolicitudGuardadoArchivo solicitud,
        CancellationToken ct = default);

    Task<EnlaceDescargaTemporal> GenerarEnlaceTemporalAsync(
        ReferenciaArchivo referencia,
        TimeSpan vigencia,
        CancellationToken ct = default);
}
