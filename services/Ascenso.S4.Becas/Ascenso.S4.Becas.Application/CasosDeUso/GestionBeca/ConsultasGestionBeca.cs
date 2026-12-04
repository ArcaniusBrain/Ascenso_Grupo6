using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;

/// <summary>Acciones de suspensión y reanudación disponibles para el coordinador (HU-21.1, HU-21.2).</summary>
public sealed record ConsultarAccionesBecaQuery(ActorActual? Actor, Guid BecaId) : IRequest<AccionesBecaDto>;

public sealed class ConsultarAccionesBecaHandler(IBecaRepository repositorio)
    : IRequestHandler<ConsultarAccionesBecaQuery, AccionesBecaDto>
{
    public async Task<AccionesBecaDto> Handle(ConsultarAccionesBecaQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        var acciones = beca.AccionesDisponibles()
            .Select(a => new AccionBecaDto(a.Accion.ToString(), a.Disponible, a.MotivoNoDisponible))
            .ToList();

        return new AccionesBecaDto(beca.Id, beca.Estado.ToString(), acciones);
    }
}

/// <summary>
/// Suspensión vigente de la beca: motivo, lo que el becario debe resolver y fecha de revisión o marca de indefinida
/// (HU-21.1 Escenario 1). Solo la ven el becario dueño y el coordinador del programa (HU-21.1 Escenario 6).
/// </summary>
public sealed record ConsultarSuspensionVigenteQuery(ActorActual? Actor, Guid BecaId) : IRequest<SuspensionVigenteDto>;

public sealed class ConsultarSuspensionVigenteHandler(
    IBecaRepository repositorio,
    IReferenciaPersonasBeca referenciaPersonas) : IRequestHandler<ConsultarSuspensionVigenteQuery, SuspensionVigenteDto>
{
    public const string MensajeSinSuspension = "La beca no tiene una suspensión vigente.";

    public async Task<SuspensionVigenteDto> Handle(ConsultarSuspensionVigenteQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);

        var cedulaBecario = await referenciaPersonas.ObtenerCedulaAsync(beca.PostulanteId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorOBecarioDueno(request.Actor, beca.ProgramaId, cedulaBecario);

        var vigente = beca.SuspensionVigente
            ?? throw new ExcepcionDeDominio(MensajeSinSuspension, "SUSPENSION_NO_VIGENTE");

        return new SuspensionVigenteDto(
            beca.Id,
            vigente.Id,
            GestionBecaComun.NombreTipo(vigente.Tipo),
            vigente.Motivo.Texto,
            vigente.AccionRequerida,
            vigente.FechaRevision,
            vigente.EsIndefinida,
            vigente.InicioUtc);
    }
}
