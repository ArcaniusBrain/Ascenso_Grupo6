using Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

/// <summary>Estado de una solicitud de exportación asíncrona de auditoría (HU-36.1 Esc. 3 y 9 / FA-5 y FA-6).</summary>
public enum EstadoExportacionAuditoria
{
    PREPARANDO = 1,
    LISTO = 2,
    FALLIDO = 3
}

public static class MensajesAuditoria
{
    public const string ProgramaNoExiste = "El programa indicado no existe.";
    public const string SinDecisiones = "No hay decisiones registradas para exportar.";
    public const string ExportacionEnCurso = "La exportación se está generando.";
    public const string ExportacionLista = "La exportación de auditoría está lista para descarga.";
    public const string ExportacionFallida = "No se pudo generar la exportación. Intenta de nuevo.";
    public const string AccesoDenegado = "Solo Dirección puede exportar información de auditoría.";
}

/// <summary>Metadatos de una solicitud de exportación de auditoría.</summary>
public sealed record ExportacionAuditoria(
    Guid ExportacionId,
    TipoExportacionAuditoria Tipo,
    Guid? ProgramaId,
    FormatoExportacionAuditoria Formato,
    EstadoExportacionAuditoria Estado,
    string MensajeEstado,
    string? NombreArchivo,
    string? ContentType,
    long? TamanoBytes,
    Guid SolicitadoPorUsuarioId,
    DateTimeOffset SolicitadoEnUtc,
    DateTimeOffset? CompletadoEnUtc);

/// <summary>Contenido binario de un archivo exportado de auditoría listo para descarga.</summary>
public sealed record ArchivoExportacionAuditoria(
    Guid ExportacionId,
    string NombreArchivo,
    string ContentType,
    byte[] Contenido);

/// <summary>
/// Puerto de solo lectura sobre el registro de decisiones proyectado para auditoría (RF-36, HU-36.1, ADR-12).
/// Por diseño no expone ninguna operación de creación, actualización, edición ni eliminación.
/// </summary>
public interface IConsultaAuditoriaDecisiones
{
    Task<IReadOnlyList<DecisionAuditoriaEntrada>> ConsultarDecisionesAsync(
        Guid? programaId,
        CancellationToken ct = default);

    Task<bool> ExistenDecisionesAsync(Guid? programaId, CancellationToken ct = default);

    Task<IReadOnlyDictionary<Guid, string>> ObtenerMetodosPorPagoAsync(
        IReadOnlyCollection<Guid> pagoIds,
        CancellationToken ct = default);
}

/// <summary>
/// Lectura de programas conocidos y hechos financieros proyectados para <c>USO_FONDOS</c> (reutiliza RF-23).
/// </summary>
public interface IProyeccionAuditoriaFondos
{
    Task<bool> ExisteProgramaAsync(Guid programaId, CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> ListarProgramasConocidosAsync(CancellationToken ct = default);

    Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default);
}

/// <summary>Persistencia en el lado de lectura de las solicitudes de exportación de auditoría.</summary>
public interface IRepositorioExportacionesAuditoria
{
    Task GuardarExportacionAsync(ExportacionAuditoria exportacion, CancellationToken ct = default);

    Task<ExportacionAuditoria?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> ListarExportacionesPreparandoAsync(CancellationToken ct = default);
}

/// <summary>
/// Almacenamiento desacoplado de archivos de auditoría (temporal en MongoDB hasta cerrar Firebase Storage D3).
/// </summary>
public interface IAlmacenamientoExportacionAuditoria
{
    Task GuardarArchivoAsync(ArchivoExportacionAuditoria archivo, CancellationToken ct = default);

    Task<ArchivoExportacionAuditoria?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default);
}

/// <summary>Cola asíncrona en segundo plano para generar exportaciones de auditoría sin bloquear la plataforma.</summary>
public interface IColaExportacionesAuditoria
{
    ValueTask EncolarAsync(Guid exportacionId, CancellationToken ct = default);
}

/// <summary>
/// Autorización exclusiva para Dirección en RF-36 (HU-36.1 FA-1, RF-37; provisional Anexo B #2).
/// </summary>
public static class PoliticaAutorizacionAuditoria
{
    public static void ExigirDireccion(ActorSolicitudComunicaciones actor)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        var rol = (actor.Rol ?? string.Empty).Trim();
        if (!string.Equals(rol, "DIRECCION", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(MensajesAuditoria.AccesoDenegado, "ACCESO_DENEGADO_AUDITORIA");
        }
    }
}
