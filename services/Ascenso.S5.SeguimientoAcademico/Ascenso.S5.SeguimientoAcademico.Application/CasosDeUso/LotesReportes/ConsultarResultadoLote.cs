using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.LotesReportes;

/// <summary>Resultado de un reporte del envío. <c>Fila</c> es su posición, desde 1.</summary>
public sealed record ResultadoFilaDto(
    int Fila,
    string CodigoEstudiante,
    string Resultado,
    string? Motivo,
    bool? Tardio,
    bool? EstadoMatriculaReconocido);

/// <summary>Resultado del envío (HU-24.3 paso 7). Solo está completo cuando el estado es PROCESADO.</summary>
public sealed record ResultadoLoteDto(
    Guid LoteId,
    string Estado,
    int Recibidos,
    int Registrados,
    int Rechazados,
    IReadOnlyList<ResultadoFilaDto> Resultados);

public sealed record ConsultarResultadoLoteQuery(EmisorUniversidad? Emisor, Guid UniversidadId, Guid LoteId)
    : IRequest<ResultadoLoteDto>;

public sealed class ConsultarResultadoLoteHandler(IAlmacenLotes lotes)
    : IRequestHandler<ConsultarResultadoLoteQuery, ResultadoLoteDto>
{
    public async Task<ResultadoLoteDto> Handle(ConsultarResultadoLoteQuery request, CancellationToken cancellationToken)
    {
        var emisor = PoliticaEmisorUniversidad.Exigir(request.Emisor, request.UniversidadId);
        var lote = await lotes.ObtenerAsync(emisor.UniversidadId, request.LoteId, cancellationToken)
            ?? throw new ExcepcionDeDominio(MensajesSeguimiento.LoteNoEncontrado, "LOTE_NO_ENCONTRADO");

        var resueltas = await lotes.ListarResueltasAsync(lote.UniversidadId, lote.LoteId, cancellationToken);
        return new ResultadoLoteDto(
            lote.LoteId,
            lote.Estado.ToString(),
            lote.Recibidos,
            resueltas.Count(f => f.Resultado == ResultadoFila.REGISTRADO),
            resueltas.Count(f => f.Resultado == ResultadoFila.RECHAZADO),
            resueltas.Select(Mapear).ToList());
    }

    private static ResultadoFilaDto Mapear(FilaLoteReportes fila)
    {
        var registrado = fila.Resultado == ResultadoFila.REGISTRADO;
        return new ResultadoFilaDto(
            fila.Numero,
            fila.CodigoEstudiante ?? string.Empty,
            fila.Resultado.ToString(),
            fila.Motivo,
            registrado ? fila.Tardio : null,
            registrado ? fila.MatriculaReconocida : null);
    }
}
