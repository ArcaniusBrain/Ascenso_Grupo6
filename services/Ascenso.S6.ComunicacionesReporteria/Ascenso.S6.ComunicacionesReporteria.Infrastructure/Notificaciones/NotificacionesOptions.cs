namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Notificaciones;

/// <summary>
/// Opciones de configuración para el despacho de notificaciones y adaptadores de canal en S6.
/// </summary>
public sealed class NotificacionesOptions
{
    // Pendiente de decisión HU-31.1. Sin permiso explícito solo se recuerda trabajo pendiente.
    public bool RecordarEvaluacionCompleta { get; set; }

    // Validez técnica del intercambio asíncrono. No define cuándo enviar recordatorios.
    public TimeSpan VigenciaVerificacionComite { get; set; } = TimeSpan.FromMinutes(1);

    public const string Seccion = "Notificaciones";

    public SmtpOptions Smtp { get; set; } = new();
    public SmsOptions Sms { get; set; } = new();

    /// <summary>Máximo de envíos por segundo en el despachador en segundo plano (HU-29.2).</summary>
    public int MaxEnviosPorSegundo { get; set; } = 50;

    /// <summary>Cantidad de envíos pendientes recuperados por lote al iniciar o reanudar.</summary>
    public int TamanoLote { get; set; } = 100;

    /// <summary>Máximo de reintentos automáticos ante fallo transitorio de canal.</summary>
    public int MaxReintentos { get; set; } = 3;

    /// <summary>Base en segundos para el backoff exponencial de reintentos.</summary>
    public int BackoffBaseSegundos { get; set; } = 2;

    /// <summary>URL base opcional para construir enlaces absolutos de ofertas (/ofertas/{id}).</summary>
    public string? UrlBasePlataforma { get; set; }
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = "localhost";
    public int Puerto { get; set; } = 1025;
    public string Remitente { get; set; } = "notificaciones@ascenso.local";
    public string? Usuario { get; set; }
    public string? Contrasena { get; set; }
    public bool UsarSsl { get; set; } = false;
    public int TimeoutMs { get; set; } = 10000;
}

public sealed class SmsOptions
{
    public bool SimularFallo { get; set; } = false;
    public string? MensajeFalloSimulado { get; set; }
}
