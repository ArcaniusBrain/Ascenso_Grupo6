using System.Net;
using System.Net.Mail;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Notificaciones;

/// <summary>
/// Adaptador de correo electrónico sobre <see cref="SmtpClient"/> compatible de fábrica con Mailpit
/// (<c>localhost:1025</c>, <c>UsarSsl = false</c>) sin agregar dependencias externas (ADR-20).
/// </summary>
public sealed class CorreoSmtpAdapter : ICanalNotificacion
{
    private readonly IOptions<NotificacionesOptions> _options;
    private readonly ILogger<CorreoSmtpAdapter> _logger;

    public CorreoSmtpAdapter(
        IOptions<NotificacionesOptions> options,
        ILogger<CorreoSmtpAdapter> logger)
    {
        _options = options;
        _logger = logger;
    }

    public CanalNotificacionTipo Canal => CanalNotificacionTipo.Correo;

    public async Task<ResultadoEnvioCanal> EnviarAsync(
        MensajeNotificacion mensaje,
        CancellationToken ct = default)
    {
        var smtp = _options.Value.Smtp;
        if (string.IsNullOrWhiteSpace(smtp.Host))
        {
            return new ResultadoEnvioCanal(false, "El servidor SMTP no está configurado.");
        }

        if (string.IsNullOrWhiteSpace(mensaje.DestinatarioDireccion))
        {
            return new ResultadoEnvioCanal(false, "El destinatario no tiene dirección de correo configurada.");
        }

        try
        {
            using var mail = new MailMessage
            {
                From = new MailAddress(smtp.Remitente, "Fundación Ascenso"),
                Subject = mensaje.Asunto,
                Body = mensaje.Cuerpo,
                IsBodyHtml = false
            };
            mail.To.Add(mensaje.DestinatarioDireccion);

            using var client = new SmtpClient(smtp.Host, smtp.Puerto)
            {
                EnableSsl = smtp.UsarSsl,
                Timeout = smtp.TimeoutMs
            };

            if (!string.IsNullOrWhiteSpace(smtp.Usuario))
            {
                client.Credentials = new NetworkCredential(smtp.Usuario, smtp.Contrasena ?? string.Empty);
            }

            await client.SendMailAsync(mail, ct);
            return new ResultadoEnvioCanal(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "Fallo al enviar correo {RegistroEnvioId} a {Destinatario} vía {Host}:{Puerto}.",
                mensaje.RegistroEnvioId,
                mensaje.DestinatarioDireccion,
                smtp.Host,
                smtp.Puerto);
            return new ResultadoEnvioCanal(false, ex.Message);
        }
    }
}

/// <summary>
/// Adaptador stub para canal adicional SMS detrás de <see cref="ICanalNotificacion"/> (ADR-20, Anexo B HU-29.1 #1).
/// </summary>
public sealed class SmsAdapter : ICanalNotificacion
{
    private readonly IOptions<NotificacionesOptions> _options;
    private readonly ILogger<SmsAdapter> _logger;

    public SmsAdapter(
        IOptions<NotificacionesOptions> options,
        ILogger<SmsAdapter> logger)
    {
        _options = options;
        _logger = logger;
    }

    public CanalNotificacionTipo Canal => CanalNotificacionTipo.Sms;

    public Task<ResultadoEnvioCanal> EnviarAsync(
        MensajeNotificacion mensaje,
        CancellationToken ct = default)
    {
        var sms = _options.Value.Sms;
        if (sms.SimularFallo)
        {
            return Task.FromResult(new ResultadoEnvioCanal(
                false,
                string.IsNullOrWhiteSpace(sms.MensajeFalloSimulado)
                    ? "Fallo simulado del proveedor SMS."
                    : sms.MensajeFalloSimulado));
        }

        if (string.IsNullOrWhiteSpace(mensaje.DestinatarioDireccion))
        {
            return Task.FromResult(new ResultadoEnvioCanal(
                false,
                "El destinatario no tiene teléfono registrado para envío SMS."));
        }

        _logger.LogInformation(
            "[SMS-STUB] Envío {RegistroEnvioId} a {Telefono}: {Asunto}",
            mensaje.RegistroEnvioId,
            mensaje.DestinatarioDireccion,
            mensaje.Asunto);

        return Task.FromResult(new ResultadoEnvioCanal(true));
    }
}
