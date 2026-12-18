using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;

/// <summary>
/// Renovación de una beca para su becario o su coordinador (HU-26.1 paso 5, E3, E9): la ventana vigente del programa
/// de la beca y la solicitud de la beca para ese periodo.
/// </summary>
public sealed record ConsultarRenovacionBecaQuery(ActorActual? Actor, Guid BecaId) : IRequest<RenovacionBecaDto>;

public sealed class ConsultarRenovacionBecaHandler(
    IBecaRepository becas,
    IVentanaRenovacionRepository ventanas,
    IReferenciaPersonasBeca referenciaPersonas,
    IRelojNegocio reloj) : IRequestHandler<ConsultarRenovacionBecaQuery, RenovacionBecaDto>
{
    public async Task<RenovacionBecaDto> Handle(ConsultarRenovacionBecaQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);

        var beca = await becas.ObtenerPorIdAsync(request.BecaId, cancellationToken)
            ?? throw RenovacionesComun.BecaNoEncontrada();

        var cedula = await referenciaPersonas.ObtenerCedulaAsync(beca.PostulanteId, cancellationToken);
        if (!PoliticaAutorizacionGestionBeca.EsBecarioDueno(request.Actor, cedula) &&
            !PoliticaAutorizacionGestionBeca.EsCoordinadorDePrograma(request.Actor, beca.ProgramaId))
        {
            throw RenovacionesComun.BecaNoEncontrada();
        }

        var ahoraUtc = reloj.AhoraUtc;

        // Anexo A HU-26.1: el filtro por programa se aplica con el ProgramaId de la beca, nunca con uno recibido.
        var ventana = await ventanas.ObtenerVigenteDelProgramaAsync(beca.ProgramaId, ahoraUtc, cancellationToken);
        if (ventana is null)
        {
            return new RenovacionBecaDto(beca.Id, beca.Estado.ToString(), null, null, MensajesBeca.SinVentanaRenovacionDefinida);
        }

        var solicitud = beca.SolicitudesRenovacion.FirstOrDefault(s => s.Periodo == ventana.Periodo);

        return new RenovacionBecaDto(
            beca.Id,
            beca.Estado.ToString(),
            RenovacionesComun.ADto(ventana, ahoraUtc),
            solicitud is null ? null : RenovacionesComun.ADto(beca.Id, solicitud),
            null);
    }
}
