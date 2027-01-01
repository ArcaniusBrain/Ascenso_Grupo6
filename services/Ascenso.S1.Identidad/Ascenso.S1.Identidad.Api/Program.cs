using Ascenso.SharedKernel.Seguridad;
using Microsoft.IdentityModel.Tokens;
using Ascenso.S1.Identidad.Api.Endpoints;
using Ascenso.S1.Identidad.Infrastructure;
using Ascenso.S1.Identidad.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
// El gateway sanea X-Actor-*. El servicio verifica el bearer también en llamadas directas.
builder.Services.AddAuthentication(SesionS1.Esquema).AddJwtBearer(SesionS1.Esquema, options =>
{
    options.MapInboundClaims = false;
    var config = builder.Configuration;
    var clave = config["SesionToken:SigningKey"];
    options.TokenValidationParameters = new()
    {
        ValidIssuer = config["SesionToken:Issuer"] ?? "ascenso-s1-identidad",
        ValidAudience = config["SesionToken:Audience"] ?? "ascenso-plataforma",
        IssuerSigningKey = clave is { Length: >= 32 } && clave != config["ASCENSO_COMITE_BFF_KEY"]
            ? new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(clave)) : null,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateIssuerSigningKey = true, RequireSignedTokens = true, ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});
builder.Services.AddIdentidadService(builder.Configuration);

var app = builder.Build();
app.UseAuthentication();

if (args.Contains("--migrar", StringComparer.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<IdentidadDbContext>();
    await db.Database.MigrateAsync();
    var sembrados = await SembradorIdentidadDesarrollo.SembrarTiposPredefinidosAsync(db);
    Console.WriteLine($"S1 migrado correctamente (schema '{IdentidadDbContext.Schema}'). Tipos predefinidos creados: {sembrados}.");
    return;
}

app.UsarManejadorExcepcionesIdentidad();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", service = "Ascenso.S1.Identidad" }));
app.MapUsuariosYTiposEndpoints();
app.MapAuthYOtpEndpoints();

app.Run();

public partial class Program;
