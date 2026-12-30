using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Api.Endpoints;

internal static class SeleccionEndpoints
{
    public static void MapSeleccion(this WebApplication app, Func<HttpContext, Guid> correlacion)
    {
        var grupo = app.MapGroup("/api/v1/ciclos/{cicloId:guid}");
        grupo.MapGet("/ranking", (Guid cicloId, HttpContext h, IMediator bus) =>
            Ejecutar(cicloId, h, bus, AccionSeleccion.Ranking));
        grupo.MapPost("/consolidar", (Guid cicloId, HttpContext h, IMediator bus) =>
            Ejecutar(cicloId, h, bus, AccionSeleccion.Consolidar));
        grupo.MapPost("/seleccion", (Guid cicloId, DecisionSeleccion datos, HttpContext h, IMediator bus) =>
            Ejecutar(cicloId, h, bus, AccionSeleccion.Confirmar, datos));
        grupo.MapGet("/lista-espera", (Guid cicloId, HttpContext h, IMediator bus) =>
            Ejecutar(cicloId, h, bus, AccionSeleccion.Espera));
        grupo.MapPost("/lista-espera", (Guid cicloId, ConfirmacionEspera lista, HttpContext h, IMediator bus) =>
            Ejecutar(cicloId, h, bus, AccionSeleccion.ConfirmarEspera, lista: lista));

        async Task<IResult> Ejecutar(Guid ciclo, HttpContext h, IMediator bus, AccionSeleccion accion,
            DecisionSeleccion? datos = null, ConfirmacionEspera? lista = null)
        {
            h.Response.Headers.CacheControl = "no-store";
            var actor = await ComitesEndpoints.ActorAsync(h);
            if (actor == null) return Results.Unauthorized();
            if (datos is { Seleccionados: null }) return Results.BadRequest();
            return Results.Ok(await bus.Send(new GestionSeleccion(actor, ciclo, accion, datos,
                correlacion(h), lista), h.RequestAborted));
        }
    }
}