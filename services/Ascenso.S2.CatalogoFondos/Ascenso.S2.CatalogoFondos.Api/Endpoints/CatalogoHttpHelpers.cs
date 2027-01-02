using System.Security.Claims;
using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Infrastructure.Seguridad;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S2.CatalogoFondos.Api.Endpoints;

/// <summary>
/// Helpers HTTP transversales de S2: manejo unificado de excepciones (ProblemDetails),
/// extracción de actor autenticado, correlación y validación de frontera privada.
/// </summary>
internal static class CatalogoHttpHelpers
{
    public static IApplicationBuilder UsarManejadorExcepcionesCatalogo(this IApplicationBuilder app) =>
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
                        "El recurso fue modificado simultáneamente por otro usuario. Recarga e intenta nuevamente."),
                    BadHttpRequestException ex => (
                        StatusCodes.Status400BadRequest,
                        "Solicitud inválida",
                        "SOLICITUD_INVALIDA",
                        ex.Message),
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
        Func<ActorSolicitudCatalogo, Task<IResult>> accion)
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

    public static ActorSolicitudCatalogo? ResolverActor(HttpContext http)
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
        var claimProgramas = http.User.FindFirst("programas")?.Value;
        var tieneHeaderProgramas = http.Request.Headers.TryGetValue("X-Actor-Programas", out var headerProgramas);
        var programasTexto = !string.IsNullOrWhiteSpace(claimProgramas)
            ? claimProgramas
            : tieneHeaderProgramas
                ? headerProgramas.ToString()
                : null;

        if (programasTexto is not null)
        {
            programasAsignados = programasTexto
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
                .Where(g => g != Guid.Empty)
                .ToList();
        }

        return new ActorSolicitudCatalogo(usuarioId.Value, rol, programasAsignados);
    }

    public static Guid? ObtenerCorrelationId(HttpContext http) =>
        http.Request.Headers.TryGetValue("X-Correlation-Id", out var corrHeader)
        && Guid.TryParse(corrHeader.ToString(), out var corrGuid)
        && corrGuid != Guid.Empty
            ? corrGuid
            : null;

    public static IResult? VerificarFronteraPrivada(
        HttpContext http,
        ValidadorScopeInternoFondos validador,
        string scopeRequerido)
    {
        var auth = validador.ValidarAuthorizationHeader(http.Request.Headers.Authorization.ToString(), scopeRequerido);
        if (auth.Estado == EstadoAutorizacionInternaFondos.NO_AUTENTICADO)
        {
            return Results.Problem(
                title: "Error de frontera privada",
                detail: auth.Motivo,
                statusCode: StatusCodes.Status401Unauthorized,
                instance: http.Request.Path);
        }

        if (auth.Estado == EstadoAutorizacionInternaFondos.PROHIBIDO)
        {
            return Results.Problem(
                title: "Acceso denegado en frontera privada",
                detail: auth.Motivo,
                statusCode: StatusCodes.Status403Forbidden,
                instance: http.Request.Path);
        }

        return null;
    }

    public static (int Status, string Title, string Code, string Detail) MapearExcepcionDeDominio(ExcepcionDeDominio ex) =>
        ex.Codigo switch
        {
            "NO_AUTENTICADO"
                => (StatusCodes.Status401Unauthorized, "No autenticado", ex.Codigo, ex.Message),
            "ACCESO_DENEGADO_CALENDARIO" or "ACCESO_DENEGADO_UNIVERSIDADES" or "ACCESO_DENEGADO_PROGRAMAS" or "ACCESO_DENEGADO_RUBRICA" or "ACCESO_DENEGADO_DONANTES" or "ACCESO_DENEGADO_PRESUPUESTO"
                => (StatusCodes.Status403Forbidden, "Acceso denegado", ex.Codigo, ex.Message),
            "PERIODO_NO_ENCONTRADO" or "UNIVERSIDAD_NO_ENCONTRADA" or "PROGRAMA_NO_ENCONTRADO" or "RUBRICA_NO_CONFIGURADA" or "DONANTE_NO_ENCONTRADO" or "RESERVA_NO_ENCONTRADA"
                => (StatusCodes.Status404NotFound, "Recurso no encontrado", ex.Codigo, ex.Message),
            "PERIODO_DUPLICADO" or "INICIO_INSCRIPCIONES_DUPLICADO" or "UNIVERSIDAD_DUPLICADA" or "CARRERA_DUPLICADA" or "PROGRAMA_DUPLICADO" or "DONANTE_YA_ASOCIADO" or "DONANTE_DUPLICADO"
                or "CUPO_INSUFICIENTE" or "CUPO_CICLO_INSUFICIENTE" or "PRESUPUESTO_INSUFICIENTE" or "RESERVA_DUPLICADA" or "RESERVA_YA_LIBERADA" or "RESERVA_CONFIRMADA_NO_LIBERABLE" or "CONCURRENCIA_PRESUPUESTO"
                => (StatusCodes.Status409Conflict, "Conflicto de negocio", ex.Codigo, ex.Message),
            _ => (StatusCodes.Status422UnprocessableEntity, "Regla de negocio incumplida", ex.Codigo, ex.Message)
        };
}
