using Ascenso.Gateway.Middleware;
using Ascenso.Gateway.Seguridad;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.Configure<SesionTokenGatewayOptions>(
    builder.Configuration.GetSection(SesionTokenGatewayOptions.SectionName));
builder.Services.AddSingleton<ValidadorJwtSesionGateway>();
builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

var app = builder.Build();

// 1. Trazabilidad X-Correlation-Id en todas las peticiones y respuestas.
app.UseMiddleware<CorrelationIdMiddleware>();

// 2. Bloqueo estricto de fronteras privadas (/internal/*) antes de cualquier enrutamiento (ADR-02, ADR-11).
app.UseMiddleware<FronteraPrivadaMiddleware>();

// 3. Verificación de firma JWT y saneamiento/reconstrucción confiable de X-Actor-* (H-8, ADR-09, ADR-11).
app.UseMiddleware<AutenticacionYSaneamientoMiddleware>();

app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    service = "Ascenso.Gateway"
}));

// 4. Proxy inverso YARP hacia S1..S6 (incluye soporte nativo de WebSockets para SignalR en /hubs/*, ADR-15).
app.MapReverseProxy();

app.Run();

public partial class Program;
