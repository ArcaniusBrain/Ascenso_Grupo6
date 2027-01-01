using System.Text.Json.Serialization;
using Ascenso.S6.ComunicacionesReporteria.Api.Endpoints;
using Ascenso.S6.ComunicacionesReporteria.Api.Hubs;
using Ascenso.S6.ComunicacionesReporteria.Api.Workers;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.TareasProgramadas;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddProblemDetails();
builder.Services.AgregarPanel(builder.Configuration);
builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
    {
        options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddComunicacionesReporteriaService(builder.Configuration);
builder.Services.AddScoped<INotificadorTiempoRealConsultas, NotificadorTiempoRealSignalR>();
builder.Services.AddHostedService<ProcesadorReportesImpactoWorker>();
builder.Services.AddHostedService<ProcesadorReportesInstitucionalesWorker>();
builder.Services.AddHostedService<ProcesadorExportacionesFinancierasWorker>();
builder.Services.AddHostedService<ProcesadorExportacionesAuditoriaWorker>();

var app = builder.Build();

if (args.Contains("--migrar", StringComparer.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
    await db.Database.MigrateAsync();
    if (db.Database.IsNpgsql())
    {
        var cadenaConexion = db.Database.GetConnectionString();
        if (!string.IsNullOrWhiteSpace(cadenaConexion))
        {
            TareasProgramadasS6.InstalarAlmacenamiento(cadenaConexion);
        }
    }
    Console.WriteLine($"S6 migrado correctamente (schema '{ComunicacionesDbContext.Schema}').");
    return;
}

app.UsarManejadorExcepcionesComunicaciones();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", service = "Ascenso.S6.ComunicacionesReporteria" }));
app.MapReportesImpactoEndpoints();
app.MapLineaTiempoYInstitucionalEndpoints();
app.MapEstadoFinancieroYAuditoriaEndpoints();
app.MapNotificacionesEndpoints();
app.MapIndicadores();
app.MapConsultasEndpoints();
app.MapHub<NotificacionesHub>("/hubs/comunicaciones");

app.Run();

public partial class Program;
