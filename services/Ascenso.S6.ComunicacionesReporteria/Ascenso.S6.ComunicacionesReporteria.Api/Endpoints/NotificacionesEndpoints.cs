using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Endpoints;

/// <summary>
/// Endpoints HTTP del módulo de notificaciones automáticas, envíos masivos y recordatorios
/// (RF-29 · HU-29.1, HU-29.2; RF-30 · HU-30.1).
/// </summary>
internal static class NotificacionesEndpoints
{
    public static IEndpointRouteBuilder MapNotificacionesEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/v1/notificaciones");

        grupo.MapGet("/programas/{programaId:guid}/configuracion", async (
            Guid programaId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new ObtenerConfiguracionNotificacionesQuery(actor, programaId),
                    ct);
                return Results.Ok(res);
            }));

        grupo.MapPut("/programas/{programaId:guid}/configuracion/canales", async (
            Guid programaId,
            [FromBody] ActualizarCanalesNotificacionRequest body,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new ActualizarCanalesNotificacionCommand(
                        actor,
                        programaId,
                        body.IncluirCorreo,
                        body.CanalesAdicionales),
                    ct);
                return Results.Ok(res);
            }));

        grupo.MapPut("/programas/{programaId:guid}/configuracion/recordatorios", async (
            Guid programaId,
            [FromBody] ActualizarRecordatoriosProgramaRequest body,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new ActualizarRecordatoriosProgramaCommand(
                        actor,
                        programaId,
                        body.DiasAnticipacion),
                    ct);
                return Results.Ok(res);
            }));

        grupo.MapPost("/envios-masivos", async (
            [FromBody] IniciarEnvioMasivoCicloRequest body,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new IniciarEnvioMasivoCicloCommand(
                        actor,
                        body.ProgramaId,
                        body.CicloId,
                        body.NombreCiclo,
                        body.Hito,
                        body.Destinatarios,
                        body.LoteId),
                    ct);
                return Results.Accepted(value: res);
            }));

        grupo.MapPost("/envios-masivos/{loteId:guid}/reintentar-fallidos", async (
            Guid loteId,
            [FromBody] ReintentarEnviosFallidosRequest body,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new ReintentarEnviosFallidosLoteCommand(actor, body.ProgramaId, loteId),
                    ct);
                return Results.Accepted(value: res);
            }));

        grupo.MapGet("/registros", async (
            [FromQuery] Guid programaId,
            [FromQuery] Guid? loteId,
            [FromQuery] EstadoEnvio? estado,
            [FromQuery] string? hito,
            [FromQuery] int? pagina,
            [FromQuery] int? tamanoPagina,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new ConsultarRegistrosEnvioQuery(
                        actor,
                        programaId,
                        loteId,
                        estado,
                        hito,
                        pagina ?? 1,
                        tamanoPagina ?? 50),
                    ct);
                return Results.Ok(res);
            }));

        return app;
    }
}
