using System.Security.Claims;
using Ascenso.S4.Becas.Application.CasosDeUso.Compromiso;
using Ascenso.S4.Becas.Application.Puertos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Consulta y aceptación electrónica del compromiso de becario (RF-17, HU-17.2, sin OTP/2FA).
/// </summary>
[ApiController]
[Route("api/v1/becas/{becaId:guid}/compromiso")]
public sealed class CompromisoBecaController(ISender sender) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(EstadoCompromisoBecaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar(Guid becaId, CancellationToken ct)
    {
        var estado = await sender.Send(new ConsultarCompromisoBecaQuery(ResolverActor(), becaId), ct);
        return Ok(estado);
    }

    [HttpPost("firmar")]
    [ProducesResponseType(typeof(CompromisoFirmadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Firmar(Guid becaId, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new FirmarCompromisoBecaCommand(ResolverActor(), becaId, ResolverCorrelationId()),
            ct);

        return Ok(resultado);
    }

    private ActorActual? ResolverActor()
    {
        var usuario = User.FindFirstValue("sub")
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? Cabecera("X-Actor-Usuario-Id");

        if (!Guid.TryParse(usuario, out var usuarioId) || usuarioId == Guid.Empty)
        {
            return null;
        }

        var rol = User.FindFirstValue(ClaimTypes.Role)
            ?? User.FindFirstValue("role")
            ?? Cabecera("X-Actor-Rol")
            ?? string.Empty;
        var cedula = User.FindFirstValue("cedula") ?? Cabecera("X-Actor-Cedula");
        var programas = ResolverProgramasAsignados();

        return new ActorActual(usuarioId, rol, programas, cedula);
    }

    private IReadOnlyCollection<Guid>? ResolverProgramasAsignados()
    {
        var valor = User.FindFirstValue("programas") ?? Cabecera("X-Actor-Programas");
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        return valor
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(texto => Guid.TryParse(texto, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToArray();
    }

    private Guid? ResolverCorrelationId() =>
        Guid.TryParse(Cabecera("X-Correlation-Id"), out var id) && id != Guid.Empty ? id : null;

    private string? Cabecera(string nombre) =>
        Request.Headers.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor.ToString())
            ? valor.ToString()
            : null;
}
