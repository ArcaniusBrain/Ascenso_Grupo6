using Ascenso.S1.Identidad.Api.Endpoints;
using Ascenso.S1.Identidad.Infrastructure;
using Ascenso.S1.Identidad.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddIdentidadService(builder.Configuration);

var app = builder.Build();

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
