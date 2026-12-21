using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.EstadoFinanciero;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Endpoints;

/// <summary>Endpoints de estado financiero por programa (RF-23) y exportación para auditorías externas (RF-36).</summary>
internal static class EstadoFinancieroYAuditoriaEndpoints
{
    public static IEndpointRouteBuilder MapEstadoFinancieroYAuditoriaEndpoints(this IEndpointRouteBuilder app)
    {
        var financiero = app.MapGroup("/api/v1/reportes/financiero");

        financiero.MapGet("/programas/{programaId:guid}", (
            Guid programaId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarEstadoFinancieroQuery(actor, programaId), ct))));

        financiero.MapPost("/programas/{programaId:guid}/exportaciones", (
            Guid programaId,
            HttpContext http,
            SolicitarExportacionFinancieraRequest? body,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var exportacion = await mediator.Send(
                    new SolicitarExportacionEstadoFinancieroCommand(actor, programaId, body?.SnapshotId, body?.Formato),
                    ct);

                return Results.Accepted($"/api/v1/reportes/financiero/exportaciones/{exportacion.ExportacionId}", exportacion);
            }));

        financiero.MapGet("/exportaciones/{exportacionId:guid}", (
            Guid exportacionId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarExportacionEstadoFinancieroQuery(actor, exportacionId), ct))));

        financiero.MapGet("/exportaciones/{exportacionId:guid}/archivo", (
            Guid exportacionId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var archivo = await mediator.Send(new DescargarArchivoExportacionFinancieraQuery(actor, exportacionId), ct);
                return Results.File(archivo.Contenido, archivo.ContentType, archivo.NombreArchivo);
            }));

        var auditoria = app.MapGroup("/api/v1/reportes/auditoria/exportaciones");

        auditoria.MapPost("", (
            HttpContext http,
            SolicitarExportacionAuditoriaRequest? body,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var exportacion = await mediator.Send(
                    new SolicitarExportacionAuditoriaCommand(actor, body?.Tipo, body?.ProgramaId, body?.Formato),
                    ct);

                return Results.Accepted($"/api/v1/reportes/auditoria/exportaciones/{exportacion.ExportacionId}", exportacion);
            }));

        auditoria.MapGet("/{exportacionId:guid}", (
            Guid exportacionId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
                Results.Ok(await mediator.Send(new ConsultarExportacionAuditoriaQuery(actor, exportacionId), ct))));

        auditoria.MapGet("/{exportacionId:guid}/archivo", (
            Guid exportacionId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
            ComunicacionesHttpHelpers.ConActorAsync(http, async actor =>
            {
                var archivo = await mediator.Send(new DescargarArchivoExportacionAuditoriaQuery(actor, exportacionId), ct);
                return Results.File(archivo.Contenido, archivo.ContentType, archivo.NombreArchivo);
            }));

        return app;
    }
}
