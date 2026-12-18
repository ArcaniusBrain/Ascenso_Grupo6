using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.Consultas;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.EvaluacionesCumplimiento;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.ReportesAcademicos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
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

    /// <summary>
    /// Reporte junto a las condiciones de permanencia vigentes de su programa, y la evaluación si ya existe
    /// (RF-25, HU-25.1 paso 5). Solo el coordinador del programa; para los demás el reporte no existe (HU-25.1 E10).
    /// </summary>
    [HttpGet("{reporteId:guid}/evaluacion-cumplimiento")]
    [ProducesResponseType(typeof(ReporteParaEvaluarDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConsultarParaEvaluar([FromRoute] Guid reporteId, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarReporteParaEvaluarQuery(ResolutorActor.Resolver(this), reporteId), ct));

    /// <summary>
    /// El coordinador del programa registra si se cumple cada condición de permanencia (RF-25, HU-25.1 pasos 6–8).
    /// Una sola evaluación por reporte (409 en el segundo intento, HU-25.1 E8). No hay PUT, PATCH ni DELETE.
    /// </summary>
    [HttpPost("{reporteId:guid}/evaluacion-cumplimiento")]
    [ProducesResponseType(typeof(EvaluacionCumplimientoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegistrarEvaluacion(
        [FromRoute] Guid reporteId,
        [FromBody] EvaluacionCumplimientoRequest body,
        CancellationToken ct)
    {
        var marcas = (body.Resultados ?? []).Select(r => new MarcaCondicion(r.Condicion, r.Cumple)).ToList();
        var dto = await sender.Send(
            new RegistrarEvaluacionCumplimientoCommand(ResolutorActor.Resolver(this), reporteId, marcas, ResolutorActor.CorrelationId(this)),
            ct);

        return Created($"/api/v1/reportes-academicos/{reporteId}/evaluacion-cumplimiento", dto);
    }
}

/// <summary>Cuerpo de <c>POST /api/v1/reportes-academicos/{reporteId}/evaluacion-cumplimiento</c> (HU-25.1).</summary>
public sealed record EvaluacionCumplimientoRequest(IReadOnlyList<MarcaCondicionRequest>? Resultados);

/// <summary>Marca de una condición; <c>Cumple</c> nulo cuenta como sin marcar (HU-25.1 FA-3).</summary>
public sealed record MarcaCondicionRequest(string? Condicion, bool? Cumple);

/// <summary>Cuerpo de <c>POST /api/v1/reportes-academicos</c>. Los datos ausentes llegan nulos (HU-24.1 FA-1).</summary>
public sealed record ReporteAcademicoRequest(
    Guid BecaId,
    string? CodigoPeriodo,
    decimal? Promedio,
    int? MateriasAprobadas,
    int? MateriasReprobadas,
    string? EstadoMatricula);
