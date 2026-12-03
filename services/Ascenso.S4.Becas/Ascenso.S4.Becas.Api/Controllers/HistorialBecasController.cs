using System.Security.Claims;
using Ascenso.S4.Becas.Application.CasosDeUso.HistorialBecas;
using Ascenso.S4.Becas.Domain.Servicios;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

[ApiController]
[Route("api/v1/becas")]
public sealed class HistorialBecasController(ISender sender) : ControllerBase
{
    private readonly ISender _sender = sender;

    [HttpGet("historial")]
    [ProducesResponseType(typeof(HistorialBecasResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObtenerHistorial(
        [FromQuery] string? cedula,
        [FromQuery] Guid? programaId,
        [FromQuery] string? periodo,
        CancellationToken cancellationToken)
    {
        if (!IntentarResolverActor(out var rol, out var cedulaActor))
        {
            return Problem(
                title: "No autenticado",
                detail: "Se requiere autenticación válida para consultar el historial de becas.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var resultado = await _sender.Send(
            new ConsultarHistorialBecasQuery(rol, cedulaActor, cedula, programaId, periodo),
            cancellationToken);

        if (!resultado.Autorizado)
        {
            return Problem(
                title: "Acceso denegado",
                detail: resultado.Mensaje,
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (resultado.CriterioInvalido)
        {
            return Problem(
                title: "Criterio de consulta inválido",
                detail: resultado.Mensaje,
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (resultado.NoEncontrado)
        {
            return Problem(
                title: "Recurso no encontrado",
                detail: resultado.Mensaje,
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(new HistorialBecasResponse(resultado.Items, resultado.Mensaje));
    }

    private bool IntentarResolverActor(out RolHistorialBecas rol, out string? cedulaActor)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            rol = ResolverRol(User.FindFirstValue(ClaimTypes.Role) ?? User.FindFirstValue("role"));
            cedulaActor = User.FindFirstValue("cedula")
                ?? (Request.Headers.TryGetValue("X-Actor-Cedula", out var cedulaHeaderAutenticado)
                    ? cedulaHeaderAutenticado.ToString()
                    : null);
            return true;
        }

        if (Request.Headers.TryGetValue("X-Actor-Usuario-Id", out var usuarioIdHeader) &&
            !string.IsNullOrWhiteSpace(usuarioIdHeader.ToString()) &&
            Request.Headers.TryGetValue("X-Actor-Rol", out var rolHeader) &&
            !string.IsNullOrWhiteSpace(rolHeader.ToString()))
        {
            rol = ResolverRol(rolHeader.ToString());
            cedulaActor = Request.Headers.TryGetValue("X-Actor-Cedula", out var cedulaHeader)
                ? cedulaHeader.ToString()
                : null;
            return true;
        }

        rol = RolHistorialBecas.Otro;
        cedulaActor = null;
        return false;
    }

    private static RolHistorialBecas ResolverRol(string? rolValor)
    {
        return (rolValor ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "COORDINADOR" => RolHistorialBecas.Coordinador,
            "DIRECCION" => RolHistorialBecas.Direccion,
            "BECARIO" => RolHistorialBecas.Becario,
            "POSTULANTE" => RolHistorialBecas.Postulante,
            _ => RolHistorialBecas.Otro
        };
    }
}

public sealed record HistorialBecasResponse(
    IReadOnlyList<BecaHistorialItemDto> Items,
    string? Mensaje);
