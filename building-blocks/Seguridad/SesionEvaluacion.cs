using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.Seguridad;

// Validación del JWT que S1 emite tras verificar el segundo factor. No admite identidad por cabeceras.
internal static class SesionEvaluacion
{
    public static async Task<ClaimsIdentity?> ValidarAsync(HttpContext http, bool exigirMfa = true)
    {
        var config = http.RequestServices.GetRequiredService<IConfiguration>();
        var clave = config["SesionToken:SigningKey"];
        var bearer = http.Request.Headers.Authorization.ToString();
        if (clave is not { Length: >= 32 } || clave == config["ASCENSO_COMITE_BFF_KEY"]
            || !bearer.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;

        var token = await new JsonWebTokenHandler { MapInboundClaims = false }.ValidateTokenAsync(
            bearer[7..], new TokenValidationParameters
            {
                ValidIssuer = config["SesionToken:Issuer"] ?? "ascenso-s1-identidad",
                ValidAudience = config["SesionToken:Audience"] ?? "ascenso-plataforma",
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave)),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                RequireSignedTokens = true, ValidateIssuerSigningKey = true,
                ValidateLifetime = true, ClockSkew = TimeSpan.Zero
            });
        if (!token.IsValid || (exigirMfa && !token.ClaimsIdentity.HasClaim("amr", "mfa"))
            || !Guid.TryParse(token.ClaimsIdentity.FindFirst("sub")?.Value, out var id)
            || id == Guid.Empty) return null;
        return token.ClaimsIdentity;
    }

    public static bool Puede(this ClaimsIdentity actor, string rol, string permiso) =>
        actor.FindAll("roles").Any(c => c.Value.Equals(rol, StringComparison.OrdinalIgnoreCase))
        && actor.HasClaim("permisos", permiso);
}
