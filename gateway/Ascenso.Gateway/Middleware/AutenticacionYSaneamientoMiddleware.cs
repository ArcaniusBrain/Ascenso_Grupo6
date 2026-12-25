using System.Text.RegularExpressions;
using Ascenso.Gateway.Seguridad;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Gateway.Middleware;

/// <summary>
/// Middleware de borde que:
/// 1) Elimina SIEMPRE toda cabecera <c>X-Actor-*</c> enviada por clientes externos para evitar suplantación de identidad/rol (H-8).
/// 2) Permite pasar sin JWT únicamente <c>/health</c> y <c>/api/v1/auth/**</c>.
/// 3) En rutas M2M universitarias (<c>/api/v1/universidades/{id}/reportes-academicos/**</c>), exige Bearer y lo reenvía
///    sin <c>X-Actor-*</c> para que S5 valide el JWT RS256 de Keycloak (HU-24.3).
/// 4) En el resto de rutas públicas (<c>/api/v1/**</c> y <c>/hubs/**</c>), verifica criptográficamente el JWT HS256 de S1
///    e inyecta cabeceras <c>X-Actor-*</c> exclusivamente desde los claims verificados.
/// </summary>
public sealed partial class AutenticacionYSaneamientoMiddleware(RequestDelegate next)
{
    public const string CodigoNoAutenticado = "NO_AUTENTICADO";
    public const string CodigoTokenInvalido = "TOKEN_INVALIDO";
    public const string CodigoAuthNoConfigurada = "AUTENTICACION_NO_CONFIGURADA";

    [GeneratedRegex("^/api/v1/universidades/[^/]+/reportes-academicos(/|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PatronRutaUniversidadApi();

    public async Task InvokeAsync(HttpContext context, ValidadorJwtSesionGateway validador)
    {
        // 1. Limpiar SIEMPRE cabeceras X-Actor-* provenientes del exterior (anti-spoofing).
        LimpiarCabecerasActor(context.Request.Headers);

        var path = context.Request.Path.Value ?? string.Empty;

        // 2. Rutas públicas que no requieren JWT (salud y flujo de login/2FA).
        if (EsRutaPublica(path))
        {
            await next(context);
            return;
        }

        // 3. Rutas M2M universitarias (HU-24.3): S5 valida RS256/JWKS de Keycloak y no usa X-Actor-*.
        if (PatronRutaUniversidadApi().IsMatch(path))
        {
            var tokenUniversidad = ExtraerBearerToken(context.Request, permitirQueryHubs: false);
            if (string.IsNullOrWhiteSpace(tokenUniversidad))
            {
                await ResponderProblemaAsync(
                    context,
                    StatusCodes.Status401Unauthorized,
                    "No autenticado",
                    "Se requiere un token Bearer válido para consumir la API de reportes académicos.",
                    CodigoNoAutenticado);
                return;
            }

            await next(context);
            return;
        }

        // 4. Rutas protegidas de la plataforma (/api/v1/* y /hubs/*).
        var esHub = path.StartsWith("/hubs/", StringComparison.OrdinalIgnoreCase);
        var token = ExtraerBearerToken(context.Request, permitirQueryHubs: esHub);
        if (string.IsNullOrWhiteSpace(token))
        {
            await ResponderProblemaAsync(
                context,
                StatusCodes.Status401Unauthorized,
                "No autenticado",
                "Se requiere un token Bearer de sesión válido.",
                CodigoNoAutenticado);
            return;
        }

        var resultado = validador.Validar(token);
        if (resultado.Estado == EstadoValidacionJwtGateway.NO_CONFIGURADO)
        {
            await ResponderProblemaAsync(
                context,
                StatusCodes.Status503ServiceUnavailable,
                "Autenticación no disponible",
                resultado.Motivo ?? "El servicio de verificación JWT no está configurado.",
                CodigoAuthNoConfigurada);
            return;
        }

        if (resultado.Estado != EstadoValidacionJwtGateway.VALIDO || resultado.Actor is null)
        {
            await ResponderProblemaAsync(
                context,
                StatusCodes.Status401Unauthorized,
                "Token inválido",
                resultado.Motivo ?? "El token Bearer es inválido o ha expirado.",
                CodigoTokenInvalido);
            return;
        }

        InyectarCabecerasActorConfiables(context.Request.Headers, resultado.Actor);
        await next(context);
    }

    internal static bool EsRutaPublica(string path) =>
        path.Equals("/health", StringComparison.OrdinalIgnoreCase)
        || path.Equals("/api/v1/auth", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/api/v1/auth/", StringComparison.OrdinalIgnoreCase);

    private static void LimpiarCabecerasActor(IHeaderDictionary headers)
    {
        var claves = headers.Keys
            .Where(k => k.StartsWith("X-Actor-", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        foreach (var clave in claves)
        {
            headers.Remove(clave);
        }
    }

    private static string? ExtraerBearerToken(HttpRequest request, bool permitirQueryHubs)
    {
        if (request.Headers.TryGetValue("Authorization", out var authValues))
        {
            var header = authValues.ToString().Trim();
            if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                var token = header["Bearer ".Length..].Trim();
                if (!string.IsNullOrWhiteSpace(token))
                {
                    return token;
                }
            }
        }

        if (permitirQueryHubs && request.Query.TryGetValue("access_token", out var queryToken))
        {
            var token = queryToken.ToString().Trim();
            if (!string.IsNullOrWhiteSpace(token))
            {
                return token;
            }
        }

        return null;
    }

    private static void InyectarCabecerasActorConfiables(
        IHeaderDictionary headers,
        IdentidadActorVerificada actor)
    {
        headers["X-Actor-Usuario-Id"] = actor.UsuarioId.ToString("D");

        if (!string.IsNullOrWhiteSpace(actor.RolPrincipal))
        {
            headers["X-Actor-Rol"] = actor.RolPrincipal;
        }

        if (!string.IsNullOrWhiteSpace(actor.NombreCompleto))
        {
            headers["X-Actor-Nombre"] = Uri.EscapeDataString(actor.NombreCompleto);
        }

        if (!string.IsNullOrWhiteSpace(actor.Cedula))
        {
            headers["X-Actor-Cedula"] = actor.Cedula;
        }

        if (actor.UniversidadId.HasValue)
        {
            headers["X-Actor-Universidad-Id"] = actor.UniversidadId.Value.ToString("D");
        }

        if (actor.ProgramasAsignados.Count > 0)
        {
            headers["X-Actor-Programas"] = string.Join(",", actor.ProgramasAsignados.Select(p => p.ToString("D")));
        }
    }

    private static Task ResponderProblemaAsync(
        HttpContext context,
        int status,
        string title,
        string detail,
        string code)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json; charset=utf-8";

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["code"] = code;

        if (context.Items.TryGetValue(CorrelationIdMiddleware.HeaderName, out var correlationId)
            && correlationId is string corr)
        {
            problem.Extensions["correlationId"] = corr;
        }

        return context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json; charset=utf-8");
    }
}
