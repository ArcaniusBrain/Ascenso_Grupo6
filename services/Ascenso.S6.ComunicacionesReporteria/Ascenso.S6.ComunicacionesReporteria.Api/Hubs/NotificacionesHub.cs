using Ascenso.S6.ComunicacionesReporteria.Api.Endpoints;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.AspNetCore.SignalR;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Hubs;

/// <summary>
/// Hub SignalR de avisos en tiempo real de S6 mapeado en <c>/hubs/comunicaciones</c> (ADR-15, ADR-28).
/// Solo transporta avisos ligeros de cambio; la persistencia autoritativa vive en PostgreSQL.
/// </summary>
public sealed class NotificacionesHub : Hub
{
    private readonly IRepositorioConsultas _repositorioConsultas;

    public NotificacionesHub(IRepositorioConsultas repositorioConsultas)
    {
        _repositorioConsultas = repositorioConsultas;
    }

    public static string GrupoConsulta(Guid consultaId) => $"consulta:{consultaId:N}";
    public static string GrupoUsuario(Guid usuarioId) => $"usuario:{usuarioId:N}";
    public static string GrupoPrograma(Guid programaId) => $"programa:{programaId:N}";

    public override async Task OnConnectedAsync()
    {
        var http = Context.GetHttpContext();
        var actor = http is null ? null : ComunicacionesHttpHelpers.ResolverActor(http);
        if (actor is null)
        {
            throw new HubException("Se requiere usuario autenticado.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GrupoUsuario(actor.UsuarioId));

        if (PoliticaAccesoConsultas.EsCoordinador(actor.Rol) && actor.ProgramasAsignados is not null)
        {
            foreach (var programaId in actor.ProgramasAsignados)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, GrupoPrograma(programaId));
            }
        }

        await base.OnConnectedAsync();
    }

    public async Task UnirseAConsulta(Guid consultaId)
    {
        var http = Context.GetHttpContext();
        var actor = http is null ? null : ComunicacionesHttpHelpers.ResolverActor(http);
        if (actor is null)
        {
            throw new HubException("Se requiere usuario autenticado.");
        }

        var consulta = await _repositorioConsultas.ObtenerPorIdAsync(consultaId, Context.ConnectionAborted);
        if (consulta is null)
        {
            throw new HubException("La consulta indicada no existe.");
        }

        try
        {
            PoliticaAccesoConsultas.ExigirTitularOCoordinadorDePrograma(
                actor.UsuarioId,
                actor.Rol,
                actor.ProgramasAsignados,
                consulta);
        }
        catch (ExcepcionDeDominio ex)
        {
            throw new HubException(ex.Message);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GrupoConsulta(consultaId));
    }

    public Task SalirDeConsulta(Guid consultaId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GrupoConsulta(consultaId));
}
