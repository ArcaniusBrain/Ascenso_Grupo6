using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

/// <summary>Estado de una solicitud de exportación asíncrona del estado financiero (HU-23.1 Esc. 8 / FA-3).</summary>
public enum EstadoExportacionFinanciera
{
    PREPARANDO = 1,
    LISTO = 2,
    FALLIDO = 3
}

public static class MensajesEstadoFinanciero
{
    public const string ExportacionEnCurso = "La exportación del estado financiero está en curso.";
    public const string ExportacionLista = "La exportación del estado financiero está lista para descarga.";
    public const string ExportacionFallida = "No se pudo generar el archivo de exportación. Intenta nuevamente.";
    public const string AccesoDenegado = "Solo el personal financiero o de Dirección puede consultar o exportar el estado financiero.";
    public const string AccesoProgramaDenegado = "No tienes permiso para consultar el estado financiero de este programa.";
}

/// <summary>Instantánea inmutable guardada al consultar o solicitar una exportación (Anexo A, HU-23.1 Esc. 5).</summary>
public sealed record SnapshotEstadoFinanciero(
    Guid SnapshotId,
    Guid ProgramaId,
    ResultadoEstadoFinanciero Resultado,
    DateTimeOffset CalculadoEnUtc,
    Guid CreadoPorUsuarioId);

/// <summary>Metadatos de una solicitud de exportación del estado financiero.</summary>
public sealed record ExportacionEstadoFinanciero(
    Guid ExportacionId,
    Guid ProgramaId,
    Guid SnapshotId,
    FormatoExportacionFinanciera Formato,
    EstadoExportacionFinanciera Estado,
    string? MensajeEstado,
    string? NombreArchivo,
    string? ContentType,
    long? TamanoBytes,
    Guid SolicitadoPorUsuarioId,
    DateTimeOffset SolicitadoEnUtc,
    DateTimeOffset? CompletadoEnUtc);

/// <summary>Contenido binario de un archivo exportado listo para descarga.</summary>
public sealed record ArchivoExportacionFinanciera(
    Guid ExportacionId,
    string NombreArchivo,
    string ContentType,
    byte[] Contenido);

/// <summary>
/// Lectura de los hechos proyectados por S6 para el estado financiero de un programa.
/// Nunca consulta el schema de otro microservicio (ADR-05).
/// </summary>
public interface IProyeccionEstadoFinanciero
{
    Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default);
}

/// <summary>Interfaz de consulta del modelo de lectura <c>estado_financiero</c> (DDD_v3.3 §18.2).</summary>
public interface IConsultaEstadoFinanciero
{
    Task<SnapshotEstadoFinanciero?> ObtenerSnapshotAsync(Guid snapshotId, CancellationToken ct = default);

    Task<ExportacionEstadoFinanciero?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default);
}

/// <summary>Persistencia en el lado de lectura de instantáneas y solicitudes de exportación.</summary>
public interface IRepositorioExportacionesFinancieras : IConsultaEstadoFinanciero
{
    Task GuardarSnapshotAsync(SnapshotEstadoFinanciero snapshot, CancellationToken ct = default);

    Task GuardarExportacionAsync(ExportacionEstadoFinanciero exportacion, CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> ListarExportacionesPreparandoAsync(CancellationToken ct = default);
}

/// <summary>
/// Almacenamiento desacoplado de archivos exportados (temporal en MongoDB hasta cerrar Firebase Storage D3).
/// </summary>
public interface IAlmacenamientoExportacionFinanciera
{
    Task GuardarArchivoAsync(ArchivoExportacionFinanciera archivo, CancellationToken ct = default);

    Task<ArchivoExportacionFinanciera?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default);
}

/// <summary>Cola asíncrona en segundo plano para generar exportaciones sin bloquear la plataforma (HU-23.1 FA-3).</summary>
public interface IColaExportacionesFinancieras
{
    ValueTask EncolarAsync(Guid exportacionId, CancellationToken ct = default);
}

/// <summary>
/// Autorización para RF-23 (HU-23.1 FA-4, RF-37). Solo FINANZAS y DIRECCION; DIRECCION es global y
/// FINANZAS se restringe a <c>ProgramasAsignados</c> cuando viene informado (provisional, Anexo B #2).
/// </summary>
public static class PoliticaAutorizacionEstadoFinanciero
{
    public static void ExigirRolPermitido(ActorSolicitudComunicaciones actor)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        var rol = (actor.Rol ?? string.Empty).Trim();
        if (!string.Equals(rol, "FINANZAS", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(rol, "DIRECCION", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(MensajesEstadoFinanciero.AccesoDenegado, "ACCESO_DENEGADO_REPORTES");
        }
    }

    public static void ExigirAccesoPrograma(ActorSolicitudComunicaciones actor, Guid programaId)
    {
        ExigirRolPermitido(actor);

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica un programa válido.", "PROGRAMA_ID_INVALIDO");
        }

        var rol = (actor.Rol ?? string.Empty).Trim();
        if (string.Equals(rol, "FINANZAS", StringComparison.OrdinalIgnoreCase)
            && actor.ProgramasAsignados is { Count: > 0 } asignados
            && !asignados.Contains(programaId))
        {
            throw new ExcepcionDeDominio(MensajesEstadoFinanciero.AccesoProgramaDenegado, "ACCESO_DENEGADO_REPORTES");
        }
    }
}
