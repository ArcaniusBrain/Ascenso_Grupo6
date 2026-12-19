using System.Security.Claims;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.S5.SeguimientoAcademico.Api.Seguridad;

/// <summary>
/// Credencial del sistema académico de una universidad (HU-24.3, ADR-09, ADR-19; design.md §1): token de Keycloak
/// (client_credentials) con firma, emisor, audiencia y vigencia verificados. La universidad sale de la claim
/// <c>universidad_id</c>, que Keycloak fija por cliente. Las cabeceras X-Actor-* no se usan en estas rutas.
/// </summary>
public static class AutenticacionUniversidadApi
{
    public const string Esquema = "UniversidadApi";
    public const string Politica = "UniversidadApi";
    public const string Permiso = "universidad.reportes.crear";
    public const string ClaimUniversidad = "universidad_id";

    public static IServiceCollection AddAutenticacionUniversidadApi(this IServiceCollection services, IConfiguration configuration)
    {
        // Con un solo esquema registrado, ASP.NET Core lo usaría por defecto en todas las rutas. El resto de S5 sigue
        // resolviendo el actor como hasta ahora.
        AppContext.SetSwitch("Microsoft.AspNetCore.Authentication.SuppressAutoDefaultScheme", true);

        services.AddAuthentication().AddJwtBearer(Esquema, options =>
        {
            // Sin Authority no hay claves con qué validar y todo token se rechaza (fail closed).
            var authority = configuration["Auth:Authority"];
            options.Authority = string.IsNullOrWhiteSpace(authority) ? null : authority;
            options.Audience = configuration["Auth:Audience"] ?? "ascenso-api";
            options.RequireHttpsMetadata = configuration.GetValue("Auth:RequireHttpsMetadata", true);
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                RequireExpirationTime = true,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ClockSkew = TimeSpan.FromMinutes(1)
            };
        });

        services.AddAuthorizationBuilder().AddPolicy(Politica, politica => politica
            .AddAuthenticationSchemes(Esquema)
            .RequireAuthenticatedUser()
            .RequireAssertion(contexto => TienePermiso(contexto.User) && ResolverEmisor(contexto.User) is not null));

        return services;
    }

    public static EmisorUniversidad? ResolverEmisor(ClaimsPrincipal usuario) =>
        Guid.TryParse(usuario.FindFirstValue("sub"), out var emisorId) && emisorId != Guid.Empty
        && Guid.TryParse(usuario.FindFirstValue(ClaimUniversidad), out var universidadId) && universidadId != Guid.Empty
            ? new EmisorUniversidad(emisorId, universidadId)
            : null;

    private static bool TienePermiso(ClaimsPrincipal usuario) =>
        (usuario.FindFirstValue("scope") ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Contains(Permiso, StringComparer.Ordinal);
}
