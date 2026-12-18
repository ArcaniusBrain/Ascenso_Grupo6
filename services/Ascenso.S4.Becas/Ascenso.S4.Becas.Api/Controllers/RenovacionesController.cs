using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Renovación de becas (RF-26, HU-26.1): ventana de renovación por programa y periodo, consulta de la renovación de una
/// beca y solicitud del becario. Las reglas viven en el dominio; los errores de negocio se traducen a
/// application/problem+json en Program.cs con el mensaje literal de la HU.
/// </summary>
[ApiController]
[Route("api/v1/becas")]
public sealed class RenovacionesController(ISender sender) : ControllerBase
{
    /// <summary>Define la ventana de renovación de un programa para un periodo (HU-26.1 E1, E2, E10).</summary>
    [HttpPost("renovaciones/ventanas")]
    [ProducesResponseType(typeof(VentanaRenovacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> DefinirVentana([FromBody] DefinirVentanaRenovacionRequest body, CancellationToken ct)
    {
        try
        {
            var ventana = await sender.Send(
                new DefinirVentanaRenovacionCommand(
                    ActorHttpHelper.Resolver(Request, User),
                    body.ProgramaId,
                    body.CodigoPeriodo,
                    body.Apertura,
                    body.Cierre),
                ct);

            return StatusCode(StatusCodes.Status201Created, ventana);
        }
        catch (ExcepcionVentanaYaDefinida ex)
        {
            // HU-26.1 FA-2 / E10: se muestra la ventana ya definida en vez de crear otra.
            var problema = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflicto con el estado de la beca",
                Detail = ex.Message,
                Instance = Request.Path
            };
            problema.Extensions["code"] = ex.Codigo;
            problema.Extensions["ventanaExistente"] = ex.Existente;

            return new ObjectResult(problema)
            {
                StatusCode = StatusCodes.Status409Conflict,
                ContentTypes = { "application/problem+json" }
            };
        }
    }

    /// <summary>Consulta la ventana de un programa y periodo (HU-26.1 FA-2, E10).</summary>
    [HttpGet("renovaciones/ventanas")]
    [ProducesResponseType(typeof(VentanaRenovacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConsultarVentana([FromQuery] Guid programaId, [FromQuery] string? codigoPeriodo, CancellationToken ct) =>
        Ok(await sender.Send(
            new ConsultarVentanaRenovacionQuery(ActorHttpHelper.Resolver(Request, User), programaId, codigoPeriodo),
            ct));

    /// <summary>Renovación de una beca para su becario o su coordinador (HU-26.1 E3, E9).</summary>
    [HttpGet("{becaId:guid}/renovacion")]
    [ProducesResponseType(typeof(RenovacionBecaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConsultarRenovacion(Guid becaId, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarRenovacionBecaQuery(ActorHttpHelper.Resolver(Request, User), becaId), ct));

    /// <summary>
    /// El becario solicita la renovación de su beca (HU-26.1 E4–E11). El monto es el del último tramo; solo se reserva
    /// en S2 si el periodo excede la duración original de la beca (R31 + R32).
    /// </summary>
    [HttpPost("{becaId:guid}/renovaciones")]
    [ProducesResponseType(typeof(SolicitudRenovacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SolicitarRenovacion(Guid becaId, [FromBody] RenovarRequest body, CancellationToken ct)
    {
        var solicitud = await sender.Send(
            new SolicitarRenovacionCommand(ActorHttpHelper.Resolver(Request, User), becaId, body.CodigoPeriodo, body.OperationId),
            ct);

        return StatusCode(StatusCodes.Status201Created, solicitud);
    }

    /// <summary>Solicitudes de renovación de los programas del coordinador; por defecto, las pendientes (HU-26.2 paso 1).</summary>
    [HttpGet("renovaciones/solicitudes")]
    [ProducesResponseType(typeof(ListaSolicitudesRenovacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListarSolicitudes([FromQuery] Guid? programaId, [FromQuery] string? estado, CancellationToken ct) =>
        Ok(await sender.Send(new ListarSolicitudesRenovacionQuery(ActorHttpHelper.Resolver(Request, User), programaId, estado), ct));

    /// <summary>Una solicitud con la última evaluación de cumplimiento del becario (HU-26.2 pasos 1–2).</summary>
    [HttpGet("{becaId:guid}/renovaciones/{solicitudId:guid}")]
    [ProducesResponseType(typeof(SolicitudRenovacionDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConsultarSolicitud(Guid becaId, Guid solicitudId, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarSolicitudRenovacionQuery(ActorHttpHelper.Resolver(Request, User), becaId, solicitudId), ct));

    /// <summary>Aprueba la renovación: la beca pasa de Activa a Renovada (HU-26.2 E1, E2, E7, E8).</summary>
    [HttpPost("{becaId:guid}/renovaciones/{solicitudId:guid}/aprobar")]
    [ProducesResponseType(typeof(ResolucionRenovacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Aprobar(Guid becaId, Guid solicitudId, [FromBody] ResolverRenovacionRequest body, CancellationToken ct) =>
        Ok(await sender.Send(
            new AprobarRenovacionCommand(ActorHttpHelper.Resolver(Request, User), becaId, solicitudId, body.Justificacion, body.OperationId),
            ct));

    /// <summary>Rechaza la renovación: la beca sigue en su estado y se libera la reserva propia, si la hubo (HU-26.2 E13).</summary>
    [HttpPost("{becaId:guid}/renovaciones/{solicitudId:guid}/rechazar")]
    [ProducesResponseType(typeof(ResolucionRenovacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Rechazar(Guid becaId, Guid solicitudId, [FromBody] ResolverRenovacionRequest body, CancellationToken ct) =>
        Ok(await sender.Send(
            new RechazarRenovacionCommand(ActorHttpHelper.Resolver(Request, User), becaId, solicitudId, body.Justificacion, body.OperationId),
            ct));

    /// <summary>
    /// Becas del programa sin solicitud de renovación para el periodo de la ventana, con su estado y si tienen excepción
    /// (HU-26.2 paso 6, E6, E14).
    /// </summary>
    [HttpGet("renovaciones/ventanas/{ventanaId:guid}/becas-sin-solicitud")]
    [ProducesResponseType(typeof(BecasSinSolicitudDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> BecasSinSolicitud(Guid ventanaId, CancellationToken ct) =>
        Ok(await sender.Send(new ListarBecasSinSolicitudQuery(ActorHttpHelper.Resolver(Request, User), ventanaId), ct));

    /// <summary>Registra la excepción del programa para una beca Activa sin solicitud (HU-26.2 E5, E12).</summary>
    [HttpPost("{becaId:guid}/renovaciones/excepciones")]
    [ProducesResponseType(typeof(ExcepcionRenovacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegistrarExcepcion(Guid becaId, [FromBody] RegistrarExcepcionRenovacionRequest body, CancellationToken ct)
    {
        var excepcion = await sender.Send(
            new RegistrarExcepcionRenovacionCommand(
                ActorHttpHelper.Resolver(Request, User), becaId, body.CodigoPeriodo, body.Justificacion, body.OperationId),
            ct);

        return StatusCode(StatusCodes.Status201Created, excepcion);
    }
}

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/renovaciones/excepciones</c> (HU-26.2).</summary>
public sealed record RegistrarExcepcionRenovacionRequest(string? CodigoPeriodo, string? Justificacion, Guid OperationId);

/// <summary>Cuerpo de <c>POST .../renovaciones/{solicitudId}/aprobar</c> y <c>/rechazar</c> (HU-26.2).</summary>
public sealed record ResolverRenovacionRequest(string? Justificacion, Guid OperationId);

/// <summary>Cuerpo de <c>POST /api/v1/becas/renovaciones/ventanas</c> (HU-26.1).</summary>
public sealed record DefinirVentanaRenovacionRequest(Guid ProgramaId, string? CodigoPeriodo, DateOnly Apertura, DateOnly Cierre);

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/renovaciones</c> (<c>RenovarCommand</c> en contracts/openapi.yaml).</summary>
public sealed record RenovarRequest(string? CodigoPeriodo, Guid OperationId);
