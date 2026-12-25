namespace Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;

/// <summary>
/// Canales de entrega soportados por el módulo de notificaciones de S6 (RF-29, ADR-20).
/// El canal <see cref="Correo"/> es siempre obligatorio e irremovible.
/// </summary>
public enum CanalNotificacionTipo
{
    Correo = 1,
    Sms = 2
}

/// <summary>
/// Estado de ciclo de vida de un registro de envío en S6 (HU-29.1, HU-29.2, DDD v3.3 §6.1).
/// </summary>
public enum EstadoEnvio
{
    PENDIENTE = 1,
    ENTREGADO = 2,
    FALLIDO = 3
}

/// <summary>
/// Tipos de plazo cubiertos por recordatorios proactivos diarios (RF-30 · HU-30.1).
/// </summary>
public enum TipoPlazoRecordatorio
{
    DOCUMENTO_RECHAZADO = 1,
    VENTANA_RENOVACION = 2,
    REPORTE_ACADEMICO = 3
}

/// <summary>
/// Clave de idempotencia única por envío de notificación o recordatorio
/// (HU-29.1 FA-6, HU-29.2 FA-3/FA-4, HU-30.1 FA-5).
/// </summary>
public sealed record ClaveIdempotenciaEnvio(
    Guid DestinatarioId,
    string Hito,
    int AnticipacionDias,
    Guid SujetoId,
    CanalNotificacionTipo Canal);

/// <summary>
/// Contenido renderizado de una notificación o recordatorio listo para despachar por un canal.
/// </summary>
public sealed record PlantillaNotificacion(
    string Asunto,
    string Cuerpo,
    string? EnlaceDirecto = null);
