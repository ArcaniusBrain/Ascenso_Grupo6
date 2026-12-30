using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Consultas;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Endpoints;

/// <summary>
/// Endpoints HTTP del módulo de consultas y mensajería (RF-32 · HU-32.1, HU-32.2).
/// </summary>
internal static class ConsultasEndpoints
{
    public static IEndpointRouteBuilder MapConsultasEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/v1/consultas");

        grupo.MapGet(string.Empty, async (
            [FromQuery] EstadoConsulta? estado,
            [FromQuery] Guid? programaId,
            [FromQuery] int? pagina,
            [FromQuery] int? tamanoPagina,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new ListarConsultasQuery(
                        actor,
                        estado,
                        programaId,
                        pagina ?? 1,
                        tamanoPagina ?? 20),
                    ct);
                return Results.Ok(res);
            }));

        grupo.MapPost(string.Empty, async (
            [FromBody] RegistrarConsultaRequest body,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new CrearConsultaCommand(
                        actor,
                        body.Asunto,
                        body.Mensaje,
                        body.Sujeto,
                        body.ProgramaId),
                    ct);
                return Results.Created($"/api/v1/consultas/{res.ConsultaId}", res);
            }));

        grupo.MapGet("/{consultaId:guid}", async (
            Guid consultaId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new ObtenerConsultaQuery(actor, consultaId),
                    ct);
                return Results.Ok(res);
            }));

        grupo.MapPost("/{consultaId:guid}/responder", async (
            Guid consultaId,
            [FromBody] ResponderConsultaRequest body,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var res = await mediator.Send(
                    new ResponderConsultaCommand(
                        actor,
                        consultaId,
                        body.Texto,
                        body.VersionEsperada),
                    ct);
                return Results.Ok(res);
            }));

        grupo.MapPost("/{consultaId:guid}/cerrar", async (
            Guid consultaId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            await ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                CerrarConsultaRequest? body = null;
                if (http.Request.HasJsonContentType())
                {
                    body = await http.Request.ReadFromJsonAsync<CerrarConsultaRequest>(ct);
                }

                var res = await mediator.Send(
                    new CerrarConsultaCommand(
                        actor,
                        consultaId,
                        body?.VersionEsperada),
                    ct);
                return Results.Ok(res);
            }));

        return app;
    }
}
