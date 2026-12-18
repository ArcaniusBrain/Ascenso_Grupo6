using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Repositorios;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Consecuencias;

/// <summary>
/// Casos "No cumple" sin consecuencia de los programas del coordinador (HU-25.2 paso 1). Con <c>ProgramaId</c> se
/// limita a ese programa, que debe estar asignado al coordinador.
/// </summary>
public sealed record ListarCasosPendientesConsecuenciaQuery(ActorActual? Actor, Guid? ProgramaId)
    : IRequest<IReadOnlyList<CasoPendienteConsecuenciaDto>>;

public sealed class ListarCasosPendientesConsecuenciaHandler(IConsultaCasosIncumplimiento casos)
    : IRequestHandler<ListarCasosPendientesConsecuenciaQuery, IReadOnlyList<CasoPendienteConsecuenciaDto>>
{
    public async Task<IReadOnlyList<CasoPendienteConsecuenciaDto>> Handle(
        ListarCasosPendientesConsecuenciaQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);

        IReadOnlyCollection<Guid> programas = request.ProgramaId is { } programaId && programaId != Guid.Empty
            ? [programaId]
            : request.Actor!.ProgramasAsignados ?? [];

        if (programas.Count == 0)
        {
            PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, Guid.Empty);
        }

        foreach (var programa in programas)
        {
            PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, programa);
        }

        var pendientes = await casos.ListarPendientesAsync(programas, cancellationToken);

        return pendientes
            .Select(c => new CasoPendienteConsecuenciaDto(
                c.EvaluacionCumplimientoId,
                c.BecaId,
                c.ProgramaId,
                c.PostulanteId,
                c.NombreBecario,
                c.EstadoBeca,
                c.CodigoPeriodo,
                c.CondicionesIncumplidas,
                c.DetectadoUtc))
            .ToList();
    }
}

/// <summary>
/// Opciones para aplicar la consecuencia a un caso (HU-25.2 pasos 2–3): solo las que contempla la política vigente
/// (E8) y que el estado actual de la beca admite (FA-6). Un programa sin política no ofrece ninguna.
/// </summary>
public sealed record ConsultarOpcionesConsecuenciaQuery(ActorActual? Actor, Guid BecaId, Guid EvaluacionCumplimientoId)
    : IRequest<OpcionesConsecuenciaDto>;

public sealed class ConsultarOpcionesConsecuenciaHandler(
    IBecaRepository repositorio,
    IConsultaCasosIncumplimiento casos,
    IConsultaPoliticasConsecuencias politicas) : IRequestHandler<ConsultarOpcionesConsecuenciaQuery, OpcionesConsecuenciaDto>
{
    public async Task<OpcionesConsecuenciaDto> Handle(ConsultarOpcionesConsecuenciaQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        var caso = await ConsecuenciasComun.CargarCasoAsync(casos, beca.Id, request.EvaluacionCumplimientoId, cancellationToken);
        var aplicada = beca.ConsecuenciasPermanencia
            .FirstOrDefault(c => c.EvaluacionCumplimientoId == caso.EvaluacionCumplimientoId);

        var disponibles = aplicada is null
            ? beca.ConsecuenciasAdmitidas(
                    await ConsecuenciasComun.CargarContempladasAsync(politicas, beca.ProgramaId, cancellationToken))
                .Select(c => c.ToString())
                .ToList()
            : [];

        return new OpcionesConsecuenciaDto(
            beca.Id,
            caso.EvaluacionCumplimientoId,
            beca.Estado.ToString(),
            caso.CodigoPeriodo.Valor,
            caso.CondicionesIncumplidas,
            disponibles,
            aplicada?.Tipo.ToString());
    }
}
