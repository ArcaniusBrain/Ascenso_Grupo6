using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Calendario;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Api.Endpoints;

/// <summary>Endpoints del calendario académico (RF-38: HU-38.1 y HU-38.2).</summary>
internal static class CalendarioEndpoints
{
    public static IEndpointRouteBuilder MapCalendarioEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/v1/periodos");

        grupo.MapGet("", (HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ListarPeriodosQuery(actor), ct))));

        grupo.MapGet("/actual", (HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarPeriodoActualQuery(actor), ct))));

        grupo.MapPost("", (HttpContext http, AbrirPeriodoRequest body, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var creado = await mediator.Send(new AbrirPeriodoCommand(actor, body.CodigoPeriodo), ct);
                return Results.Created($"/api/v1/periodos/{Uri.EscapeDataString(creado.Codigo)}", creado);
            }));

        grupo.MapGet("/{codigoPeriodo}", (string codigoPeriodo, HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarPeriodoDetalleQuery(actor, codigoPeriodo), ct))));

        grupo.MapPost("/{codigoPeriodo}/cerrar", (string codigoPeriodo, HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new CerrarPeriodoCommand(actor, codigoPeriodo), ct))));

        grupo.MapPost("/{codigoPeriodo}/inicios-inscripciones", (
            string codigoPeriodo,
            HttpContext http,
            RegistrarInicioInscripcionesRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var creado = await mediator.Send(
                    new RegistrarInicioInscripcionesCommand(
                        actor,
                        codigoPeriodo,
                        body.UniversidadId,
                        body.NombreUniversidad,
                        body.FechaInicio),
                    ct);

                return Results.Created(
                    $"/api/v1/periodos/{Uri.EscapeDataString(creado.CodigoPeriodo)}/inicios-inscripciones/{creado.Id}",
                    creado);
            }));

        grupo.MapPost("/actual", (HttpContext http, MarcarPeriodoRequest body, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new MarcarPeriodoActualCommand(actor, body.CodigoPeriodo, body.OperationId),
                    ct))));

        return app;
    }
}
