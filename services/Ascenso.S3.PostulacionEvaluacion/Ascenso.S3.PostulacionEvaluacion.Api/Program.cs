using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.TiposBase;
using MediatR;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});
builder.Services.AddProblemDetails();
builder.Services.AddPostulacionEvaluacionService(builder.Configuration);

var app = builder.Build();

if (args.Contains("--migrar", StringComparer.OrdinalIgnoreCase))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<PostulacionEvaluacionDbContext>();
    await db.Database.MigrateAsync();
    Console.WriteLine($"S3 migrado correctamente (schema '{PostulacionEvaluacionDbContext.Schema}').");
    return;
}

app.UseExceptionHandler(errorApp =>
{
    errorApp.Run(async context =>
    {
        var feature = context.Features.Get<IExceptionHandlerFeature>();
        var exception = feature?.Error;

        var (status, title, code, detail) = exception switch
        {
            ExcepcionDeDominio ex => MapearExcepcionDeDominio(ex),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Conflicto de concurrencia",
                "CONCURRENCIA_CONFLICTO",
                "El ciclo de postulación fue modificado simultáneamente por otro usuario. Recarga e intenta nuevamente."),
            BadHttpRequestException ex => (
                StatusCodes.Status400BadRequest,
                "Solicitud inválida",
                "SOLICITUD_INVALIDA",
                ex.Message),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Error interno del servidor",
                "ERROR_INTERNO",
                "Ocurrió un error inesperado.")
        };

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["code"] = code;
        problem.Extensions["correlationId"] = ResolverCorrelationId(context);

        await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
    });
});

app.MapGet("/health", () => Results.Ok(new { status = "Healthy", service = "Ascenso.S3.PostulacionEvaluacion" }));

// ── Ciclos de postulación (RF-02: HU-02.1 y HU-02.2) ──────────────────────────
app.MapPost("/api/v1/ciclos", async (
    HttpContext http,
    CrearCicloRequest body,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    var creado = await mediator.Send(
        new CrearCicloCommand(
            actor,
            body.ProgramaId,
            body.CodigoPeriodo ?? string.Empty,
            body.FechaApertura,
            body.FechaCierre,
            body.CupoNuevos,
            body.Criterios,
            body.Documentos),
        ct);

    return Results.Created($"/api/v1/ciclos/{creado.Id}", creado);
});

app.MapPut("/api/v1/ciclos/{cicloId:guid}", async (
    Guid cicloId,
    HttpContext http,
    ActualizarCicloRequest body,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    var actualizado = await mediator.Send(
        new ActualizarCicloCommand(
            actor,
            cicloId,
            body.FechaApertura,
            body.FechaCierre,
            body.CupoNuevos,
            body.Criterios,
            body.Documentos),
        ct);

    return Results.Ok(actualizado);
});

app.MapGet("/api/v1/ciclos", async (
    HttpContext http,
    Guid? programaId,
    string? codigoPeriodo,
    bool? soloPublicados,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    var lista = await mediator.Send(
        new ListarCiclosQuery(actor, programaId, codigoPeriodo, soloPublicados ?? false),
        ct);

    return Results.Ok(lista);
});

app.MapGet("/api/v1/ciclos/{cicloId:guid}", async (
    Guid cicloId,
    HttpContext http,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    var ciclo = await mediator.Send(new ObtenerCicloQuery(actor, cicloId), ct);
    return Results.Ok(ciclo);
});

app.MapPost("/api/v1/ciclos/{cicloId:guid}/publicar", async (
    Guid cicloId,
    HttpContext http,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    // Compatible con body vacío o con PublicarCicloCommand { fechaPublicacion } de contracts/openapi.yaml.
    if (http.Request.HasJsonContentType() && (http.Request.ContentLength is null || http.Request.ContentLength > 0))
    {
        try
        {
            _ = await JsonSerializer.DeserializeAsync<PublicarCicloRequest>(
                http.Request.Body,
                JsonOptionsWeb,
                ct);
        }
        catch (JsonException)
        {
            // Si el cuerpo está vacío o no trae JSON válido cuando ContentLength era nulo, se ignora.
        }
    }

    var correlationId = ResolverCorrelationId(http);
    var publicado = await mediator.Send(
        new PublicarCicloCommand(actor, cicloId, correlationId),
        ct);

    return Results.Ok(publicado);
});

app.MapGet("/api/v1/ciclos/{cicloId:guid}/ventana", async (
    Guid cicloId,
    Guid? universidadId,
    HttpContext http,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    var ventana = await mediator.Send(new EvaluarVentanaCicloQuery(actor, cicloId, universidadId), ct);
    return Results.Ok(ventana);
});

app.Run();

static IResult NoAutenticado(HttpContext http) =>
    Results.Problem(
        title: "No autenticado",
        detail: "Se requiere un usuario autenticado.",
        statusCode: StatusCodes.Status401Unauthorized,
        instance: http.Request.Path);

static Guid ResolverCorrelationId(HttpContext http)
{
    if (http.Request.Headers.TryGetValue("X-Correlation-Id", out var header)
        && Guid.TryParse(header.ToString(), out var parsed)
        && parsed != Guid.Empty)
    {
        return parsed;
    }

    return Guid.NewGuid();
}

static ActorActual? ResolverActor(HttpContext http)
{
    Guid? usuarioId = null;
    var sub = http.User.FindFirst("sub")?.Value;
    if (Guid.TryParse(sub, out var desdeClaim))
    {
        usuarioId = desdeClaim;
    }
    else if (http.Request.Headers.TryGetValue("X-Actor-Usuario-Id", out var headerId)
             && Guid.TryParse(headerId.ToString(), out var desdeHeader))
    {
        usuarioId = desdeHeader;
    }

    if (usuarioId is null)
    {
        return null;
    }

    var rol = http.User.FindFirst(ClaimTypes.Role)?.Value
              ?? http.User.FindFirst("role")?.Value
              ?? (http.Request.Headers.TryGetValue("X-Actor-Rol", out var headerRol)
                  ? headerRol.ToString()
                  : string.Empty);

    List<Guid>? programasAsignados = null;
    if (http.Request.Headers.TryGetValue("X-Actor-Programas", out var headerProgramas)
        && !string.IsNullOrWhiteSpace(headerProgramas.ToString()))
    {
        programasAsignados = headerProgramas.ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => Guid.TryParse(s, out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .ToList();
    }

    return new ActorActual(usuarioId.Value, rol, programasAsignados);
}

static (int Status, string Title, string Code, string Detail) MapearExcepcionDeDominio(ExcepcionDeDominio ex) =>
    ex.Codigo switch
    {
        "NO_AUTENTICADO"
            => (StatusCodes.Status401Unauthorized, "No autenticado", ex.Codigo, ex.Message),
        "ACCESO_DENEGADO_CICLOS"
            => (StatusCodes.Status403Forbidden, "Acceso denegado", ex.Codigo, ex.Message),
        "CICLO_NO_ENCONTRADO" or "PERIODO_NO_ENCONTRADO" or "PROGRAMA_NO_ENCONTRADO"
            => (StatusCodes.Status404NotFound, "Recurso no encontrado", ex.Codigo, ex.Message),
        "CICLO_YA_PUBLICADO"
            => (StatusCodes.Status409Conflict, "Conflicto de negocio", ex.Codigo, ex.Message),
        ConsultorCatalogoS2Http.CodigoServicioNoDisponible
            => (StatusCodes.Status503ServiceUnavailable, "Servicio de catálogo no disponible", ex.Codigo, ex.Message),
        _ => (StatusCodes.Status400BadRequest, "Regla de negocio incumplida", ex.Codigo, ex.Message)
    };

public sealed record CrearCicloRequest(
    Guid ProgramaId,
    string? CodigoPeriodo,
    DateOnly FechaApertura,
    DateOnly FechaCierre,
    int? CupoNuevos,
    IReadOnlyList<CriterioElegibilidadDto>? Criterios = null,
    IReadOnlyList<DocumentoRequeridoDto>? Documentos = null);

public sealed record ActualizarCicloRequest(
    DateOnly? FechaApertura = null,
    DateOnly? FechaCierre = null,
    int? CupoNuevos = null,
    IReadOnlyList<CriterioElegibilidadDto>? Criterios = null,
    IReadOnlyList<DocumentoRequeridoDto>? Documentos = null);

public sealed record PublicarCicloRequest(DateTimeOffset? FechaPublicacion = null);

public partial class Program
{
    private static readonly JsonSerializerOptions JsonOptionsWeb = new(JsonSerializerDefaults.Web);
}
