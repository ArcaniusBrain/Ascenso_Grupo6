using System.Text.Json.Serialization;
using Ascenso.S2.CatalogoFondos.Api.Endpoints;
using Ascenso.S2.CatalogoFondos.Infrastructure;
using Ascenso.S2.CatalogoFondos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddProblemDetails();
builder.Services.AddCatalogoFondosService(builder.Configuration);

var app = builder.Build();

if (args.Contains("--migrar", StringComparer.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CatalogoFondosDbContext>();
    await db.Database.MigrateAsync();
    Console.WriteLine($"S2 migrado correctamente (schema '{CatalogoFondosDbContext.Schema}').");
    return;
}

app.UsarManejadorExcepcionesCatalogo();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", service = "Ascenso.S2.CatalogoFondos" }));
app.MapCalendarioEndpoints();
app.MapUniversidadesEndpoints();
app.MapProgramasEndpoints();
app.MapDonantesEndpoints();
app.MapPresupuestoEndpoints();

app.Run();

public partial class Program;
