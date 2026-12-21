using Ascenso.S1.Identidad.Application.Puertos;
using Ascenso.S1.Identidad.Infrastructure.Seguridad;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S1.Identidad.Api.Endpoints;

/// <summary>Helpers HTTP transversales de S1: manejo de excepciones, resolución de actor y frontera privada OTP.</summary>
internal static class IdentidadHttpHelpers
{
    public static IApplicationBuilder UsarManejadorExcepcionesIdentidad(this IApplicationBuilder app) =>
        app.UseExceptionHandler(errorApp =>
        {
            errorApp.Run(async context =>
            {
                var feature = context.Features.Get<IExceptionHandlerFeature>();
                var exception = feature?.Error;

                var (status, title, code, detail) = exception switch
                {
                    ExcepcionEnvioCodigo ex => (StatusCodes.Status503ServiceUnavailable, "Servicio de envío no disponible", ex.Codigo, ex.Message),
                    ExcepcionDeDominio ex => MapearExcepcionDeDominio(ex),
                    DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflicto de concurrencia", "CONCURRENCIA_CONFLICTO", "El recurso fue modificado simultáneamente. Intenta nuevamente."),
                    _ => (StatusCodes.Status500InternalServerError, "Error interno del servidor", "ERROR_INTERNO", "Ocurrió un error inesperado.")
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

                await context.Response.WriteAsJsonAsync(problem);
            });
        });

    public static async Task<IResult> ConActorAsync(
        HttpContext http,
        Func<Guid, Task<IResult>> accion)
    {
        var actorId = ResolverActorUsuarioId(http);
        return actorId is null
            ? Results.Problem(
                title: "No autenticado",
                detail: "Se requiere usuario autenticado.",
                statusCode: StatusCodes.Status401Unauthorized)
            : await accion(actorId.Value);
    }

    public static Guid? ResolverActorUsuarioId(HttpContext http)
    {
        var sub = http.User.FindFirst("sub")?.Value;
        if (Guid.TryParse(sub, out var desdeClaim))
        {
            return desdeClaim;
        }

        if (http.Request.Headers.TryGetValue("X-Actor-Usuario-Id", out var header)
            && Guid.TryParse(header.ToString(), out var desdeHeader))
        {
            return desdeHeader;
        }

        return null;
    }

    public static IResult? VerificarFronteraPrivadaOtp(HttpContext http, ValidadorScopeInternoOtp validador)
    {
        var auth = validador.ValidarAuthorizationHeader(http.Request.Headers.Authorization.ToString());
        if (auth.Estado == EstadoAutorizacionInterna.NO_AUTENTICADO)
        {
            return Results.Problem(
                title: "Error de frontera privada",
                detail: auth.Motivo,
                statusCode: StatusCodes.Status401Unauthorized);
        }

        if (auth.Estado == EstadoAutorizacionInterna.PROHIBIDO)
        {
            return Results.Problem(
                title: "Acceso denegado en frontera privada",
                detail: auth.Motivo,
                statusCode: StatusCodes.Status403Forbidden);
        }

        return null;
    }

    public static (int Status, string Title, string Code, string Detail) MapearExcepcionDeDominio(ExcepcionDeDominio ex) =>
        ex.Codigo switch
        {
            "CREDENCIALES_INVALIDAS" or "SEGUNDO_FACTOR_INVALIDO" or "SEGUNDO_FACTOR_EXPIRADO" or "SEGUNDO_FACTOR_YA_USADO"
                => (StatusCodes.Status401Unauthorized, "Autenticación fallida", ex.Codigo, ex.Message),
            "ACCESO_DENEGADO_IDENTIDAD" or "AUTO_ESCALAMIENTO_BLOQUEADO" or "PERMISO_RUBRICAS_DENEGADO" or "USUARIO_DESACTIVADO"
                => (StatusCodes.Status403Forbidden, "Acceso denegado", ex.Codigo, ex.Message),
            "ACTOR_NO_ENCONTRADO" or "USUARIO_NO_ENCONTRADO" or "TIPO_USUARIO_NO_ENCONTRADO" or "USUARIO_NO_HABILITADO"
                => (StatusCodes.Status404NotFound, "Recurso no encontrado", ex.Codigo, ex.Message),
            "TIPO_USUARIO_DUPLICADO" or "CEDULA_DUPLICADA" or "CORREO_DUPLICADO" or "TIPO_USUARIO_EN_USO" or "OTP_REUTILIZADO"
                => (StatusCodes.Status409Conflict, "Conflicto de negocio", ex.Codigo, ex.Message),
            "BLOQUEO_2FA_ACTIVO" or "OTP_BLOQUEADO"
                => (StatusCodes.Status429TooManyRequests, "Demasiados intentos fallidos", ex.Codigo, ex.Message),
            "KEYCLOAK_NO_DISPONIBLE" or "FALLO_ENVIO_SEGUNDO_FACTOR"
                => (StatusCodes.Status503ServiceUnavailable, "Servicio temporalmente no disponible", ex.Codigo, ex.Message),
            _ => (StatusCodes.Status422UnprocessableEntity, "Regla de negocio incumplida", ex.Codigo, ex.Message)
        };
}
