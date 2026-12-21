using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.LineaTiempo;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReporteInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Endpoints;

/// <summary>Endpoints de línea de tiempo de becas (RF-28) y reporte consolidado institucional (RF-34).</summary>
internal static class LineaTiempoYInstitucionalEndpoints
{
    public static IEndpointRouteBuilder MapLineaTiempoYInstitucionalEndpoints(this IEndpointRouteBuilder app)
    {
        // Línea de tiempo solo lectura (RF-28 · HU-28.1): sin rutas de escritura (otros verbos -> 405).
        var lineasTiempo = app.MapGroup("/api/v1/lineas-tiempo/becas");

        lineasTiempo.MapGet("", (
            Guid? programaId,
            int? pagina,
            int? tamanoPagina,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ListarBecasConsultablesQuery(actor, programaId, pagina, tamanoPagina), ct))));

        lineasTiempo.MapGet("/{becaId:guid}", (
            Guid becaId,
            int? pagina,
            int? tamanoPagina,
            string? orden,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ObtenerLineaTiempoBecaQuery(actor, becaId, pagina, tamanoPagina, orden), ct))));

        lineasTiempo.MapGet("/{becaId:guid}/eventos/{eventoId:guid}", (
            Guid becaId,
            Guid eventoId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ObtenerEventoLineaTiempoQuery(actor, becaId, eventoId), ct))));

        // Reporte consolidado institucional, solo Dirección (RF-34 · HU-34.1).
        var institucional = app.MapGroup("/api/v1/reportes/institucional");

        institucional.MapPost("", (
            HttpContext http,
            SolicitarReporteInstitucionalRequest? body,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var solicitud = await mediator.Send(
                    new SolicitarReporteInstitucionalCommand(actor, body?.Desglose ?? TipoDesglose.NINGUNO, body?.Valor),
                    ct);

                return Results.Accepted($"/api/v1/reportes/institucional/{solicitud.SolicitudId}", solicitud);
            }));

        institucional.MapGet("/{solicitudId:guid}", (
            Guid solicitudId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ObtenerReporteInstitucionalQuery(actor, solicitudId), ct))));

        return app;
    }
}
