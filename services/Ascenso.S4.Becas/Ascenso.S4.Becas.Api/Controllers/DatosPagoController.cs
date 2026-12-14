using Ascenso.S4.Becas.Application.CasosDeUso.DatosPago;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Consulta enmascarada (con auditoría de lectura) y registro/modificación con OTP de los datos de pago del becario (HU-20.3).
/// </summary>
[ApiController]
[Route("api/v1/becas/{becaId:guid}/datos-pago")]
public sealed class DatosPagoController(ISender sender) : ControllerBase
{
    public sealed record DatosPagoRequest(
        string? Titular,
        string? CedulaTitular,
        string? Banco,
        string? TipoCuenta,
        string? NumeroCuenta,
        string? TelefonoPagoMovil,
        string? BancoPagoMovil,
        Guid OperationId,
        OtpDeOperacionRequest? Otp);

    [HttpGet]
    [ProducesResponseType(typeof(DatosPagoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar(Guid becaId, [FromQuery] string? motivo, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new ConsultarDatosPagoQuery(ActorHttpHelper.Resolver(Request, User), becaId, motivo),
            ct);

        return Ok(resultado);
    }

    [HttpPut]
    [ProducesResponseType(typeof(DatosPagoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Guardar(Guid becaId, [FromBody] DatosPagoRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new GuardarDatosPagoCommand(
                ActorHttpHelper.Resolver(Request, User),
                becaId,
                body.Titular,
                body.CedulaTitular,
                body.Banco,
                body.TipoCuenta,
                body.NumeroCuenta,
                body.TelefonoPagoMovil,
                body.BancoPagoMovil,
                body.Otp?.ChallengeId ?? Guid.Empty,
                body.Otp?.Codigo,
                body.OperationId),
            ct);

        return Ok(resultado);
    }
}
