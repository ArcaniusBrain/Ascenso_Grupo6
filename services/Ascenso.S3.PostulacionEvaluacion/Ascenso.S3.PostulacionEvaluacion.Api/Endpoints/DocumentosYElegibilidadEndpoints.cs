using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Api.Endpoints;

public sealed record CargarDocumentoRequest(
    string NombreArchivoOriginal,
    string? TipoMime,
    string ContenidoBase64);

public sealed record RechazarDocumentoRequest(
    string? Motivo,
    DateOnly FechaLimiteResubida);

public sealed record AnularNoElegibleRequest(
    string? Justificacion);

public static class DocumentosYElegibilidadEndpoints
{
    public static WebApplication MapDocumentosYElegibilidadEndpoints(
        this WebApplication app,
        Func<HttpContext, ActorActual?> resolverActor,
        Func<HttpContext, Guid> resolverCorrelationId,
        Func<HttpContext, IResult> noAutenticado)
    {
        // ── Documentos de soporte (RF-03: HU-03.1 y HU-03.2) ──────────────────
        app.MapGet("/api/v1/postulaciones/{postulacionId:guid}/documentos", async (
            Guid postulacionId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var actor = resolverActor(http);
            if (actor is null)
            {
                return noAutenticado(http);
            }

            var correlationId = resolverCorrelationId(http);
            var resultado = await mediator.Send(
                new ListarDocumentosPostulacionQuery(actor, postulacionId, correlationId),
                ct);

            return Results.Ok(resultado);
        });

        app.MapPost("/api/v1/postulaciones/{postulacionId:guid}/documentos/{documentoId:guid}/cargar", async (
            Guid postulacionId,
            Guid documentoId,
            HttpContext http,
            CargarDocumentoRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var actor = resolverActor(http);
            if (actor is null)
            {
                return noAutenticado(http);
            }

            byte[] contenido;
            if (string.IsNullOrWhiteSpace(body.ContenidoBase64))
            {
                contenido = [];
            }
            else
            {
                try
                {
                    contenido = Convert.FromBase64String(body.ContenidoBase64);
                }
                catch (FormatException)
                {
                    throw new ExcepcionDeDominio(
                        "El contenido del archivo debe estar codificado en Base64 válido.",
                        "DOCUMENTO_CONTENIDO_INVALIDO");
                }
            }

            var correlationId = resolverCorrelationId(http);
            var resultado = await mediator.Send(
                new CargarDocumentoCommand(
                    actor,
                    postulacionId,
                    documentoId,
                    body.NombreArchivoOriginal,
                    body.TipoMime,
                    contenido,
                    correlationId),
                ct);

            return Results.Ok(resultado);
        });

        app.MapGet("/api/v1/postulaciones/{postulacionId:guid}/documentos/{documentoId:guid}/descarga", async (
            Guid postulacionId,
            Guid documentoId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var actor = resolverActor(http);
            if (actor is null)
            {
                return noAutenticado(http);
            }

            var correlationId = resolverCorrelationId(http);
            var enlace = await mediator.Send(
                new ObtenerEnlaceDescargaDocumentoQuery(actor, postulacionId, documentoId, correlationId),
                ct);

            return Results.Ok(enlace);
        });

        app.MapPost("/api/v1/postulaciones/{postulacionId:guid}/documentos/{documentoId:guid}/rechazar", async (
            Guid postulacionId,
            Guid documentoId,
            HttpContext http,
            RechazarDocumentoRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var actor = resolverActor(http);
            if (actor is null)
            {
                return noAutenticado(http);
            }

            var correlationId = resolverCorrelationId(http);
            var resultado = await mediator.Send(
                new RechazarDocumentoCommand(
                    actor,
                    postulacionId,
                    documentoId,
                    body.Motivo,
                    body.FechaLimiteResubida,
                    correlationId),
                ct);

            return Results.Ok(resultado);
        });

        // ── Elegibilidad y anulación (RF-04: HU-04.1 y HU-04.2) ───────────────
        app.MapPost("/api/v1/postulaciones/{postulacionId:guid}/verificar", async (
            Guid postulacionId,
            HttpContext http,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var actor = resolverActor(http);
            if (actor is null)
            {
                return noAutenticado(http);
            }

            var correlationId = resolverCorrelationId(http);
            var resultado = await mediator.Send(
                new VerificarElegibilidadCommand(actor, postulacionId, correlationId),
                ct);

            return Results.Ok(resultado);
        });

        app.MapPost("/api/v1/postulaciones/{postulacionId:guid}/anular-no-elegible", async (
            Guid postulacionId,
            HttpContext http,
            AnularNoElegibleRequest body,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var actor = resolverActor(http);
            if (actor is null)
            {
                return noAutenticado(http);
            }

            var correlationId = resolverCorrelationId(http);
            var resultado = await mediator.Send(
                new AnularNoElegibleCommand(actor, postulacionId, body.Justificacion, correlationId),
                ct);

            return Results.Ok(resultado);
        });

        return app;
    }
}
