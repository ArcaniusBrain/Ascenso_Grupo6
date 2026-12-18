using Ascenso.S4.Becas.Application.CasosDeUso.Consecuencias;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Consecuencia por incumplimiento de permanencia (RF-25, HU-25.2) para el coordinador del programa. Las reglas viven
/// en el dominio; los errores de negocio se traducen a application/problem+json en Program.cs.
/// </summary>
[ApiController]
[Route("api/v1/becas")]
public sealed class ConsecuenciasPermanenciaController(ISender sender) : ControllerBase
{
    /// <summary>Casos "No cumple" sin consecuencia de los programas del coordinador (HU-25.2 paso 1).</summary>
    [HttpGet("consecuencias/pendientes")]
    [ProducesResponseType(typeof(IReadOnlyList<CasoPendienteConsecuenciaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Pendientes([FromQuery] Guid? programaId, CancellationToken ct) =>
        Ok(await sender.Send(new ListarCasosPendientesConsecuenciaQuery(ActorHttpHelper.Resolver(Request, User), programaId), ct));

    /// <summary>Condición incumplida, periodo y consecuencias disponibles de la política vigente (HU-25.2 E8).</summary>
    [HttpGet("{becaId:guid}/consecuencias/opciones")]
    [ProducesResponseType(typeof(OpcionesConsecuenciaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Opciones(Guid becaId, [FromQuery] Guid evaluacionCumplimientoId, CancellationToken ct) =>
        Ok(await sender.Send(
            new ConsultarOpcionesConsecuenciaQuery(ActorHttpHelper.Resolver(Request, User), becaId, evaluacionCumplimientoId),
            ct));

    /// <summary>
    /// Validación previa sin código (molde de <c>revocacion/validar</c>): la interfaz solo pide el desafío a S1
    /// (operación <c>APLICAR_CONSECUENCIA_REVOCATORIA</c>) cuando esta ruta responde 204.
    /// </summary>
    [HttpPost("{becaId:guid}/consecuencias/validar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Validar(Guid becaId, [FromBody] ValidacionConsecuenciaRequest body, CancellationToken ct)
    {
        await sender.Send(
            new ValidarConsecuenciaQuery(
                ActorHttpHelper.Resolver(Request, User),
                becaId,
                body.EvaluacionCumplimientoId,
                body.Consecuencia,
                body.SiguientePaso,
                body.Justificacion,
                body.FechaRevision),
            ct);

        return NoContent();
    }

    /// <summary>Aplicar la consecuencia (<c>AplicarConsecuenciaCommand</c>); el código solo se exige al revocar.</summary>
    [HttpPost("{becaId:guid}/consecuencias")]
    [ProducesResponseType(typeof(ConsecuenciaAplicadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Aplicar(Guid becaId, [FromBody] AplicarConsecuenciaRequest body, CancellationToken ct) =>
        Ok(await sender.Send(
            new AplicarConsecuenciaCommand(
                ActorHttpHelper.Resolver(Request, User),
                becaId,
                body.EvaluacionCumplimientoId,
                body.Consecuencia,
                body.SiguientePaso,
                body.Justificacion,
                body.FechaRevision,
                body.Otp?.ChallengeId ?? Guid.Empty,
                body.Otp?.Codigo,
                body.OperationId),
            ct));
}

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/consecuencias/validar</c> (HU-25.2).</summary>
public sealed record ValidacionConsecuenciaRequest(
    Guid EvaluacionCumplimientoId,
    string? Consecuencia,
    string? SiguientePaso,
    string? Justificacion,
    DateOnly? FechaRevision);

/// <summary>
/// Cuerpo de <c>POST /api/v1/becas/{becaId}/consecuencias</c> (<c>AplicarConsecuenciaCommand</c> en
/// contracts/openapi.yaml). <c>fechaRevision</c> nula en una suspensión la deja indefinida (HU-21.1).
/// </summary>
public sealed record AplicarConsecuenciaRequest(
    Guid EvaluacionCumplimientoId,
    string? Consecuencia,
    string? SiguientePaso,
    string? Justificacion,
    DateOnly? FechaRevision,
    OtpDeOperacionRequest? Otp,
    Guid OperationId);
