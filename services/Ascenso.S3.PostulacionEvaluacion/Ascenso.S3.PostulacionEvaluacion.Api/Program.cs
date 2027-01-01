using Ascenso.SharedKernel.Seguridad;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.S3.PostulacionEvaluacion.Api.Endpoints;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulantes;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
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
builder.Services.AddPostulacionEvaluacionService(builder.Configuration);

builder.Services.AddScoped<Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites.IDirectorioComite, DirectorioComite>();
var app = builder.Build();
app.UseAuthentication();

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
                "El recurso fue modificado simultáneamente por otro usuario. Recarga e intenta nuevamente."),
            DbUpdateException ex when ComiteRepository.EsDuplicado(ex) => (
                409, "Conflicto", "COMITE_EXISTENTE", "El programa ya tiene comité evaluador."),
            DbUpdateException ex when PostulanteRepository.EsViolacionUnicidadCedula(ex) => (
                StatusCodes.Status409Conflict,
                "Conflicto de negocio",
                PostulanteRepository.CodigoCedulaDuplicada,
                PostulanteRepository.MensajeCedulaDuplicada),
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

// La identidad de expedientes debe proceder de la misma sesión que la asignación.
app.Use(async (http, next) =>
{
    if (http.Request.Path.StartsWithSegments("/api/v1/postulaciones"))
    {
        var actor = await ComitesEndpoints.ActorAsync(http, expediente: true);
        if (actor is null)
        {
            http.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        http.Items[typeof(ActorActual)] = actor;
        http.Request.Headers["X-Actor-Usuario-Id"] = actor.UsuarioId.ToString();
        http.Request.Headers["X-Actor-Rol"] = actor.Rol;
        http.Request.Headers["X-Actor-Programas"] = string.Join(",", actor.ProgramasAsignados ?? []);
    }
    await next();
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

app.MapGet("/api/v1/ciclos/{cicloId:guid}/retiros", async (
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

    var retiros = await mediator.Send(new ListarRetirosPorCicloQuery(actor, cicloId), ct);
    return Results.Ok(retiros);
});

// ── Perfil del postulante (RF-01: HU-01.1, ADR-30) ────────────────────────────
app.MapGet("/api/v1/postulantes/mi-perfil", async (
    HttpContext http,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    var perfil = await mediator.Send(new ObtenerMiPerfilQuery(actor), ct);
    if (string.Equals(perfil.EstadoRegistro, "COMPLETANDO_REGISTRO", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Accepted("/api/v1/postulantes/mi-perfil", perfil);
    }

    return Results.Ok(perfil);
});

app.MapPut("/api/v1/postulantes/mi-perfil", async (
    HttpContext http,
    ActualizarMiPerfilRequest body,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    var perfil = await mediator.Send(
        new ActualizarMiPerfilCommand(
            actor,
            body.Cedula,
            body.Correo,
            body.Telefono,
            body.UniversidadId,
            body.Condicion,
            body.Carrera,
            body.PeriodoActual,
            body.IngresoFamiliar,
            body.MonedaIngreso,
            body.ComposicionFamiliar),
        ct);

    return Results.Ok(perfil);
});

// ── Postulaciones y retiro voluntario (RF-01, RF-05: HU-01.1, HU-01.2, HU-05.1)
app.MapPost("/api/v1/postulaciones", async (
    HttpContext http,
    CrearPostulacionRequest body,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    var correlationId = ResolverCorrelationId(http);
    var creada = await mediator.Send(
        new CrearPostulacionCommand(actor, body.CicloId, correlationId),
        ct);

    return Results.Created($"/api/v1/postulaciones/{creada.Id}", creada);
});

app.MapGet("/api/v1/postulaciones", async (
    HttpContext http,
    Guid? cicloId,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    var lista = await mediator.Send(new ObtenerMisPostulacionesQuery(actor, cicloId), ct);
    return Results.Ok(lista);
});

app.MapGet("/api/v1/postulaciones/{postulacionId:guid}", async (
    Guid postulacionId,
    HttpContext http,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    var correlationId = ResolverCorrelationId(http);
    var detalle = await mediator.Send(
        new ObtenerPostulacionDetalleQuery(actor, postulacionId, correlationId),
        ct);

    return Results.Ok(detalle);
});

app.MapPost("/api/v1/postulaciones/{postulacionId:guid}/retirar", async (
    Guid postulacionId,
    HttpContext http,
    RetirarPostulacionRequest body,
    IMediator mediator,
    CancellationToken ct) =>
{
    var actor = ResolverActor(http);
    if (actor is null)
    {
        return NoAutenticado(http);
    }

    var correlationId = ResolverCorrelationId(http);
    var resultado = await mediator.Send(
        new RetirarPostulacionCommand(
            actor,
            postulacionId,
            body.Confirmado,
            body.Justificacion,
            correlationId),
        ct);

    return Results.Ok(resultado);
});

app.MapComites(ResolverCorrelationId);
app.MapAsignaciones(ResolverCorrelationId);
app.MapPuntuaciones(ResolverCorrelationId);
app.MapSeleccion(ResolverCorrelationId);
app.MapDocumentosYElegibilidadEndpoints(ResolverActor, ResolverCorrelationId, NoAutenticado);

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
    if (http.Items[typeof(ActorActual)] is ActorActual verificado) return verificado;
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
        var c when c.StartsWith("ACCESO_DENEGADO", StringComparison.Ordinal)
            => (StatusCodes.Status403Forbidden, "Acceso denegado", ex.Codigo, ex.Message),
        var c when c.Contains("_NO_ENCONTRAD", StringComparison.Ordinal)
            => (StatusCodes.Status404NotFound, "Recurso no encontrado", ex.Codigo, ex.Message),
        "FONDOS_NO_DISPONIBLES" or "CALENDARIO_NO_DISPONIBLE" => (503, "S2 no disponible", ex.Codigo, ex.Message),
        "SELECCION_CONFLICTO" => (409, "Conflicto de selección", ex.Codigo, ex.Message),
        "RUBRICA_NO_DISPONIBLE" => (503, "Rúbrica no disponible", ex.Codigo, ex.Message),
        "EVALUACION_CONFLICTO" or "CICLO_YA_PUBLICADO"
            or "POSTULACION_DUPLICADA_CICLO"
            or "COMITE_EXISTENTE"
            or "CONFLICTO_DUPLICADO"
            or "ASIGNACION_DESACTUALIZADA"
            or "ESTADO_ASIGNACION_INVALIDO"
            or "RETIRO_NO_PERMITIDO"
            or "CEDULA_DUPLICADA"
            or "ESTADO_NO_PERMITE_CARGA_DOCUMENTO"
            or "ESTADO_NO_PERMITE_RECHAZO_DOCUMENTO"
            or "DOCUMENTO_YA_CARGADO"
            or "DOCUMENTO_NO_RECHAZABLE"
            or "DOCUMENTO_SIN_ARCHIVO"
            or "RESUBIDA_DOCUMENTO_VENCIDA"
            or "POSTULACION_INCOMPLETA"
            or "TRANSICION_POSTULACION_INVALIDA"
            or "ANULACION_NO_ELEGIBLE_NO_PERMITIDA"
            => (StatusCodes.Status409Conflict, "Conflicto de negocio", ex.Codigo, ex.Message),
        var c when c.StartsWith("DOBLE_BENEFICIO_", StringComparison.Ordinal)
            => (StatusCodes.Status409Conflict, "Conflicto de doble beneficio", ex.Codigo, ex.Message),
        "ERROR_ALMACENAMIENTO_DOCUMENTO"
            => (StatusCodes.Status503ServiceUnavailable, "Servicio de almacenamiento no disponible", ex.Codigo, ex.Message),
        ConsultorCatalogoS2Http.CodigoServicioNoDisponible
            => (StatusCodes.Status503ServiceUnavailable, "Servicio de catálogo no disponible", ex.Codigo, ex.Message),
        ConsultaBeneficiosPersonaHttp.CodigoServicioNoDisponible
            => (StatusCodes.Status503ServiceUnavailable, "Servicio de beneficios no disponible", ex.Codigo, ex.Message),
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

public sealed record ActualizarMiPerfilRequest(
    string? Cedula = null,
    string? Correo = null,
    string? Telefono = null,
    Guid? UniversidadId = null,
    CondicionMatricula? Condicion = null,
    string? Carrera = null,
    string? PeriodoActual = null,
    decimal? IngresoFamiliar = null,
    string? MonedaIngreso = null,
    int? ComposicionFamiliar = null);

public sealed record CrearPostulacionRequest(
    Guid CicloId,
    IReadOnlyList<string>? Documentos = null);

public sealed record RetirarPostulacionRequest(
    bool Confirmado = false,
    string? Justificacion = null);

public partial class Program
{
    private static readonly JsonSerializerOptions JsonOptionsWeb = new(JsonSerializerDefaults.Web);
}
