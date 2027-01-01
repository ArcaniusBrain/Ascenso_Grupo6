using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Api.Endpoints;

internal sealed record ConfigurarAsignacion(Guid[]? Evaluadores, bool AutorizarExcepcion, int? Version);

internal static class AsignacionesEndpoints
{
    public static void MapAsignaciones(this WebApplication app, Func<HttpContext, Guid> correlacion)
    {
        var grupo = app.MapGroup("/api/v1/evaluaciones");
        grupo.MapGet("/casos", async Task<IResult> (HttpContext http, Guid? cicloId, IMediator bus, CancellationToken ct) =>
        {
            var actor = await ComitesEndpoints.ActorAsync(http);
            if (actor is null) return Results.Unauthorized();
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(await bus.Send(new BandejaEvaluacionQuery(actor, cicloId), ct));
        });

        grupo.MapPost("/postulaciones/{id:guid}/conflicto", async Task<IResult> (Guid id, HttpContext http,
            IMediator bus, CancellationToken ct) =>
        {
            var actor = await ComitesEndpoints.ActorAsync(http);
            if (actor is null) return Results.Unauthorized();
            return Results.Ok(await bus.Send(new DeclararConflictoCommand(actor, id, correlacion(http)), ct));
        });

        grupo.MapPut("/programas/{programaId:guid}/asignaciones/{id:guid}", async Task<IResult> (
            Guid programaId, Guid id, HttpContext http, IMediator bus, IDirectorioComite directorio, CancellationToken ct) =>
        {
            var actor = await ComitesEndpoints.ActorAsync(http);
            if (actor is null) return Results.Unauthorized();
            if (!PoliticaAutorizacionCiclos.EsCoordinadorDePrograma(actor, programaId))
                return Results.Problem(statusCode: 403, detail: "Solo el coordinador del programa puede autorizar esta excepción.");
            if (directorio is not DirectorioComite evidencia ||
                !await evidencia.VerificarAsync(http, actor, programaId, app.Configuration["SesionToken:SigningKey"]!))
                return Results.Unauthorized();
            if (!http.Request.HasJsonContentType()) return Results.StatusCode(415);
            ConfigurarAsignacion? solicitud;
            try { solicitud = await http.Request.ReadFromJsonAsync<ConfigurarAsignacion>(ct); }
            catch (System.Text.Json.JsonException) { return Results.Problem(statusCode: 400, detail: "Solicitud inválida."); }
            if (solicitud?.Version is not int version || solicitud.Evaluadores is null)
                return Results.Problem(statusCode: 400, detail: "Indica la versión y los evaluadores.");
            var nueva = await bus.Send(new AsignarEvaluadoresCommand(actor, programaId, id, solicitud.Evaluadores,
                solicitud.AutorizarExcepcion, version, correlacion(http)), ct);
            return Results.Ok(new { version = nueva });
        });
    }
}
