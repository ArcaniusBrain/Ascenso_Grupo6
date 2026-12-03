using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Infrastructure.Seguridad;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Frontera privada S2 -> S4 para conciliación segura de reservas sin vincular (ADR-26, contracts/openapi-interno.yaml).
/// NO debe exponerse en el Gateway YARP; exige token client_credentials con scope <c>ofertas.consultar-vinculo</c>.
/// </summary>
[ApiController]
[Route("internal/v1/reservas/{reservaId:guid}")]
public sealed class ReservasInternasController(
    ISender sender,
    ValidadorScopeInternoS4 validador) : ControllerBase
{
    [HttpGet("vinculo")]
    [ProducesResponseType(typeof(EstadoVinculoReservaResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ConsultarVinculo(Guid reservaId, CancellationToken ct)
    {
        var auth = validador.ValidarAuthorizationHeader(
            Request.Headers.Authorization,
            ValidadorScopeInternoS4.ScopeConsultarVinculo);

        if (auth.Estado == EstadoAutorizacionInternaS4.NoAutenticado)
        {
            return CrearProblema(StatusCodes.Status401Unauthorized, "No autenticado", auth.Motivo);
        }

        if (auth.Estado == EstadoAutorizacionInternaS4.Prohibido)
        {
            return CrearProblema(StatusCodes.Status403Forbidden, "Acceso denegado", auth.Motivo);
        }

        var estado = await sender.Send(new ConsultarVinculoReservaQuery(reservaId), ct);

        return Ok(new EstadoVinculoReservaResponse(
            estado.ReservaId,
            estado.ExisteVinculo,
            estado.TipoVinculo,
            estado.RecursoId,
            estado.ConsultadoEnUtc));
    }

    private ObjectResult CrearProblema(int status, string title, string? detail)
    {
        var problema = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = Request.Path
        };
        problema.Extensions["correlationId"] = Guid.NewGuid();
        return new ObjectResult(problema)
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" }
        };
    }
}

/// <summary>Respuesta privada <c>EstadoVinculoReservaResponse</c> de <c>contracts/openapi-interno.yaml</c>.</summary>
public sealed record EstadoVinculoReservaResponse(
    Guid ReservaId,
    bool ExisteVinculo,
    string TipoVinculo,
    Guid? RecursoId,
    DateTimeOffset ConsultadoEnUtc);
