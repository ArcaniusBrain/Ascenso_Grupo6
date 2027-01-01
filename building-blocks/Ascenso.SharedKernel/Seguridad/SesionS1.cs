using System.Security.Claims;

namespace Ascenso.SharedKernel.Seguridad;

/// <summary>Claims de S1 ya autenticados por JwtBearer. Nunca se lee identidad de cabeceras de actor.</summary>
public static class SesionS1
{
    public const string Esquema = "SesionS1";
    public const string Programas = "programas_asignados";

    public static ClaimsPrincipal? Verificada(this ClaimsPrincipal usuario, bool exigirMfa = true)
    {
        if (usuario.Identity?.IsAuthenticated != true || (exigirMfa && !usuario.HasClaim("amr", "mfa"))
            || !Guid.TryParse(usuario.FindFirst("sub")?.Value, out var id) || id == Guid.Empty
            || usuario.FindAll(Programas).Any(c => !Guid.TryParse(c.Value, out var p) || p == Guid.Empty))
            return null;
        return usuario;
    }

    public static bool Puede(this ClaimsPrincipal usuario, string rol, string permiso) =>
        usuario.FindAll("roles").Any(c => c.Value.Equals(rol, StringComparison.OrdinalIgnoreCase))
        && usuario.HasClaim("permisos", permiso);
}
