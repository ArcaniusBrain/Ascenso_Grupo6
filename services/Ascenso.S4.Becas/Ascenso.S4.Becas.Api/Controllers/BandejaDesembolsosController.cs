using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using Ascenso.S4.Becas.Application.Puertos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Bandejas de solo lectura de Finanzas (Figma 10; HU-19.1 paso 1, HU-20.1 paso 1, HU-20.2;
/// mostrar-desembolsos-pagos D2): desembolsos por rango de fecha prevista y becas con su calendario de un periodo.
/// </summary>
[ApiController]
public sealed class BandejaDesembolsosController(ISender sender) : ControllerBase
{
    [HttpGet("api/v1/desembolsos")]
    [ProducesResponseType(typeof(IReadOnlyList<DesembolsoBandejaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListarDesembolsos(
        [FromQuery] DateOnly? desde,
        [FromQuery] DateOnly? hasta,
        [FromQuery] Guid? programaId,
        [FromQuery] string? estado,
        CancellationToken ct)
    {
        var resultado = await sender.Send(
            new ListarDesembolsosFinanzasQuery(
                ActorHttpHelper.Resolver(Request, User),
                desde,
                hasta,
                programaId,
                estado),
            ct);
        return Ok(resultado);
    }

    [HttpGet("api/v1/becas/calendarios")]
    [ProducesResponseType(typeof(IReadOnlyList<CalendarioBecaResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListarCalendarios(
        [FromQuery] string? periodo,
        [FromQuery] Guid? programaId,
        [FromQuery] bool soloIncompletos,
        CancellationToken ct)
    {
        var resultado = await sender.Send(
            new ListarCalendariosFinanzasQuery(
                ActorHttpHelper.Resolver(Request, User),
                periodo,
                programaId,
                soloIncompletos),
            ct);
        return Ok(resultado);
    }
}
