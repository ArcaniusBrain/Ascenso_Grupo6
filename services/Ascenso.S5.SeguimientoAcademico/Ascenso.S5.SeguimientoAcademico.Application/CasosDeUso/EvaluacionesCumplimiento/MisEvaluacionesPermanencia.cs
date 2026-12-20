using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.EvaluacionesCumplimiento;

/// <summary>
/// Resultado de una evaluación de permanencia que ve el becario (HU-25.2 E4, E5 y E9): el resultado, la condición
/// incumplida con su periodo, la consecuencia y el siguiente paso. No incluye la justificación interna del
/// coordinador (Anexo B HU-25.2 #2, provisional). <c>Resultados</c> trae cada condición evaluada con su resultado, en
/// el orden en que se evaluó (Figma 09, HU-25.2 E5; cambio <c>mostrar-permanencia</c>, design §7).
/// </summary>
public sealed record EvaluacionPermanenciaBecarioDto(
    Guid EvaluacionId,
    string CodigoPeriodo,
    string Resultado,
    IReadOnlyList<string> CondicionesIncumplidas,
    string? Consecuencia,
    string? SiguientePaso,
    string? Mensaje,
    DateTimeOffset EvaluadoUtc,
    IReadOnlyList<ResultadoCondicionDto> Resultados);

/// <summary>
/// Evaluaciones de permanencia de una beca para su becario dueño (HU-25.2; design.md §7). Para cualquier otro actor la
/// beca no existe (E6, misma política de RF-24).
/// </summary>
public sealed record ListarMisEvaluacionesPermanenciaQuery(ActorActual? Actor, Guid BecaId)
    : IRequest<IReadOnlyList<EvaluacionPermanenciaBecarioDto>>;

public sealed class ListarMisEvaluacionesPermanenciaHandler(
    IConsultaBecasSeguimiento becas,
    IEvaluacionCumplimientoRepository evaluaciones)
    : IRequestHandler<ListarMisEvaluacionesPermanenciaQuery, IReadOnlyList<EvaluacionPermanenciaBecarioDto>>
{
    public async Task<IReadOnlyList<EvaluacionPermanenciaBecarioDto>> Handle(
        ListarMisEvaluacionesPermanenciaQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionSeguimiento.ValidarAutenticado(request.Actor);

        var beca = await becas.ObtenerAsync(request.BecaId, cancellationToken);
        if (beca is null || !PoliticaAutorizacionSeguimiento.EsBecarioDueno(request.Actor, beca))
        {
            throw PoliticaAutorizacionSeguimiento.BecaNoEncontrada();
        }

        var lista = await evaluaciones.ListarPorBecaAsync(beca.BecaId, cancellationToken);

        return lista
            .OrderByDescending(e => e.EvaluadoUtc)
            .Select(Mapear)
            .ToList();
    }

    private static EvaluacionPermanenciaBecarioDto Mapear(EvaluacionCumplimiento evaluacion) =>
        new(
            evaluacion.Id,
            evaluacion.Periodo.Valor,
            evaluacion.Resultado.ToString(),
            evaluacion.CondicionesIncumplidas,
            evaluacion.Consecuencia?.ToString(),
            evaluacion.SiguientePaso,
            Mensaje(evaluacion),
            evaluacion.EvaluadoUtc,
            evaluacion.Resultados.Select(r => new ResultadoCondicionDto(r.Condicion, r.Cumple)).ToList());

    /// <summary>"Cumple" (E5) o revocación (E9, FA-5); los demás casos ya se explican con la consecuencia y el paso.</summary>
    private static string? Mensaje(EvaluacionCumplimiento evaluacion) =>
        evaluacion.Resultado == ResultadoGlobal.CUMPLE
            ? MensajesSeguimiento.CumplePermanencia(evaluacion.Periodo.Valor)
            : evaluacion.Consecuencia == Consecuencia.REVOCACION
                ? MensajesSeguimiento.BecaRevocadaNoSeReactiva
                : null;
}
