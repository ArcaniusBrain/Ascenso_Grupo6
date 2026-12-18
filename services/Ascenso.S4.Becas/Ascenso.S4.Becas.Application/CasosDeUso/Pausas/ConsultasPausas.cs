using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Repositorios;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Pausas;

/// <summary>Solicitudes y pausa vigente de una beca: las ven el becario titular y el coordinador del programa.</summary>
public sealed record ConsultarPausasBecaQuery(ActorActual? Actor, Guid BecaId) : IRequest<PausasBecaDto>;

public sealed class ConsultarPausasBecaHandler(
    IBecaRepository repositorio,
    IReferenciaPersonasBeca referenciaPersonas) : IRequestHandler<ConsultarPausasBecaQuery, PausasBecaDto>
{
    public async Task<PausasBecaDto> Handle(ConsultarPausasBecaQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        var cedula = await referenciaPersonas.ObtenerCedulaAsync(beca.PostulanteId, cancellationToken);

        // Otro becario no ve la beca ajena (spec: autorización); se responde como si no existiera.
        if (!PoliticaAutorizacionGestionBeca.EsCoordinadorDePrograma(request.Actor, beca.ProgramaId))
        {
            PoliticaAutorizacionGestionBeca.ExigirBecarioDueno(request.Actor, cedula);
        }

        var vigente = beca.EnPausa && beca.SuspensionVigente is { FechaRevision: { } vencimiento } pausa
            ? new PausaVigenteDto(pausa.Id, pausa.InicioUtc, vencimiento)
            : null;

        var solicitudes = beca.SolicitudesPausa
            .OrderByDescending(s => s.SolicitadaUtc)
            .Select(PausasComun.ADto)
            .ToList();

        return new PausasBecaDto(beca.Id, beca.Estado.ToString(), vigente, solicitudes);
    }
}

/// <summary>Solicitudes de pausa pendientes de los programas que coordina el actor (HU-27.1 paso 6).</summary>
public sealed record ListarSolicitudesPausaPendientesQuery(ActorActual? Actor)
    : IRequest<IReadOnlyList<SolicitudPausaPendienteDto>>;

public sealed class ListarSolicitudesPausaPendientesHandler(IConsultaPausasBeca consulta)
    : IRequestHandler<ListarSolicitudesPausaPendientesQuery, IReadOnlyList<SolicitudPausaPendienteDto>>
{
    public Task<IReadOnlyList<SolicitudPausaPendienteDto>> Handle(
        ListarSolicitudesPausaPendientesQuery request,
        CancellationToken cancellationToken) =>
        consulta.ListarSolicitudesPendientesAsync(
            PoliticaAutorizacionGestionBeca.ExigirProgramasCoordinados(request.Actor),
            cancellationToken);
}

/// <summary>
/// Flujo de reactivación tras pausa (HU-27.2 FA-3, FA-4): solo becas Suspendida por una pausa vigente de los programas
/// que coordina el actor. Una beca Inactiva por pausa vencida ya no aparece (FA-5).
/// </summary>
public sealed record ListarBecasEnPausaQuery(ActorActual? Actor) : IRequest<IReadOnlyList<BecaEnPausaDto>>;

public sealed class ListarBecasEnPausaHandler(IConsultaPausasBeca consulta)
    : IRequestHandler<ListarBecasEnPausaQuery, IReadOnlyList<BecaEnPausaDto>>
{
    public Task<IReadOnlyList<BecaEnPausaDto>> Handle(ListarBecasEnPausaQuery request, CancellationToken cancellationToken) =>
        consulta.ListarBecasEnPausaAsync(
            PoliticaAutorizacionGestionBeca.ExigirProgramasCoordinados(request.Actor),
            cancellationToken);
}
