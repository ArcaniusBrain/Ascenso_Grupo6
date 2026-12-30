using Ascenso.Seguridad;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Api.Endpoints;

internal static class EvaluacionesEndpoints
{
    public static void MapPuntuaciones(this WebApplication app, Func<HttpContext, Guid> correlacion)
    {
        app.MapGet("/api/v1/evaluaciones/periodos", (HttpContext h, IMediator bus, CancellationToken ct)
            => Periodo(h, bus, null, null, ct));
        app.MapPost("/api/v1/ciclos/{cicloId:guid}/abrir-evaluacion",
            (Guid cicloId, Apertura datos, HttpContext h, IMediator bus, CancellationToken ct)
                => Periodo(h, bus, cicloId, datos, ct));

        async Task<IResult> Periodo(HttpContext h, IMediator bus, Guid? id, Apertura? datos, CancellationToken ct)
        {
            h.Response.Headers.CacheControl = "no-store";
            var sesion = await SesionEvaluacion.ValidarAsync(h);
            if (sesion is null) return Results.Unauthorized();
            var periodos = await bus.Send(new Periodos(Guid.Parse(sesion.FindFirst("sub")!.Value),
                sesion.Puede("DIRECCION", "periodos.gestionar") || sesion.Puede("Dirección", "periodos.gestionar"),
                id, datos, correlacion(h)), ct);
            return datos is null ? Results.Ok(periodos) : Results.Ok(periodos.Single());
        }

        const string ruta = "/api/v1/postulaciones/{postulacionId:guid}/evaluaciones";
        app.MapGet(ruta, (Guid postulacionId, HttpContext h, IMediator bus, CancellationToken ct)
            => FichaAsync(postulacionId, null, h, bus, ct));
        app.MapPost(ruta, (Guid postulacionId, Edicion datos, HttpContext h, IMediator bus, CancellationToken ct)
            => FichaAsync(postulacionId, datos, h, bus, ct));

        static async Task<IResult> FichaAsync(Guid id, Edicion? datos, HttpContext h, IMediator bus, CancellationToken ct)
        {
            h.Response.Headers.CacheControl = "no-store";
            var sesion = await SesionEvaluacion.ValidarAsync(h);
            if (sesion is null) return Results.Unauthorized();
            if (!sesion.Puede("COMITE", "evaluaciones.puntuar") && !sesion.Puede("EVALUADOR", "evaluaciones.puntuar"))
                return Results.Problem(statusCode: 403, detail: "Se requiere permiso para puntuar.");
            if (datos is { Puntuaciones: null }) return Results.Problem(statusCode: 400, detail: "Faltan puntuaciones.");
            var actor = new ActorActual(Guid.Parse(sesion.FindFirst("sub")!.Value), "EVALUADOR");
            return Results.Ok(await bus.Send(new Puntuar(actor, id,
                sesion.HasClaim("permisos", "evaluaciones.ver_ajenas_post_cierre"), datos), ct));
        }
    }
}