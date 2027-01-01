using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Infrastructure.Seguridad;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S4.Becas.Api.Controllers;

/// <summary>
/// Frontera privada S3 -> S4 para prevención de doble beneficio en postulaciones (HU-01.2, R39, ADR-02, ADR-26).
/// NO debe exponerse en el Gateway YARP; exige token client_credentials con scope <c>beneficios.consultar</c>.
/// </summary>
[ApiController]
[Route("internal/v1/beneficios-persona/{personaId:guid}")]
public sealed class BeneficiosInternosController(
    ISender sender,
    ValidadorScopeInternoS4 validador) : ControllerBase
{
    [HttpGet("vigentes")]
    [ProducesResponseType(typeof(BeneficiosVigentesPersonaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ConsultarVigentes(
        Guid personaId,
        [FromQuery] string? codigoPeriodo,
        CancellationToken ct)
    {
        var auth = validador.ValidarAuthorizationHeader(
            Request.Headers.Authorization,
            ValidadorScopeInternoS4.ScopeConsultarBeneficios);

        if (auth.Estado == EstadoAutorizacionInternaS4.NoAutenticado)
        {
            return CrearProblema(StatusCodes.Status401Unauthorized, "No autenticado", auth.Motivo);
        }

        if (auth.Estado == EstadoAutorizacionInternaS4.Prohibido)
        {
            return CrearProblema(StatusCodes.Status403Forbidden, "Acceso denegado", auth.Motivo);
        }

        var resultado = await sender.Send(
            new ConsultarBeneficiosVigentesPersonaQuery(personaId, codigoPeriodo),
            ct);

        return Ok(resultado);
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
