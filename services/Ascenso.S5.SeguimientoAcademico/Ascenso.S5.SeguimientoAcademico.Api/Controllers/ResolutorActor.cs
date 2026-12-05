using System.Security.Claims;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S5.SeguimientoAcademico.Api.Controllers;

/// <summary>
/// Actor desde los claims (Keycloak) o, detrás de YARP sin JWT, desde las cabeceras X-Actor-* (mismo criterio que
/// S3 y S4). <c>X-Actor-Universidad-Id</c> / claim <c>universidad_id</c> identifica la universidad del enlace.
/// </summary>
internal static class ResolutorActor
{
    public static ActorActual? Resolver(ControllerBase controller)
    {
        var user = controller.User;
        var usuario = user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier) ?? Cabecera(controller, "X-Actor-Usuario-Id");
        if (!Guid.TryParse(usuario, out var usuarioId) || usuarioId == Guid.Empty)
        {
            return null;
        }

        var rol = user.FindFirstValue(ClaimTypes.Role) ?? user.FindFirstValue("role") ?? Cabecera(controller, "X-Actor-Rol") ?? string.Empty;
        var programas = (user.FindFirstValue("programas") ?? Cabecera(controller, "X-Actor-Programas") ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(valor => Guid.TryParse(valor, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToList();
        var universidad = user.FindFirstValue("universidad_id") ?? Cabecera(controller, "X-Actor-Universidad-Id");
        Guid? universidadId = Guid.TryParse(universidad, out var u) && u != Guid.Empty ? u : null;

        return new ActorActual(usuarioId, rol, programas, universidadId);
    }

    public static Guid? CorrelationId(ControllerBase controller) =>
        Guid.TryParse(Cabecera(controller, "X-Correlation-Id"), out var id) && id != Guid.Empty ? id : null;

    private static string? Cabecera(ControllerBase controller, string nombre) =>
        controller.Request.Headers.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor.ToString())
            ? valor.ToString()
            : null;
}
