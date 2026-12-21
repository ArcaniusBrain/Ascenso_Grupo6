using System.Security.Claims;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Ciclo de vida de la beca: suspensión y reanudación (RF-21, HU-21.1, HU-21.2). Las reglas viven en el dominio;
/// los errores de negocio se traducen a application/problem+json en Program.cs con el mensaje literal de la HU.
/// </summary>
[ApiController]
[Route("api/v1/becas/{becaId:guid}")]
public sealed class GestionBecaController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Resumen de la beca (HU-17.2, HU-18.1, HU-21.1): titular por cédula (rol BECARIO o POSTULANTE), coordinador del
    /// programa, Dirección y Finanzas. Para cualquier otra persona responde 404, igual que una beca inexistente.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ResumenBecaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resumen(Guid becaId, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarResumenBecaQuery(ActorHttpHelper.Resolver(Request, User), becaId), ct));

    [HttpPost("suspender")]
    [ProducesResponseType(typeof(OperacionBecaConfirmada), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Suspender(Guid becaId, [FromBody] SuspensionRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new SuspenderBecaCommand(
                ResolverActor(),
                becaId,
                body.Motivo,
                body.AccionRequerida,
                body.FechaRevision,
                body.Indefinida,
                ResolverCorrelationId()),
            ct);

        return Ok(resultado);
    }

    [HttpPost("reanudar")]
    [ProducesResponseType(typeof(OperacionBecaConfirmada), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Reanudar(Guid becaId, [FromBody] ReanudacionRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new ReanudarBecaCommand(ResolverActor(), becaId, body.Justificacion, ResolverCorrelationId()),
            ct);

        return Ok(resultado);
    }

    /// <summary>
    /// Validación previa de la revocación, sin código (HU-22.1 E4 y E7): la interfaz solo pide el desafío a S1
    /// (<c>POST /api/v1/otp/challenges</c>, operación REVOCAR_BECA) cuando esta ruta responde 204.
    /// </summary>
    [HttpPost("revocacion/validar")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> ValidarRevocacion(Guid becaId, [FromBody] RevocacionValidacionRequest body, CancellationToken ct)
    {
        await sender.Send(new ValidarRevocacionBecaQuery(ResolverActor(), becaId, body.Motivo, body.IncumplimientoGrave), ct);
        return NoContent();
    }

    /// <summary>Revocar la beca con motivo, incumplimiento grave y código de un solo uso (HU-22.1, HU-22.2).</summary>
    [HttpPost("revocar")]
    [ProducesResponseType(typeof(OperacionBecaConfirmada), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Revocar(Guid becaId, [FromBody] RevocacionRequest body, CancellationToken ct)
    {
        var resultado = await sender.Send(
            new RevocarBecaCommand(
                ResolverActor(),
                becaId,
                body.Justificacion,
                body.IncumplimientoGrave,
                body.Otp?.ChallengeId ?? Guid.Empty,
                body.Otp?.Codigo,
                body.OperationId),
            ct);

        return Ok(resultado);
    }

    [HttpGet("acciones")]
    [ProducesResponseType(typeof(AccionesBecaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Acciones(Guid becaId, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarAccionesBecaQuery(ResolverActor(), becaId), ct));

    [HttpGet("suspension")]
    [ProducesResponseType(typeof(SuspensionVigenteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SuspensionVigente(Guid becaId, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarSuspensionVigenteQuery(ResolverActor(), becaId), ct));

    /// <summary>
    /// Bandeja de suspensiones del coordinador (HU-21.3 paso 6): suspensiones vigentes (no pausas) de sus programas, con
    /// la marca de revisión alcanzada en UTC-4. Ruta absoluta porque queda fuera de <c>{becaId:guid}</c>.
    /// </summary>
    [HttpGet("/api/v1/becas/suspensiones/vigentes")]
    [ProducesResponseType(typeof(IReadOnlyList<SuspensionVigenteProgramaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SuspensionesVigentes(CancellationToken ct) =>
        Ok(await sender.Send(new ListarSuspensionesVigentesQuery(ResolverActor()), ct));

    /// <summary>
    /// Actor desde los claims (Keycloak) o, detrás de YARP sin JWT, desde las cabeceras X-Actor-*
    /// (mismo criterio que HistorialBecasController y S3).
    /// </summary>
    private ActorActual? ResolverActor()
    {
        var usuario = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier) ?? Cabecera("X-Actor-Usuario-Id");
        if (!Guid.TryParse(usuario, out var usuarioId) || usuarioId == Guid.Empty)
        {
            return null;
        }

        var rol = User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role") ?? Cabecera("X-Actor-Rol") ?? string.Empty;
        var cedula = User.FindFirstValue("cedula") ?? Cabecera("X-Actor-Cedula");
        var programas = (User.FindFirstValue("programas") ?? Cabecera("X-Actor-Programas") ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(valor => Guid.TryParse(valor, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .ToList();

        return new ActorActual(usuarioId, rol, programas, cedula);
    }

    private Guid? ResolverCorrelationId() =>
        Guid.TryParse(Cabecera("X-Correlation-Id"), out var id) && id != Guid.Empty ? id : null;

    private string? Cabecera(string nombre) =>
        Request.Headers.TryGetValue(nombre, out var valor) && !string.IsNullOrWhiteSpace(valor.ToString())
            ? valor.ToString()
            : null;
}

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/suspender</c> (HU-21.1).</summary>
public sealed record SuspensionRequest(
    string? Motivo,
    string? AccionRequerida,
    DateOnly? FechaRevision,
    bool Indefinida = false);

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/reanudar</c> (HU-21.2).</summary>
public sealed record ReanudacionRequest(string? Justificacion);

/// <summary>Cuerpo de <c>POST /api/v1/becas/{becaId}/revocacion/validar</c> (HU-22.1).</summary>
public sealed record RevocacionValidacionRequest(string? Motivo, bool IncumplimientoGrave = false);

/// <summary>Código de un solo uso de la operación (<c>OtpDeOperacion</c> en contracts/openapi.yaml).</summary>
public sealed record OtpDeOperacionRequest(Guid ChallengeId, string? Codigo);

/// <summary>
/// Cuerpo de <c>POST /api/v1/becas/{becaId}/revocar</c> (<c>RevocacionRequest</c>): <c>justificacion</c> es el motivo
/// de la revocación (HU-22.1).
/// </summary>
public sealed record RevocacionRequest(
    string? Justificacion,
    Guid OperationId,
    OtpDeOperacionRequest? Otp,
    bool IncumplimientoGrave = false);
