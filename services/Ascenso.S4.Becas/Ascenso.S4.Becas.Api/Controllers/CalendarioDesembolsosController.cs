using System.Security.Claims;
using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.Puertos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Definición, edición y consulta del calendario de desembolsos por becario (RF-19, HU-19.1, sin OTP).
/// </summary>
[ApiController]
[Route("api/v1/becas/{becaId:guid}/calendario-desembolsos")]
public sealed class CalendarioDesembolsosController(ISender sender) : ControllerBase
{
    public sealed record DefinirCalendarioDesembolsosRequest(
        string CodigoPeriodo,
        int? VersionEsperada,
        IReadOnlyList<EntradaDesembolsoDto> Desembolsos);

    [HttpGet]
    [ProducesResponseType(typeof(CalendarioDesembolsosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar(Guid becaId, CancellationToken ct)
    {
        var resultado = await sender.Send(new ConsultarCalendarioDesembolsosQuery(ResolverActor(), becaId), ct);
        Response.Headers.ETag = $"\"{resultado.Version}\"";
        return Ok(resultado);
    }

    [HttpPut]
    [ProducesResponseType(typeof(CalendarioDesembolsosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Definir(
        Guid becaId,
        [FromBody] DefinirCalendarioDesembolsosRequest request,
        CancellationToken ct)
    {
        var versionEsperada = request.VersionEsperada ?? ResolverIfMatch();
        var resultado = await sender.Send(
            new DefinirCalendarioDesembolsosCommand(
                ResolverActor(),
                becaId,
                request.CodigoPeriodo,
                versionEsperada,
                request.Desembolsos),
            ct);

        Response.Headers.ETag = $"\"{resultado.Version}\"";
        return Ok(resultado);
    }

    private int? ResolverIfMatch()
    {
        var raw = Cabecera("If-Match");
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var limpio = raw.Trim();
        if (limpio.StartsWith("W/", StringComparison.OrdinalIgnoreCase))
        {
            limpio = limpio[2..].Trim();
        }

        limpio = limpio.Trim('"');
        return int.TryParse(limpio, out var version) ? version : null;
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

    private string? Cabecera(string nombre) =>
        Request.Headers.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor.ToString())
            ? valor.ToString()
            : null;
}
