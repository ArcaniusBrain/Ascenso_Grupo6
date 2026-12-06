using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.Consultas;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.ReportesAcademicos;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S5.SeguimientoAcademico.Api.Controllers;

/// <summary>
/// Reportes académicos (HU-24.1, HU-24.2). Son append-only: esta API no ofrece PUT, PATCH ni DELETE
/// (HU-24.2 Escenario 5). El origen lo decide el rol del actor, no el cuerpo de la petición.
/// </summary>
[ApiController]
[Route("api/v1/reportes-academicos")]
public sealed class ReportesAcademicosController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(ReporteRegistradoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Registrar([FromBody] ReporteAcademicoRequest body, CancellationToken ct)
    {
        var dto = await sender.Send(
            new RegistrarReporteAcademicoCommand(
                ResolutorActor.Resolver(this),
                body.BecaId,
                body.CodigoPeriodo,
                body.Promedio,
                body.MateriasAprobadas,
                body.MateriasReprobadas,
                body.EstadoMatricula,
                ResolutorActor.CorrelationId(this)),
            ct);

        return Created($"/api/v1/reportes-academicos?becaId={dto.BecaId}", dto);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ReporteAcademicoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Listar([FromQuery] Guid becaId, CancellationToken ct) =>
        Ok(await sender.Send(new ListarReportesBecaQuery(ResolutorActor.Resolver(this), becaId), ct));
}

/// <summary>Cuerpo de <c>POST /api/v1/reportes-academicos</c>. Los datos ausentes llegan nulos (HU-24.1 FA-1).</summary>
public sealed record ReporteAcademicoRequest(
    Guid BecaId,
    string? CodigoPeriodo,
    decimal? Promedio,
    int? MateriasAprobadas,
    int? MateriasReprobadas,
    string? EstadoMatricula);
