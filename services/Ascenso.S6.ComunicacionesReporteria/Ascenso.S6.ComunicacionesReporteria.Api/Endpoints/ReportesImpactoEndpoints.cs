using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Consentimientos;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReportesImpacto;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Endpoints;

/// <summary>Endpoints de consentimiento por donante y reportes de impacto anonimizados (RF-33 · HU-33.1, HU-33.2).</summary>
internal static class ReportesImpactoEndpoints
{
    public static IEndpointRouteBuilder MapReportesImpactoEndpoints(this IEndpointRouteBuilder app)
    {
        var consentimientos = app.MapGroup("/api/v1/consentimientos-donantes");

        consentimientos.MapPost("", (
            HttpContext http,
            RegistrarConsentimientoRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(
                    new RegistrarConsentimientoDonanteCommand(
                        actor,
                        body.DonanteId,
                        body.AceptaPresentacionIndividual,
                        body.BecarioId),
                    ct))));

        consentimientos.MapGet("/mios", (HttpContext http, IMediator mediator, CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ListarMisConsentimientosQuery(actor), ct))));

        var reportes = app.MapGroup("/api/v1/reportes/impacto");

        reportes.MapPost("", (
            HttpContext http,
            SolicitarReporteImpactoRequest body,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var solicitud = await mediator.Send(
                    new SolicitarReporteImpactoCommand(actor, body.DonanteId, body.CodigoPeriodo),
                    ct);

                return Results.Accepted($"/api/v1/reportes/impacto/{solicitud.ReporteId}", solicitud);
            }));

        reportes.MapGet("/{reporteId:guid}", (
            Guid reporteId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarReporteImpactoQuery(actor, reporteId), ct))));

        reportes.MapGet("", (
            Guid? donanteId,
            string? codigoPeriodo,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ListarReportesImpactoQuery(actor, donanteId, codigoPeriodo), ct))));

        return app;
    }
}
