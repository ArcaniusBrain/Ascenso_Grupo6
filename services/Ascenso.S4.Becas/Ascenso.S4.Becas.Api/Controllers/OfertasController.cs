using System.Security.Claims;
using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.S4.Becas.Application.Ofertas;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Aceptación y rechazo formal de ofertas de beca (RF-16, HU-16.1, HU-16.2).
/// Contratos alineados con <c>contracts/openapi.yaml</c>; no exige OTP ni 2FA.
/// </summary>
[ApiController]
[Route("api/v1/ofertas/{ofertaId:guid}")]
public sealed class OfertasController(ISender sender) : ControllerBase
{
    [HttpPost("aceptar")]
    [ProducesResponseType(typeof(OperacionOfertaConfirmada), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Aceptar(Guid ofertaId, [FromBody] AceptarOfertaRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new AceptarOfertaCommand(ResolverActor(), ofertaId, body.OperationId),
            ct);

        return Ok(new OperacionOfertaConfirmada(resultado.Id, resultado.Estado, resultado.CorrelationId, resultado.Version));
    }

    [HttpPost("rechazar")]
    [ProducesResponseType(typeof(OperacionOfertaConfirmada), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Rechazar(Guid ofertaId, [FromBody] RechazarOfertaRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new RechazarOfertaCommand(ResolverActor(), ofertaId, body.Justificacion, ResolverCorrelationId()),
            ct);

        return Ok(new OperacionOfertaConfirmada(resultado.Id, resultado.Estado, resultado.CorrelationId, resultado.Version));
    }

    private ActorActual? ResolverActor()
    {
        var usuario = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Cabecera("X-Actor-Usuario-Id");
        if (!Guid.TryParse(usuario, out var usuarioId) || usuarioId == Guid.Empty)
        {
            return null;
        }

        var rol = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? Cabecera("X-Actor-Rol") ?? string.Empty;
        var cedula = User.FindFirstValue("cedula") ?? Cabecera("X-Actor-Cedula");
        return new ActorActual(usuarioId, rol, null, cedula);
    }

    private Guid? ResolverCorrelationId() =>
        Guid.TryParse(Cabecera("X-Correlation-Id"), out var id) && id != Guid.Empty ? id : null;

    private string? Cabecera(string nombre) =>
        Request.Headers.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor.ToString())
            ? valor.ToString()
            : null;
}

/// <summary>Cuerpo de <c>POST /api/v1/ofertas/{ofertaId}/aceptar</c> (<c>AceptarOfertaCommand</c>).</summary>
public sealed record AceptarOfertaRequest(Guid OperationId);

/// <summary>Cuerpo de <c>POST /api/v1/ofertas/{ofertaId}/rechazar</c> (<c>JustificarCommand</c>).</summary>
public sealed record RechazarOfertaRequest(string? Justificacion);

/// <summary>Respuesta <c>OperacionConfirmada</c> de <c>contracts/openapi.yaml</c>.</summary>
public sealed record OperacionOfertaConfirmada(Guid Id, string Estado, Guid CorrelationId, int Version);
