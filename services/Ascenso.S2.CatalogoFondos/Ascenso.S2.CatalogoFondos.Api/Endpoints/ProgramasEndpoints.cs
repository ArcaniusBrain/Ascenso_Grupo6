using System.Text.Json;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Api.Endpoints;

/// <summary>Endpoints de programas de becas, condiciones, compromiso y política de consecuencias (RF-11, RF-17, RF-25).</summary>
internal static class ProgramasEndpoints
{
    public static IEndpointRouteBuilder MapProgramasEndpoints(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/v1/programas");

        grupo.MapGet("", (HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ListarProgramasQuery(actor), ct))));

        grupo.MapPost("", (HttpContext http, CrearProgramaRequest body, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var creado = await mediator.Send(
                    new CrearProgramaCommand(
                        actor,
                        body.Nombre,
                        body.PeriodoInicio,
                        body.CupoBecarios,
                        body.DuracionPeriodos,
                        body.MontoPorPeriodo,
                        body.Moneda,
                        body.ModalidadPago,
                        body.Alcance,
                        body.PermiteAcumulacion),
                    ct);

                return Results.Created($"/api/v1/programas/{creado.Id}", creado);
            }));

        grupo.MapGet("/{programaId:guid}", (Guid programaId, HttpContext http, IMediator mediator, CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarProgramaDetalleQuery(actor, programaId), ct))));

        grupo.MapPut("/{programaId:guid}/configuracion-base", (
            Guid programaId,
            HttpContext http,
            ActualizarConfiguracionProgramaRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new ActualizarConfiguracionBaseProgramaCommand(
                        actor,
                        programaId,
                        body.Nombre,
                        body.MontoPorPeriodo,
                        body.Moneda,
                        body.ModalidadPago,
                        body.Alcance,
                        body.PermiteAcumulacion),
                    ct))));

        grupo.MapPost("/{programaId:guid}/donantes", (
            Guid programaId,
            HttpContext http,
            AsociarDonanteProgramaRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new AsociarDonanteAProgramaCommand(actor, programaId, body.DonanteId),
                    ct))));

        grupo.MapPut("/{programaId:guid}/elegibilidad", (
            Guid programaId,
            HttpContext http,
            ConfigurarElegibilidadRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new ConfigurarElegibilidadProgramaCommand(actor, programaId, body.Restricciones),
                    ct))));

        grupo.MapPut("/{programaId:guid}/condiciones", (
            Guid programaId,
            HttpContext http,
            ConfigurarCondicionesRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
            {
                var promedioTexto = ExtraerPromedioComoTexto(body.PromedioMinimo);

                var detalle = await mediator.Send(
                    new ConfigurarCondicionesProgramaCommand(
                        actor,
                        programaId,
                        promedioTexto,
                        body.ExigeHorasServicio,
                        body.HorasServicio,
                        body.ReportesExigidos,
                        body.DuracionMaxPausaMeses,
                        body.DescripcionRenovacion),
                    ct);

                return Results.Ok(detalle);
            }));

        grupo.MapPut("/{programaId:guid}/compromiso", (
            Guid programaId,
            HttpContext http,
            ConfigurarCompromisoProgramaRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new ConfigurarCompromisoProgramaCommand(
                        actor,
                        programaId,
                        body.ExigeCompromiso,
                        body.CondicionesCompromiso,
                        CatalogoHttpHelpers.ObtenerCorrelationId(http)),
                    ct))));

        // Política de consecuencias (RF-25: HU-25.1): recurso propio visible solo al coordinador del programa y Dirección.
        grupo.MapGet("/{programaId:guid}/politica-consecuencias", (
            Guid programaId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarPoliticaConsecuenciasQuery(actor, programaId), ct))));

        grupo.MapPut("/{programaId:guid}/politica-consecuencias", (
            Guid programaId,
            HttpContext http,
            ConfigurarPoliticaConsecuenciasRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new ConfigurarPoliticaConsecuenciasCommand(
                        actor,
                        programaId,
                        body.Contempladas,
                        body.Descripcion,
                        CatalogoHttpHelpers.ObtenerCorrelationId(http)),
                    ct))));

        // Plantilla de rúbrica de evaluación del programa (RF-07 · HU-07.1 / proveedor para S3 HU-07.2).
        grupo.MapGet("/{programaId:guid}/rubrica", (
            Guid programaId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarRubricaProgramaQuery(actor, programaId), ct))));

        grupo.MapPut("/{programaId:guid}/rubrica", (
            Guid programaId,
            HttpContext http,
            ConfigurarRubricaProgramaRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            CatalogoHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new ConfigurarRubricaProgramaCommand(
                        actor,
                        programaId,
                        body.Criterios,
                        body.MetodoConsolidacion,
                        body.UmbralDiscrepancia),
                    ct))));

        return app;
    }

    private static string? ExtraerPromedioComoTexto(JsonElement? promedioMinimo) =>
        promedioMinimo switch
        {
            null => null,
            { ValueKind: JsonValueKind.String } e => e.GetString(),
            { ValueKind: JsonValueKind.Number } e => e.GetRawText(),
            { ValueKind: JsonValueKind.Null } => null,
            { } e => e.GetRawText()
        };
}
