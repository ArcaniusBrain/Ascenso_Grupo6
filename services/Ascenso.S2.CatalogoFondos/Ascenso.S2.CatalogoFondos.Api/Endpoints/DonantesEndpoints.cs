using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Donantes;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Api.Endpoints;

/// <summary>Endpoints de donantes y registro de aportes (RF-13: HU-13.1 y HU-13.2).</summary>
internal static class DonantesEndpoints
{
    public static IEndpointRouteBuilder MapDonantesEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/v1/donantes");

        grupo.MapGet("", (HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ListarDonantesQuery(actor), ct))));

        grupo.MapPost("", (HttpContext http, RegistrarDonanteRequest body, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var creado = await mediator.Send(
                    new RegistrarDonanteCommand(actor, body.Nombre, body.Tipo, body.Contacto),
                    ct);

                return Results.Created($"/api/v1/donantes/{creado.Id}", creado);
            }));

        grupo.MapGet("/{donanteId:guid}", (Guid donanteId, HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarDonanteDetalleQuery(actor, donanteId), ct))));

        grupo.MapGet("/{donanteId:guid}/aportes", (
            Guid donanteId,
            string? codigoPeriodo,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new ConsultarHistorialAportesDonanteQuery(actor, donanteId, codigoPeriodo),
                    ct))));

        grupo.MapPost("/{donanteId:guid}/aportes", (
            Guid donanteId,
            HttpContext http,
            RegistrarAporteDesdeDonanteRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var resultado = await mediator.Send(
                    new RegistrarAporteCommand(
                        actor,
                        donanteId,
                        body.ProgramaId,
                        body.Cantidad,
                        body.Moneda,
                        body.CodigoPeriodo),
                    ct);

                return Results.Created($"/api/v1/donantes/{donanteId}/aportes/{resultado.Aporte.Id}", resultado.Aporte);
            }));

        app.MapPost("/api/v1/programas/{programaId:guid}/aportes", (
            Guid programaId,
            HttpContext http,
            RegistrarAporteProgramaRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var resultado = await mediator.Send(
                    new RegistrarAporteCommand(
                        actor,
                        body.DonanteId,
                        programaId,
                        body.Cantidad,
                        body.Moneda,
                        body.CodigoPeriodo),
                    ct);

                return Results.Ok(resultado.Confirmacion);
            }));

        return app;
    }
}
