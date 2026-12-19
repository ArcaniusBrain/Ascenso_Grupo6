using Ascenso.Messaging.Outbox;
using Ascenso.S5.SeguimientoAcademico.Api.Seguridad;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.ReportesAcademicos;
using Ascenso.S5.SeguimientoAcademico.Infrastructure;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddAuthorization();
builder.Services.AddAutenticacionUniversidadApi(builder.Configuration);
builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(RegistrarReporteAcademicoHandler).Assembly));

builder.Services.AddS5Infrastructure(builder.Configuration);

var app = builder.Build();

if (args.Contains("--migrar", StringComparer.OrdinalIgnoreCase))
{
    using var alcance = app.Services.CreateScope();
    var db = alcance.ServiceProvider.GetRequiredService<SeguimientoDbContext>();
    await db.Database.MigrateAsync();
    Console.WriteLine($"S5 migrado correctamente (schema '{SeguimientoDbContext.Schema}').");
    return;
}

// Referencias sin evento productor todavía (design.md §4): solo en desarrollo y con base configurada.
if (app.Environment.IsDevelopment())
{
    await SembrarReferenciasDesarrolloAsync(app);
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;

        var (status, title, code, detail) = error switch
        {
            ExcepcionPersistenciaDecision ex => (
                StatusCodes.Status500InternalServerError, "No se registró la decisión", ex.Codigo, ex.Message),
            ExcepcionDeDominio ex => MapearExcepcionDeDominio(ex),
            BadHttpRequestException ex => (
                StatusCodes.Status400BadRequest, "Solicitud inválida", "SOLICITUD_INVALIDA", ex.Message),
            _ => (
                StatusCodes.Status500InternalServerError, "Error interno del servidor", "ERROR_INTERNO", "Ocurrió un error inesperado.")
        };

        var problema = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problema.Extensions["code"] = code;

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(problema, options: null, contentType: "application/problem+json");
    });
});
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", service = "Ascenso.S5.SeguimientoAcademico" }));
app.MapControllers();

app.Run();

static async Task SembrarReferenciasDesarrolloAsync(WebApplication app)
{
    using var alcance = app.Services.CreateScope();
    var db = alcance.ServiceProvider.GetRequiredService<SeguimientoDbContext>();
    if (!db.Database.IsRelational() || string.IsNullOrWhiteSpace(db.Database.GetConnectionString()))
    {
        return;
    }

    try
    {
        var agregadas = await SembradorReferenciasDesarrollo.SembrarAsync(
            db,
            SembradorReferenciasDesarrollo.LeerOpciones(app.Configuration));
        app.Logger.LogInformation("S5: referencias de desarrollo sembradas ({Agregadas} filas nuevas).", agregadas);
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "S5: no se pudieron sembrar las referencias de desarrollo (¿falta --migrar?).");
    }
}

static (int Status, string Title, string Code, string Detail) MapearExcepcionDeDominio(ExcepcionDeDominio ex) =>
    ex.Codigo switch
    {
        "NO_AUTENTICADO"
            => (StatusCodes.Status401Unauthorized, "No autenticado", ex.Codigo, ex.Message),
        "LOTE_INVALIDO"
            => (StatusCodes.Status400BadRequest, "Solicitud inválida", ex.Codigo, ex.Message),
        "PROGRAMA_NO_ASIGNADO" or "ROL_NO_PERMITIDO" or "ENLACE_SIN_UNIVERSIDAD"
            or "UNIVERSIDAD_NO_AUTORIZADA" or "CONVENIO_SIN_INTERCAMBIO"
            => (StatusCodes.Status403Forbidden, "Acceso denegado", ex.Codigo, ex.Message),
        "BECA_NO_ENCONTRADA" or "PLAZO_NO_ENCONTRADO" or "REPORTE_NO_ENCONTRADO" or "LOTE_NO_ENCONTRADO"
            => (StatusCodes.Status404NotFound, "Recurso no encontrado", ex.Codigo, ex.Message),
        "PLAZO_YA_REGISTRADO" or "EVALUACION_YA_REGISTRADA" or "LOTE_REUTILIZADO" or "CODIGO_ESTUDIANTE_EN_USO"
            => (StatusCodes.Status409Conflict, "Conflicto", ex.Codigo, ex.Message),
        _ => (StatusCodes.Status422UnprocessableEntity, "Regla de negocio incumplida", ex.Codigo, ex.Message)
    };

public partial class Program;
