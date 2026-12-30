using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Hubs;

/// <summary>
/// Adaptador SignalR para emitir avisos ligeros de cambio de consultas a los clientes conectados (ADR-15, ADR-28).
/// </summary>
public sealed class NotificadorTiempoRealSignalR : INotificadorTiempoRealConsultas
{
    public const string EventoConsultaCreada = "ConsultaCreada";
    public const string EventoRespuestaRegistrada = "RespuestaRegistrada";
    public const string EventoConsultaCerrada = "ConsultaCerrada";

    private readonly IHubContext<NotificacionesHub> _hubContext;

    public NotificadorTiempoRealSignalR(IHubContext<NotificacionesHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task NotificarConsultaCreadaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default) =>
        EnviarAsync(EventoConsultaCreada, aviso, ct);

    public Task NotificarRespuestaRegistradaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default) =>
        EnviarAsync(EventoRespuestaRegistrada, aviso, ct);

    public Task NotificarConsultaCerradaAsync(AvisoConsultaTiempoRealDto aviso, CancellationToken ct = default) =>
        EnviarAsync(EventoConsultaCerrada, aviso, ct);

    private Task EnviarAsync(string nombreEvento, AvisoConsultaTiempoRealDto aviso, CancellationToken ct)
    {
        // Los grupos por usuario titular y por programa del coordinador son disjuntos,
        // evitando entregas duplicadas a la misma conexión SignalR.
        var grupos = new[]
        {
            NotificacionesHub.GrupoUsuario(aviso.AutorUsuarioId),
            NotificacionesHub.GrupoPrograma(aviso.ProgramaId)
        };

        return _hubContext.Clients.Groups(grupos).SendAsync(nombreEvento, aviso, ct);
    }
}
