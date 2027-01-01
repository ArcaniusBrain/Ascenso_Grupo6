using System.Security.Claims;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Endpoints;

/// <summary>Helpers HTTP transversales de S6: manejo de excepciones y resolución de actor autenticado.</summary>
internal static class ComunicacionesHttpHelpers
{
    public static IApplicationBuilder UsarManejadorExcepcionesComunicaciones(this IApplicationBuilder app) =>
        app.UseExceptionHandler(errorApp =>
        {
            errorApp.Run(async context =>
            {
                var feature = context.Features.Get<IExceptionHandlerFeature>();
                var exception = feature?.Error;

                var (status, title, code, detail) = exception switch
                {
                    ExcepcionDeDominio ex => MapearExcepcionDeDominio(ex),
                    DbUpdateConcurrencyException => (
                        StatusCodes.Status409Conflict,
                        "Conflicto de concurrencia",
                        "CONCURRENCIA_CONFLICTO",
                        "El recurso fue modificado simultáneamente. Intenta nuevamente."),
                    _ => (
                        StatusCodes.Status500InternalServerError,
                        "Error interno del servidor",
                        "ERROR_INTERNO",
                        "Ocurrió un error inesperado.")
                };

                context.Response.StatusCode = status;
                context.Response.ContentType = "application/problem+json";

                var problem = new ProblemDetails
                {
                    Status = status,
                    Title = title,
                    Detail = detail,
                    Instance = context.Request.Path
                };
                problem.Extensions["code"] = code;
                problem.Extensions["correlationId"] = Guid.NewGuid();

                await context.Response.WriteAsJsonAsync(problem);
            });
        });

    public static async Task<IResult> ConActorAsync(
        HttpContext http,
        Func<ActorSolicitudComunicaciones, Task<IResult>> accion)
    {
        var actor = ResolverActor(http);
        return actor is null ? NoAutenticado(http) : await accion(actor);
    }

    public static IResult NoAutenticado(HttpContext http) =>
        Results.Problem(
            title: "No autenticado",
            detail: "Se requiere usuario autenticado.",
            statusCode: StatusCodes.Status401Unauthorized,
            instance: http.Request.Path);

    public static ActorSolicitudComunicaciones? ResolverActor(HttpContext http)
    {
        Guid? usuarioId = null;
        var sub = http.User.FindFirst("sub")?.Value;
        if (Guid.TryParse(sub, out var desdeClaim))
        {
            usuarioId = desdeClaim;
        }
        else if (http.Request.Headers.TryGetValue("X-Actor-Usuario-Id", out var headerId)
                 && Guid.TryParse(headerId.ToString(), out var desdeHeader))
        {
            usuarioId = desdeHeader;
        }

        if (usuarioId is null)
        {
            return null;
        }

        var rol = http.User.FindFirst(ClaimTypes.Role)?.Value
                  ?? http.User.FindFirst("role")?.Value
                  ?? (http.Request.Headers.TryGetValue("X-Actor-Rol", out var headerRol)
                      ? headerRol.ToString()
                      : string.Empty);

        List<Guid>? programasAsignados = null;
        if (http.Request.Headers.TryGetValue("X-Actor-Programas", out var headerProgramas)
            && !string.IsNullOrWhiteSpace(headerProgramas.ToString()))
        {
            programasAsignados = headerProgramas.ToString()
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
                .Where(g => g != Guid.Empty)
                .ToList();
        }

        return new ActorSolicitudComunicaciones(usuarioId.Value, rol, programasAsignados);
    }

    public static (int Status, string Title, string Code, string Detail) MapearExcepcionDeDominio(ExcepcionDeDominio ex) =>
        ex.Codigo switch
        {
            "NO_AUTENTICADO"
                => (StatusCodes.Status401Unauthorized, "No autenticado", ex.Codigo, ex.Message),
            "ACCESO_DENEGADO_CONSENTIMIENTO" or "ACCESO_DENEGADO_REPORTES" or "ACCESO_DENEGADO_LINEA_TIEMPO"
                or "ACCESO_DENEGADO_AUDITORIA" or "ACCESO_DENEGADO_NOTIFICACIONES" or "ACCESO_DENEGADO_CONSULTAS"
                => (StatusCodes.Status403Forbidden, "Acceso denegado", ex.Codigo, ex.Message),
            "PERIODO_NO_ENCONTRADO" or "REPORTE_NO_ENCONTRADO" or "LINEA_TIEMPO_NO_ENCONTRADA" or "PERIODO_INEXISTENTE"
                or "SNAPSHOT_NO_ENCONTRADO" or "EXPORTACION_NO_ENCONTRADA"
                or "PROGRAMA_NO_ENCONTRADO" or "SIN_DECISIONES_PARA_EXPORTAR"
                or "CONSULTA_NO_ENCONTRADA" or "REFERENCIA_NO_ENCONTRADA"
                => (StatusCodes.Status404NotFound, "Recurso no encontrado", ex.Codigo, ex.Message),
            "CONCURRENCIA_CONFLICTO"
                => (StatusCodes.Status409Conflict, "Conflicto de concurrencia", ex.Codigo, ex.Message),
            "EXPORTACION_NO_LISTA"
                => (StatusCodes.Status409Conflict, "Exportación aún no disponible", ex.Codigo, ex.Message),
            "EXPORTACION_FALLIDA"
                => (StatusCodes.Status409Conflict, "La exportación falló", ex.Codigo, ex.Message),
            "PAGINACION_INVALIDA"
                => (StatusCodes.Status400BadRequest, "Solicitud inválida", ex.Codigo, ex.Message),
            "LECTURA_NO_DISPONIBLE"
                => (StatusCodes.Status503ServiceUnavailable, "Servicio no disponible", ex.Codigo, ex.Message),
            _ => (StatusCodes.Status422UnprocessableEntity, "Regla de negocio incumplida", ex.Codigo, ex.Message)
        };
}
