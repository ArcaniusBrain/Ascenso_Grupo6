using System.Security.Claims;
using Ascenso.S4.Becas.Application.GestionBeca;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Ciclo de vida de la beca: suspensión y reanudación (RF-21, HU-21.1, HU-21.2). Las reglas viven en el dominio;
/// los errores de negocio se traducen a application/problem+json en Program.cs con el mensaje literal de la HU.
/// </summary>
[ApiController]
[Route("api/v1/becas/{becaId:guid}")]
public sealed class GestionBecaController(ISender sender) : ControllerBase
{
    [HttpPost("suspender")]
    [ProducesResponseType(typeof(OperacionBecaConfirmada), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Suspender(Guid becaId, [FromBody] SuspensionRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new SuspenderBecaCommand(
                ResolverActor(),
                becaId,
                body.Motivo,
                body.AccionRequerida,
                body.FechaRevision,
                body.Indefinida,
                ResolverCorrelationId()),
            ct);

        return Ok(resultado);
    }

    [HttpPost("reanudar")]
    [ProducesResponseType(typeof(OperacionBecaConfirmada), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reanudar(Guid becaId, [FromBody] ReanudacionRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new ReanudarBecaCommand(ResolverActor(), becaId, body.Justificacion, ResolverCorrelationId()),
            ct);

        return Ok(resultado);
    }

    [HttpGet("acciones")]
    [ProducesResponseType(typeof(AccionesBecaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Acciones(Guid becaId, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarAccionesBecaQuery(ResolverActor(), becaId), ct));

    [HttpGet("suspension")]
    [ProducesResponseType(typeof(SuspensionVigenteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SuspensionVigente(Guid becaId, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarSuspensionVigenteQuery(ResolverActor(), becaId), ct));

    /// <summary>
    /// Actor desde los claims (Keycloak) o, detrás de YARP sin JWT, desde las cabeceras X-Actor-*
    /// (mismo criterio que HistorialBecasController y S3).
    /// </summary>
    private ActorActual? ResolverActor()
    {
        var usuario = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Cabecera("X-Actor-Usuario-Id");
        if (!Guid.TryParse(usuario, out var usuarioId) || usuarioId == Guid.Empty)
        {
            return null;
        }

        var rol = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? Cabecera("X-Actor-Rol") ?? string.Empty;
        var cedula = User.FindFirstValue("cedula") ?? Cabecera("X-Actor-Cedula");
        var programas = (User.FindFirstValue("programas") ?? Cabecera("X-Actor-Programas") ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(valor => Guid.TryParse(valor, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToList();

        return new ActorActual(usuarioId, rol, programas, cedula);
    }

    private Guid? ResolverCorrelationId() =>
        Guid.TryParse(Cabecera("X-Correlation-Id"), out var id) && id != Guid.Empty ? id : null;

    private string? Cabecera(string nombre) =>
        Request.Headers.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor.ToString())
            ? valor.ToString()
            : null;
}

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/suspender</c> (HU-21.1).</summary>
public sealed record SuspensionRequest(
    string? Motivo,
    string? AccionRequerida,
    DateOnly? FechaRevision,
    bool Indefinida = false);

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/reanudar</c> (HU-21.2).</summary>
public sealed record ReanudacionRequest(string? Justificacion);
