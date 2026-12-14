using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Registro, confirmación con OTP, marcación de incidencias y resolución de desembolsos (RF-20: HU-20.1, HU-20.2).
/// </summary>
[ApiController]
public sealed class PagosDesembolsosController(ISender sender) : ControllerBase
{
    public sealed record RegistrarPagoRequest(
        DateOnly Fecha,
        decimal Monto,
        string? Moneda,
        string? Metodo,
        string? Destinatario,
        Guid? OperationId = null);

    public sealed record ConfirmarPagoRequest(
        Guid DesembolsoId,
        Guid? PagoId,
        Guid OperationId,
        OtpDeOperacionRequest? Otp);

    public sealed record MarcarIncidenciaDesembolsoRequest(
        string? Tipo,
        Guid OperationId);

    public sealed record ResolverDesembolsoRequest(
        string? DescripcionResolucion,
        DateOnly FechaNuevoPago,
        decimal? MontoNuevoPago,
        string? Moneda,
        string? MetodoNuevoPago,
        string? Destinatario,
        Guid OperationId,
        OtpDeOperacionRequest? Otp);

    [HttpPost("api/v1/becas/{becaId:guid}/desembolsos/{desembolsoId:guid}/pagos")]
    [ProducesResponseType(typeof(PagoRegistradoRespuesta), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegistrarPago(
        Guid becaId,
        Guid desembolsoId,
        [FromBody] RegistrarPagoRequest body,
        CancellationToken ct)
    {
        var resultado = await sender.Send(
            new RegistrarPagoCommand(
                ActorHttpHelper.Resolver(Request, User),
                becaId,
                desembolsoId,
                body.Fecha,
                body.Monto,
                body.Moneda,
                body.Metodo,
                body.Destinatario,
                body.OperationId),
            ct);

        return Created($"/api/v1/becas/{becaId:D}/calendario-desembolsos", resultado);
    }

    [HttpPost("api/v1/becas/{becaId:guid}/pagos")]
    [ProducesResponseType(typeof(PagoConfirmadoRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ConfirmarPago(
        Guid becaId,
        [FromBody] ConfirmarPagoRequest body,
        CancellationToken ct)
    {
        var resultado = await sender.Send(
            new ConfirmarPagoCommand(
                ActorHttpHelper.Resolver(Request, User),
                becaId,
                body.DesembolsoId,
                body.PagoId,
                body.Otp?.ChallengeId ?? Guid.Empty,
                body.Otp?.Codigo,
                body.OperationId),
            ct);

        return Ok(resultado);
    }

    [HttpPost("api/v1/desembolsos/{desembolsoId:guid}/marcar-incidencia")]
    [ProducesResponseType(typeof(IncidenciaRegistradaRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> MarcarIncidencia(
        Guid desembolsoId,
        [FromBody] MarcarIncidenciaDesembolsoRequest body,
        CancellationToken ct)
    {
        var resultado = await sender.Send(
            new MarcarIncidenciaDesembolsoCommand(
                ActorHttpHelper.Resolver(Request, User),
                desembolsoId,
                body.Tipo,
                body.OperationId),
            ct);

        return Ok(resultado);
    }

    [HttpPost("api/v1/desembolsos/{desembolsoId:guid}/resolver")]
    [ProducesResponseType(typeof(DesembolsoResueltoRespuesta), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Resolver(
        Guid desembolsoId,
        [FromBody] ResolverDesembolsoRequest body,
        CancellationToken ct)
    {
        var resultado = await sender.Send(
            new ResolverDesembolsoCommand(
                ActorHttpHelper.Resolver(Request, User),
                desembolsoId,
                body.DescripcionResolucion,
                body.FechaNuevoPago,
                body.MontoNuevoPago,
                body.Moneda,
                body.MetodoNuevoPago,
                body.Destinatario,
                body.Otp?.ChallengeId ?? Guid.Empty,
                body.Otp?.Codigo,
                body.OperationId),
            ct);

        return Ok(resultado);
    }
}
