using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Universidades;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Api.Endpoints;

/// <summary>Endpoints de universidades aliadas, convenios, costos e inscripciones (RF-14: HU-14.1, HU-14.2, HU-14.3).</summary>
internal static class UniversidadesEndpoints
{
    public static IEndpointRouteBuilder MapUniversidadesEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/v1/universidades");

        grupo.MapGet("", (HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ListarUniversidadesQuery(actor), ct))));

        grupo.MapPost("", (HttpContext http, RegistrarUniversidadRequest body, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var creada = await mediator.Send(
                    new RegistrarUniversidadAliadaCommand(
                        actor,
                        body.Nombre,
                        body.TerminosConvenio,
                        body.ViaDatosAcademicos,
                        body.ContactoDesignado),
                    ct);

                return Results.Created($"/api/v1/universidades/{creada.Id}", creada);
            }));

        grupo.MapGet("/{universidadId:guid}", (Guid universidadId, HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarUniversidadDetalleQuery(actor, universidadId), ct))));

        grupo.MapPut("/{universidadId:guid}/convenio", (
            Guid universidadId,
            HttpContext http,
            ActualizarConvenioRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new ActualizarConvenioUniversidadCommand(
                        actor,
                        universidadId,
                        body.Nombre,
                        body.TerminosConvenio,
                        body.ViaDatosAcademicos,
                        body.ContactoDesignado),
                    ct))));

        grupo.MapPost("/{universidadId:guid}/carreras", (
            Guid universidadId,
            HttpContext http,
            AgregarCarreraRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var carrera = await mediator.Send(
                    new AgregarCarreraElegibleCommand(actor, universidadId, body.Nombre),
                    ct);

                return Results.Created($"/api/v1/universidades/{universidadId}/carreras/{carrera.Id}", carrera);
            }));

        grupo.MapPost("/{universidadId:guid}/costos-matricula", (
            Guid universidadId,
            HttpContext http,
            RegistrarCostoMatriculaRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var costo = await mediator.Send(
                    new RegistrarCostoMatriculaCommand(actor, universidadId, body.CodigoPeriodo, body.Monto, body.Moneda),
                    ct);

                return Results.Created(
                    $"/api/v1/universidades/{universidadId}/costos-matricula/{Uri.EscapeDataString(costo.CodigoPeriodo)}",
                    costo);
            }));

        grupo.MapGet("/{universidadId:guid}/costos-matricula/{codigoPeriodo}", (
            Guid universidadId,
            string codigoPeriodo,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new ConsultarCostoMatriculaPeriodoQuery(actor, universidadId, codigoPeriodo),
                    ct))));

        grupo.MapPost("/{universidadId:guid}/inicios-inscripciones", (
            Guid universidadId,
            HttpContext http,
            RegistrarInicioInscripcionesUniversidadRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var inicio = await mediator.Send(
                    new RegistrarInicioInscripcionesUniversidadCommand(actor, universidadId, body.CodigoPeriodo, body.FechaInicio),
                    ct);

                return Results.Created(
                    $"/api/v1/universidades/{universidadId}/inicios-inscripciones/{Uri.EscapeDataString(inicio.CodigoPeriodo)}",
                    inicio);
            }));

        grupo.MapGet("/{universidadId:guid}/inicios-inscripciones/{codigoPeriodo}", (
            Guid universidadId,
            string codigoPeriodo,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new ConsultarInicioInscripcionesUniversidadQuery(actor, universidadId, codigoPeriodo),
                    ct))));

        return app;
    }
}
