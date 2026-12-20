using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.CodigosEstudiante;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.Consultas;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.EvaluacionesCumplimiento;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.PlazosReporte;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S5.SeguimientoAcademico.Api.Controllers;

/// <summary>
/// Plazos de entrega, periodos, becas ofrecidas y alertas de entrega tardía (RF-24, HU-24.1, HU-24.2).
/// Las reglas viven en el dominio; los errores se traducen a application/problem+json en Program.cs.
/// </summary>
[ApiController]
[Route("api/v1/seguimiento")]
public sealed class SeguimientoController(ISender sender) : ControllerBase
{
    /// <summary>El coordinador registra la fecha límite de reportes del programa para un periodo (HU-24.1 E7).</summary>
    [HttpPost("plazos-reporte")]
    [ProducesResponseType(typeof(PlazoReporteDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> RegistrarPlazo([FromBody] PlazoReporteRequest body, CancellationToken ct)
    {
        var dto = await sender.Send(
            new RegistrarPlazoReporteCommand(ResolutorActor.Resolver(this), body.ProgramaId, body.CodigoPeriodo, body.FechaLimite),
            ct);

        return Created(
            $"/api/v1/seguimiento/plazos-reporte?programaId={dto.ProgramaId}&codigoPeriodo={Uri.EscapeDataString(dto.CodigoPeriodo)}",
            dto);
    }

    [HttpGet("plazos-reporte")]
    [ProducesResponseType(typeof(PlazoReporteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ConsultarPlazo([FromQuery] Guid programaId, [FromQuery] string? codigoPeriodo, CancellationToken ct) =>
        Ok(await sender.Send(new ConsultarPlazoReporteQuery(ResolutorActor.Resolver(this), programaId, codigoPeriodo), ct));

    /// <summary>Periodos académicos registrados (HU-24.1 FA-3).</summary>
    [HttpGet("periodos")]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListarPeriodos(CancellationToken ct) =>
        Ok(await sender.Send(new ListarPeriodosQuery(ResolutorActor.Resolver(this)), ct));

    /// <summary>Becas del becario autenticado (HU-24.1 E4).</summary>
    [HttpGet("mis-becas")]
    [ProducesResponseType(typeof(IReadOnlyList<BecaSeguimientoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListarMisBecas(CancellationToken ct) =>
        Ok(await sender.Send(new ListarMisBecasQuery(ResolutorActor.Resolver(this)), ct));

    /// <summary>Becarios de la universidad del enlace (HU-24.2 E3).</summary>
    [HttpGet("universidad/becarios")]
    [ProducesResponseType(typeof(IReadOnlyList<BecaSeguimientoDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListarBecariosUniversidad(CancellationToken ct) =>
        Ok(await sender.Send(new ListarBecariosUniversidadQuery(ResolutorActor.Resolver(this)), ct));

    /// <summary>
    /// El enlace asigna o corrige el código de estudiante de un becario de su universidad, con el que se reconocen los
    /// reportes que llegan por API (HU-24.3).
    /// </summary>
    [HttpPut("universidad/becarios/{becaId:guid}/codigo-estudiante")]
    [ProducesResponseType(typeof(CodigoEstudianteDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> AsignarCodigoEstudiante(Guid becaId, [FromBody] CodigoEstudianteRequest body, CancellationToken ct) =>
        Ok(await sender.Send(
            new AsignarCodigoEstudianteCommand(ResolutorActor.Resolver(this), becaId, body.CodigoEstudiante),
            ct));

    /// <summary>
    /// Reportes por API con un estado de matrícula no reconocido: el coordinador ve los de sus programas y el enlace, los
    /// de su universidad (HU-24.3, ADR-29). Ambos pueden filtrar por programa; el coordinador, solo por uno suyo.
    /// </summary>
    [HttpGet("alertas-matricula-no-reconocida")]
    [ProducesResponseType(typeof(IReadOnlyList<AlertaMatriculaNoReconocidaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListarAlertasMatricula(
        [FromQuery] Guid? programaId,
        [FromQuery] string? periodo,
        CancellationToken ct) =>
        Ok(await sender.Send(new ListarAlertasMatriculaQuery(ResolutorActor.Resolver(this), periodo, programaId), ct));

    /// <summary>Alertas de entrega tardía de los programas del coordinador (HU-24.1 E3).</summary>
    [HttpGet("alertas-entrega-tardia")]
    [ProducesResponseType(typeof(IReadOnlyList<AlertaEntregaTardiaDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListarAlertas([FromQuery] Guid? programaId, [FromQuery] string? periodo, CancellationToken ct) =>
        Ok(await sender.Send(new ListarAlertasEntregaTardiaQuery(ResolutorActor.Resolver(this), programaId, periodo), ct));

    /// <summary>
    /// Reportes académicos pendientes de evaluación de los programas del coordinador, de cualquier origen
    /// (RF-25, HU-25.1 E6, E10, E11). Con la lista vacía trae el mensaje literal de la HU.
    /// </summary>
    [HttpGet("evaluaciones-cumplimiento/pendientes")]
    [ProducesResponseType(typeof(PendientesEvaluacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListarPendientesEvaluacion(
        [FromQuery] Guid? programaId,
        [FromQuery] string? codigoPeriodo,
        CancellationToken ct) =>
        Ok(await sender.Send(new ListarPendientesEvaluacionQuery(ResolutorActor.Resolver(this), programaId, codigoPeriodo), ct));

    /// <summary>
    /// Resultado de las evaluaciones de permanencia de la beca del becario autenticado: cumple, o la condición
    /// incumplida con su periodo, la consecuencia y el siguiente paso (RF-25, HU-25.2 E4, E5, E6 y E9). Una beca ajena
    /// responde 404.
    /// </summary>
    [HttpGet("mis-evaluaciones-permanencia")]
    [ProducesResponseType(typeof(IReadOnlyList<EvaluacionPermanenciaBecarioDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListarMisEvaluacionesPermanencia([FromQuery] Guid becaId, CancellationToken ct) =>
        Ok(await sender.Send(new ListarMisEvaluacionesPermanenciaQuery(ResolutorActor.Resolver(this), becaId), ct));
}

/// <summary>Cuerpo de <c>POST /api/v1/seguimiento/plazos-reporte</c> (HU-24.1 E7).</summary>
public sealed record PlazoReporteRequest(Guid ProgramaId, string? CodigoPeriodo, DateOnly? FechaLimite);

/// <summary>Cuerpo de <c>PUT /api/v1/seguimiento/universidad/becarios/{becaId}/codigo-estudiante</c> (HU-24.3).</summary>
public sealed record CodigoEstudianteRequest(string? CodigoEstudiante);
