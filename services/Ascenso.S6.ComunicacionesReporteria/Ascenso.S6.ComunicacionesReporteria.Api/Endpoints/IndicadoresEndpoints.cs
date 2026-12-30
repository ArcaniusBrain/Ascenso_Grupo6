using System.Security.Claims;
using System.Text;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using MediatR;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Api.Endpoints;

public sealed class IndicadoresHub : Hub { }

public sealed class AvisoPanel(IHubContext<IndicadoresHub> hub) : IAvisoPanel
{
    public Task ActualizarAsync(CancellationToken ct) => hub.Clients.All.SendAsync("IndicadoresActualizados", ct);
}

public static class IndicadoresEndpoints
{
    private const string Politica = "DireccionIndicadores";

    public static void AgregarPanel(this IServiceCollection services, IConfiguration config)
    {
        services.AddSignalR();
        services.AddSingleton<IAvisoPanel, AvisoPanel>();
        services.AddAuthentication().AddJwtBearer(Politica, options =>
        {
            options.MapInboundClaims = false;
            var clave = config["SesionToken:SigningKey"];
            options.TokenValidationParameters = new()
            {
                ValidIssuer = config["SesionToken:Issuer"] ?? "ascenso-s1-identidad",
                ValidAudience = config["SesionToken:Audience"] ?? "ascenso-plataforma",
                IssuerSigningKey = clave is { Length: >= 32 } && clave != config["ASCENSO_COMITE_BFF_KEY"]
                    ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave)) : null,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                RequireSignedTokens = true, ValidateIssuerSigningKey = true, ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero, NameClaimType = "sub", RoleClaimType = "roles"
            };
        });
        services.AddAuthorizationBuilder().AddPolicy(Politica, p => p.AddAuthenticationSchemes(Politica)
            .RequireAuthenticatedUser().RequireClaim("amr", "mfa").RequireClaim("permisos", "reportes.institucional")
            .RequireAssertion(c => Guid.TryParse(c.User.FindFirstValue("sub"), out var id) && id != Guid.Empty &&
                c.User.FindAll("roles").Any(r => r.Value.ToUpperInvariant() is "DIRECCIÓN" or "DIRECCION")));
    }

    public static void MapIndicadores(this WebApplication app)
    {
        app.MapHub<IndicadoresHub>("/hubs/indicadores", o => o.CloseOnAuthenticationExpiration = true)
            .RequireAuthorization(Politica);
        app.MapGet("/api/v1/indicadores", async Task<IResult> (ISender sender, HttpContext http, CancellationToken ct) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            try { return Results.Ok(await sender.Send(new ConsultarIndicadores(), ct)); }
            catch (Exception ex) when (ex is MongoException or TimeoutException or PanelNoDisponibleException)
            {
                return Results.Problem(statusCode: 503, title: "Lectura de indicadores no disponible");
            }
        }).RequireAuthorization(Politica);
    }
}
