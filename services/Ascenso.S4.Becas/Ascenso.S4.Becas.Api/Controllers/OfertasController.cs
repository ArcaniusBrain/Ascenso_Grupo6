using System.Security.Claims;
using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.Puertos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Emisión, consulta, aceptación y rechazo formal de ofertas de beca (RF-15, RF-16).
/// Contratos alineados con <c>contracts/openapi.yaml</c>; no exige OTP ni 2FA.
/// </summary>
[ApiController]
[Route("api/v1/ofertas")]
public sealed class OfertasController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(OfertaEmitidaRespuesta), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Emitir([FromBody] EmitirOfertaRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new EmitirOfertaCommand(ResolverActor(), body.PostulacionId, body.FechaLimite, body.OperationId),
            ct);

        return CreatedAtAction(
            nameof(Consultar),
            new { ofertaId = resultado.OfertaId },
            new OfertaEmitidaRespuesta(resultado.OfertaId, resultado.ReservaId, resultado.Estado));
    }

    /// <summary>Ofertas del titular («Mis ofertas», HU-15.1 flujo paso 8).</summary>
    [HttpGet("mias")]
    [ProducesResponseType(typeof(IReadOnlyList<OfertaPropiaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListarMias(CancellationToken ct)
    {
        var ofertas = await sender.Send(new ListarMisOfertasQuery(ResolverActor()), ct);
        return Ok(ofertas);
    }

    /// <summary>Postulaciones seleccionadas del programa con la situación de su oferta (bandeja del coordinador, HU-15.1).</summary>
    [HttpGet("candidatas")]
    [ProducesResponseType(typeof(IReadOnlyList<PostulacionCandidataDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListarCandidatas([FromQuery] Guid programaId, CancellationToken ct)
    {
        var candidatas = await sender.Send(new ListarPostulacionesCandidatasQuery(ResolverActor(), programaId), ct);
        return Ok(candidatas);
    }

    [HttpGet("{ofertaId:guid}")]
    [ProducesResponseType(typeof(DetalleOfertaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar(Guid ofertaId, CancellationToken ct)
    {
        var detalle = await sender.Send(new ConsultarOfertaQuery(ResolverActor(), ofertaId), ct);
        return Ok(detalle);
    }

    [HttpPost("{ofertaId:guid}/aceptar")]
    [ProducesResponseType(typeof(OfertaAceptadaRespuesta), StatusCodes.Status200OK)]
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

        // HU-16.1 Escenarios 1, 2 y 7: la beca creada (o la misma, en un reintento) y el siguiente paso.
        return Ok(new OfertaAceptadaRespuesta(
            resultado.Id,
            resultado.Estado,
            resultado.CorrelationId,
            resultado.Version,
            resultado.BecaId,
            resultado.EstadoBeca,
            resultado.SiguientePaso));
    }

    [HttpPost("{ofertaId:guid}/rechazar")]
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
        var programas = ResolverProgramasAsignados();
        return new ActorActual(usuarioId, rol, programas, cedula);
    }

    private IReadOnlyCollection<Guid>? ResolverProgramasAsignados()
    {
        var valor = Cabecera("X-Actor-Programas");
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        var ids = valor
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(texto => Guid.TryParse(texto, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToArray();

        return ids;
    }

    private Guid? ResolverCorrelationId() =>
        Guid.TryParse(Cabecera("X-Correlation-Id"), out var id) && id != Guid.Empty ? id : null;

    private string? Cabecera(string nombre) =>
        Request.Headers.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor.ToString())
            ? valor.ToString()
            : null;
}

/// <summary>Cuerpo de <c>POST /api/v1/ofertas</c> (<c>OfertaRequest</c> en contracts/openapi.yaml).</summary>
public sealed record EmitirOfertaRequest(Guid PostulacionId, DateOnly FechaLimite, Guid OperationId);

/// <summary>Respuesta <c>OfertaEmitidaRespuesta</c> de <c>contracts/openapi.yaml</c>.</summary>
public sealed record OfertaEmitidaRespuesta(Guid OfertaId, Guid ReservaId, string Estado);

/// <summary>Cuerpo de <c>POST /api/v1/ofertas/{ofertaId}/aceptar</c> (<c>AceptarOfertaCommand</c>).</summary>
public sealed record AceptarOfertaRequest(Guid OperationId);

/// <summary>Cuerpo de <c>POST /api/v1/ofertas/{ofertaId}/rechazar</c> (<c>JustificarCommand</c>).</summary>
public sealed record RechazarOfertaRequest(string? Justificacion);

/// <summary>
/// Respuesta de <c>POST /api/v1/ofertas/{ofertaId}/aceptar</c> (<c>OfertaAceptadaRespuesta</c> en contracts/openapi.yaml):
/// <c>OperacionConfirmada</c> más la beca creada, su estado y el siguiente paso («Firmar compromiso» o null).
/// </summary>
public sealed record OfertaAceptadaRespuesta(
    Guid Id,
    string Estado,
    Guid CorrelationId,
    int Version,
    Guid? BecaId,
    string? EstadoBeca,
    string? SiguientePaso);

/// <summary>Respuesta <c>OperacionConfirmada</c> de <c>contracts/openapi.yaml</c>.</summary>
public sealed record OperacionOfertaConfirmada(Guid Id, string Estado, Guid CorrelationId, int Version);
