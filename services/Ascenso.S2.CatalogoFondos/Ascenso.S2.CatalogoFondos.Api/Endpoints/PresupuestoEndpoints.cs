using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Presupuesto;
using Ascenso.S2.CatalogoFondos.Infrastructure.Seguridad;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Api.Endpoints;

/// <summary>
/// Endpoints públicos de presupuesto/cupos (RF-12) y frontera privada interservicios
/// S4 → S2 y S3 → S2 (<c>contracts/openapi-interno.yaml</c>; NO exponer por YARP).
/// </summary>
internal static class PresupuestoEndpoints
{
    public static IEndpointRouteBuilder MapPresupuestoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/programas/{programaId:guid}/presupuesto", (
            Guid programaId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarPresupuestoProgramaQuery(actor, programaId), ct))));

        var interno = app.MapGroup("/internal/v1/fondos");

        interno.MapPost("/reservas", async (
            HttpContext http,
            ReservaInternaCommandRequest body,
            ValidadorScopeInternoFondos validador,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var authError = CatalogoHttpHelpers.VerificarFronteraPrivada(http, validador, ValidadorScopeInternoFondos.ScopeReservar);
            if (authError is not null)
            {
                return authError;
            }

            var respuesta = await mediator.Send(
                new ReservarOfertaInternaCommand(
                    body.ProgramaId,
                    body.PostulacionId,
                    body.CicloId,
                    body.OperationId,
                    body.CodigoPeriodo),
                ct);

            return Results.Ok(respuesta);
        });

        interno.MapPost("/reservas/renovaciones", async (
            HttpContext http,
            ReservaRenovacionInternaCommandRequest body,
            ValidadorScopeInternoFondos validador,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var authError = CatalogoHttpHelpers.VerificarFronteraPrivada(http, validador, ValidadorScopeInternoFondos.ScopeReservar);
            if (authError is not null)
            {
                return authError;
            }

            var respuesta = await mediator.Send(
                new ReservarRenovacionInternaCommand(
                    body.ProgramaId,
                    body.BecaId,
                    body.CodigoPeriodo,
                    body.MontoSolicitado,
                    body.Moneda,
                    body.OperationId),
                ct);

            return Results.Ok(respuesta);
        });

        interno.MapPost("/reservas/{reservaId:guid}/liberar", async (
            Guid reservaId,
            HttpContext http,
            LiberacionInternaCommandRequest body,
            ValidadorScopeInternoFondos validador,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var authError = CatalogoHttpHelpers.VerificarFronteraPrivada(http, validador, ValidadorScopeInternoFondos.ScopeLiberar);
            if (authError is not null)
            {
                return authError;
            }

            var respuesta = await mediator.Send(
                new LiberarReservaInternaCommand(reservaId, body.OperationId, body.Motivo),
                ct);

            return Results.Ok(respuesta);
        });

        interno.MapGet("/{programaId:guid}/disponibilidad", async (
            Guid programaId,
            HttpContext http,
            ValidadorScopeInternoFondos validador,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var authError = CatalogoHttpHelpers.VerificarFronteraPrivada(http, validador, ValidadorScopeInternoFondos.ScopeConsultar);
            if (authError is not null)
            {
                return authError;
            }

            var disponibilidad = await mediator.Send(new ConsultarDisponibilidadInternaQuery(programaId), ct);
            return Results.Ok(disponibilidad);
        });

        return app;
    }
}
