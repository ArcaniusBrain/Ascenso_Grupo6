using System.Security.Claims;
using Ascenso.S4.Becas.Application.Puertos;

namespace Ascenso.S4.Becas.Api.Controllers;

internal static class ActorHttpHelper
{
    public static ActorActual? Resolver(HttpRequest request, ClaimsPrincipal user)
    {
        var usuario = user.FindFirstValue("sub")
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? Cabecera(request, "X-Actor-Usuario-Id");

        if (!Guid.TryParse(usuario, out var usuarioId) || usuarioId == Guid.Empty)
        {
            return null;
        }

        var rol = user.FindFirstValue(ClaimTypes.Role)
            ?? user.FindFirstValue("role")
            ?? Cabecera(request, "X-Actor-Rol")
            ?? string.Empty;
        var cedula = user.FindFirstValue("cedula") ?? Cabecera(request, "X-Actor-Cedula");
        var nombre = user.FindFirstValue("name")
            ?? user.FindFirstValue("preferred_username")
            ?? user.FindFirstValue(ClaimTypes.Name)
            ?? Cabecera(request, "X-Actor-Nombre");

        var programasRaw = user.FindFirstValue("programas") ?? Cabecera(request, "X-Actor-Programas");
        IReadOnlyCollection<Guid>? programas = string.IsNullOrWhiteSpace(programasRaw)
            ? null
            : programasRaw
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(valor => Guid.TryParse(valor, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToArray();

        return new ActorActual(usuarioId, rol, programas, cedula, nombre);
    }

    private static string? Cabecera(HttpRequest request, string nombre) =>
        request.Headers.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor.ToString())
            ? valor.ToString()
            : null;
}
