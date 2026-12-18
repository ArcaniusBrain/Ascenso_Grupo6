using System.Text.Json;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Pausas;

/// <summary>El becario solicita una pausa de su beca (HU-27.1 pasos 1–5).</summary>
public sealed record SolicitarPausaCommand(
    ActorActual? Actor,
    Guid BecaId,
    MotivoPausa? Motivo,
    int DuracionMeses,
    string? Explicacion,
    Guid? CorrelationId = null) : IRequest<SolicitudPausaRegistradaDto>;

/// <summary>
/// Handler delgado: carga la beca, exige al becario titular, lee la duración máxima proyectada del programa, invoca
/// <see cref="Beca.SolicitarPausa"/> y confirma la beca con su <see cref="RegistroDecision"/> PAUSA (fase SOLICITADA,
/// design.md §5) en una transacción (ADR-12). La explicación del becario no va al registro: puede tener datos médicos.
/// </summary>
public sealed class SolicitarPausaHandler(
    IBecaRepository repositorio,
    IReferenciaPersonasBeca referenciaPersonas,
    IConsultaDuracionMaxPausa duracionMaxPausa,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<SolicitarPausaCommand, SolicitudPausaRegistradaDto>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<SolicitudPausaRegistradaDto> Handle(SolicitarPausaCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        var cedula = await referenciaPersonas.ObtenerCedulaAsync(beca.PostulanteId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirBecarioDueno(request.Actor, cedula);

        var actor = request.Actor!;
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = GestionBecaComun.ResolverCorrelationId(request.CorrelationId);
        var maxima = await duracionMaxPausa.ObtenerAsync(beca.ProgramaId, cancellationToken);

        var solicitud = beca.SolicitarPausa(
            request.Motivo,
            request.DuracionMeses,
            request.Explicacion,
            maxima,
            actor.UsuarioId,
            ahoraUtc);

        var registro = RegistroDecision.Crear(
            TipoDecision.PAUSA,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            $"Solicitud de pausa de {solicitud.DuracionMeses} meses.",
            GestionBecaComun.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: actor.UsuarioId,
            estadoAnterior: beca.Estado.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    fase = "SOLICITADA",
                    solicitudId = solicitud.Id,
                    motivoPausa = PausasComun.NombreMotivo(solicitud.Motivo),
                    duracionMeses = solicitud.DuracionMeses
                },
                JsonOptions));

        await unidadTrabajo.ConfirmarDecisionAsync(registro, [], cancellationToken);
        beca.LimpiarEventos();

        return new SolicitudPausaRegistradaDto(
            solicitud.Id,
            beca.Id,
            PausasComun.NombreEstado(solicitud.Estado),
            PausasComun.NombreMotivo(solicitud.Motivo),
            solicitud.DuracionMeses,
            solicitud.SolicitadaUtc,
            beca.Estado.ToString(),
            beca.Version);
    }
}
