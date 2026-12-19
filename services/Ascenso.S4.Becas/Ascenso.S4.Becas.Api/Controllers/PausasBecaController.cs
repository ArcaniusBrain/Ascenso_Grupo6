using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.CasosDeUso.Pausas;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Pausa de la beca (RF-27: HU-27.1, HU-27.2; design.md §9). Las reglas viven en el dominio; los errores de negocio se
/// traducen a application/problem+json en Program.cs con el mensaje literal de la HU. La información académica que
/// el coordinador revisa antes de reactivar la lee la interfaz desde S5 (<c>GET /api/v1/reportes-academicos</c>).
/// </summary>
[ApiController]
[Route("api/v1/becas")]
public sealed class PausasBecaController(ISender sender) : ControllerBase
{
    /// <summary>El becario titular solicita una pausa (HU-27.1).</summary>
    [HttpPost("{becaId:guid}/pausas")]
    [ProducesResponseType(typeof(SolicitudPausaRegistradaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Solicitar(Guid becaId, [FromBody] SolicitudPausaRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new SolicitarPausaCommand(
                Actor(),
                becaId,
                LeerMotivo(body.Motivo),
                body.DuracionMeses,
                body.Explicacion,
                ResolverCorrelationId()),
            ct);

        return StatusCode(StatusCodes.Status201Created, resultado);
    }

    /// <summary>Solicitudes y pausa vigente de la beca: becario titular o coordinador del programa.</summary>
    [HttpGet("{becaId:guid}/pausas")]
    [ProducesResponseType(typeof(PausasBecaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar(Guid becaId, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarPausasBecaQuery(Actor(), becaId), ct));

    /// <summary>Solicitudes de pausa pendientes de los programas del coordinador (HU-27.1 paso 6).</summary>
    [HttpGet("pausas/pendientes")]
    [ProducesResponseType(typeof(IReadOnlyList<SolicitudPausaPendienteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Pendientes(CancellationToken ct) =>
        Ok(await sender.Send(new ListarSolicitudesPausaPendientesQuery(Actor()), ct));

    /// <summary>Becas en pausa de los programas del coordinador: flujo de reactivación (HU-27.2 FA-3, FA-4).</summary>
    [HttpGet("pausas/vigentes")]
    [ProducesResponseType(typeof(IReadOnlyList<BecaEnPausaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Vigentes(CancellationToken ct) =>
        Ok(await sender.Send(new ListarBecasEnPausaQuery(Actor()), ct));

    /// <summary>El coordinador aprueba o rechaza la solicitud con justificación (HU-27.1).</summary>
    [HttpPost("{becaId:guid}/pausas/{solicitudId:guid}/resolver")]
    [ProducesResponseType(typeof(OperacionBecaConfirmada), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Resolver(
        Guid becaId,
        Guid solicitudId,
        [FromBody] ResolverSolicitudPausaRequest body,
        CancellationToken ct) =>
        Ok(await sender.Send(
            new ResolverSolicitudPausaCommand(
                Actor(),
                becaId,
                solicitudId,
                LeerDecision(body.Decision),
                body.Justificacion,
                ResolverCorrelationId()),
            ct));

    /// <summary>El coordinador registra la verificación académica y, si es favorable, reactiva la beca (HU-27.2).</summary>
    [HttpPost("{becaId:guid}/reactivar-tras-pausa")]
    [ProducesResponseType(typeof(OperacionBecaConfirmada), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reactivar(Guid becaId, [FromBody] ReactivarTrasPausaRequest body, CancellationToken ct) =>
        Ok(await sender.Send(
            new ReactivarTrasPausaCommand(
                Actor(),
                becaId,
                LeerVerificacion(body.Verificacion),
                body.Justificacion,
                ResolverCorrelationId()),
            ct));

    private ActorActual? Actor() => ActorHttpHelper.Resolver(Request, User);

    private Guid? ResolverCorrelationId() =>
        Request.Headers.TryGetValue("X-Correlation-Id", out var valor) && Guid.TryParse(valor.ToString(), out var id) && id != Guid.Empty
            ? id
            : null;

    /// <summary>Un motivo ausente o desconocido se trata como no seleccionado (HU-27.1 FA-5).</summary>
    private static MotivoPausa? LeerMotivo(string? motivo) => Normalizar(motivo) switch
    {
        "LICENCIA_MEDICA" => MotivoPausa.LicenciaMedica,
        "RETIRO_TEMPORAL" => MotivoPausa.RetiroTemporal,
        _ => null
    };

    private static DecisionSolicitudPausa? LeerDecision(string? decision) => Normalizar(decision) switch
    {
        "APROBAR" => DecisionSolicitudPausa.Aprobar,
        "RECHAZAR" => DecisionSolicitudPausa.Rechazar,
        _ => null
    };

    /// <summary>Sin resultado de verificación, la reactivación no procede (HU-27.2 FA-1).</summary>
    private static ResultadoVerificacionAcademica? LeerVerificacion(string? verificacion) => Normalizar(verificacion) switch
    {
        "FAVORABLE" => ResultadoVerificacionAcademica.Favorable,
        "NO_FAVORABLE" => ResultadoVerificacionAcademica.NoFavorable,
        _ => null
    };

    private static string Normalizar(string? valor) => (valor ?? string.Empty).Trim().ToUpperInvariant();
}

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/pausas</c> (HU-27.1): <c>LICENCIA_MEDICA</c> o <c>RETIRO_TEMPORAL</c>.</summary>
public sealed record SolicitudPausaRequest(string? Motivo, int DuracionMeses, string? Explicacion);

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/pausas/{solicitudId}/resolver</c>: <c>APROBAR</c> o <c>RECHAZAR</c>.</summary>
public sealed record ResolverSolicitudPausaRequest(string? Decision, string? Justificacion);

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/reactivar-tras-pausa</c>: <c>FAVORABLE</c> o <c>NO_FAVORABLE</c>.</summary>
public sealed record ReactivarTrasPausaRequest(string? Verificacion, string? Justificacion);
