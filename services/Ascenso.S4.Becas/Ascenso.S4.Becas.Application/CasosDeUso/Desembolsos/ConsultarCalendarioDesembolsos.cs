using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Repositorios;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;

/// <summary>Consulta el calendario de desembolsos de una beca (RF-19, HU-19.1).</summary>
public sealed record ConsultarCalendarioDesembolsosQuery(ActorActual? Actor, Guid BecaId)
    : IRequest<CalendarioDesembolsosDto>;

/// <summary>
/// Handler delgado de consulta del calendario de desembolsos.
/// Autoriza a FINANZAS (global o por programa asignado), al becario titular o al coordinador asignado.
/// </summary>
public sealed class ConsultarCalendarioDesembolsosHandler(
    IBecaRepository repositorio,
    IReferenciaPersonasBeca personas,
    IConsultaReferenciasCalendario consultaReferencias)
    : IRequestHandler<ConsultarCalendarioDesembolsosQuery, CalendarioDesembolsosDto>
{
    public async Task<CalendarioDesembolsosDto> Handle(
        ConsultarCalendarioDesembolsosQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);

        var cedula = await personas.ObtenerCedulaAsync(beca.PostulanteId, cancellationToken);
        PoliticaAutorizacionCalendarioDesembolsos.ExigirAutorizadoParaConsultar(
            request.Actor,
            beca.ProgramaId,
            beca.PostulanteId,
            cedula);

        var referencias = await consultaReferencias.ObtenerAsync(
            beca.ProgramaId,
            beca.PostulanteId,
            beca.UniversidadId,
            cancellationToken);

        return CalendarioDesembolsosMapper.Mapear(beca, referencias, request.Actor);
    }
}
