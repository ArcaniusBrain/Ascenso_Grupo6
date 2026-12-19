using System.Text.Json.Serialization;
using Ascenso.S5.SeguimientoAcademico.Api.Seguridad;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.LotesReportes;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.S5.SeguimientoAcademico.Api.Controllers;

/// <summary>
/// Envío de reportes académicos desde el sistema de una universidad (RF-24, HU-24.3). Es la única entrada de S5 para
/// sistemas externos: exige un token verificado y no acepta las cabeceras X-Actor-*.
/// </summary>
[ApiController]
[Authorize(Policy = AutenticacionUniversidadApi.Politica)]
[Route("api/v1/universidades/{universidadId:guid}/reportes-academicos")]
public sealed class LotesReportesController(ISender sender) : ControllerBase
{
    /// <summary>Acepta el envío y lo procesa después (N7). Repetir el mismo envío devuelve la misma aceptación.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(LoteAceptadoDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Recibir(Guid universidadId, [FromBody] LoteReportesRequest body, CancellationToken ct)
    {
        var aceptado = await sender.Send(
            new RecibirLoteReportesCommand(
                AutenticacionUniversidadApi.ResolverEmisor(User),
                universidadId,
                body.LoteId ?? Guid.Empty,
                body.CodigoPeriodo,
                body.Reportes?.Select(r => r is null
                    ? null!
                    : new DatosFilaLote(
                        r.CodigoEstudiante, r.Promedio, r.MateriasAprobadas, r.MateriasReprobadas, r.EstadoMatricula)).ToList(),
                ResolutorActor.CorrelationId(this)),
            ct);

        return Accepted($"/api/v1/universidades/{universidadId}/reportes-academicos/lotes/{aceptado.LoteId}", aceptado);
    }

    /// <summary>Resultado del envío, reporte por reporte (HU-24.3 paso 7).</summary>
    [HttpGet("lotes/{loteId:guid}")]
    [ProducesResponseType(typeof(ResultadoLoteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Consultar(Guid universidadId, Guid loteId, CancellationToken ct)
    {
        var lote = await sender.Send(
            new ConsultarResultadoLoteQuery(AutenticacionUniversidadApi.ResolverEmisor(User), universidadId, loteId),
            ct);

        return Ok(new ResultadoLoteResponse(
            lote.LoteId,
            lote.Estado,
            lote.Recibidos,
            lote.Registrados,
            lote.Rechazados,
            lote.Resultados
                .Select(f => new ResultadoFilaResponse(
                    f.Fila, f.CodigoEstudiante, f.Resultado, f.Motivo, f.Tardio, f.EstadoMatriculaReconocido))
                .ToList()));
    }
}

/// <summary>Cuerpo del envío (contracts/openapi.yaml, ReporteAcademicoLote).</summary>
public sealed record LoteReportesRequest(Guid? LoteId, string? CodigoPeriodo, IReadOnlyList<ReporteLoteRequest?>? Reportes);

/// <summary>Los datos del reporte pueden faltar: esa fila se rechaza sin afectar a las demás (HU-24.3 FA-3).</summary>
public sealed record ReporteLoteRequest(
    string? CodigoEstudiante,
    decimal? Promedio,
    int? MateriasAprobadas,
    int? MateriasReprobadas,
    string? EstadoMatricula);

public sealed record ResultadoLoteResponse(
    Guid LoteId,
    string Estado,
    int Recibidos,
    int Registrados,
    int Rechazados,
    IReadOnlyList<ResultadoFilaResponse> Resultados);

/// <summary>Los campos que no aplican al resultado de la fila no se envían.</summary>
public sealed record ResultadoFilaResponse(
    int Fila,
    string CodigoEstudiante,
    string Resultado,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Motivo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Tardio,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? EstadoMatriculaReconocido);
