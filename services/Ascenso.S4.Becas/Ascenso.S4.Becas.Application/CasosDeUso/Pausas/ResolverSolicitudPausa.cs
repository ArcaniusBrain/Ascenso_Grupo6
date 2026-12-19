using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Pausas;

/// <summary>El coordinador aprueba o rechaza una solicitud de pausa con justificación (HU-27.1 pasos 6–9).</summary>
public sealed record ResolverSolicitudPausaCommand(
    ActorActual? Actor,
    Guid BecaId,
    Guid SolicitudId,
    DecisionSolicitudPausa? Decision,
    string? Justificacion,
    Guid? CorrelationId = null) : IRequest<OperacionBecaConfirmada>;

/// <summary>
/// Handler delgado: carga, autoriza al coordinador del programa, invoca <see cref="Beca.AprobarPausa"/> o
/// <see cref="Beca.RechazarPausa"/> y confirma en una transacción la beca, el <see cref="RegistroDecision"/> PAUSA
/// (fase APROBADA o RECHAZADA, design.md §5) y, al aprobar, <c>BecaSuspendida.v1</c> con tipo PAUSA y motivo "Pausa"
/// para el aviso al becario (HU-27.1 paso 9, R26). El rechazo se notifica con <c>DecisionRegistrada.v1</c>.
/// </summary>
public sealed class ResolverSolicitudPausaHandler(
    IBecaRepository repositorio,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<ResolverSolicitudPausaCommand, OperacionBecaConfirmada>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OperacionBecaConfirmada> Handle(ResolverSolicitudPausaCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(request.Actor, beca.ProgramaId);

        if (request.Decision is not { } decision || !Enum.IsDefined(decision))
        {
            throw new ExcepcionDeDominio(MensajesPausa.DecisionInvalida, "DECISION_PAUSA_INVALIDA");
        }

        var actor = request.Actor!;
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = GestionBecaComun.ResolverCorrelationId(request.CorrelationId);
        var estadoAnterior = beca.Estado;

        RegistroDecision registro;
        List<EventoIntegracionSaliente> eventos = [];

        if (decision == DecisionSolicitudPausa.Aprobar)
        {
            var pausa = beca.AprobarPausa(request.SolicitudId, request.Justificacion, actor.UsuarioId, ahoraUtc);
            var solicitud = beca.SolicitudesPausa.Single(s => s.Id == request.SolicitudId);

            registro = CrearRegistro(beca, actor, solicitud, estadoAnterior, request.Justificacion, ahoraUtc, correlationId,
                new { fase = "APROBADA", solicitudId = solicitud.Id, suspensionId = pausa.Id, fechaVencimiento = pausa.FechaRevision });

            eventos.Add(new EventoIntegracionSaliente(
                PausasComun.EventoBecaSuspendida,
                SchemaVersion: 1,
                AggregateId: beca.Id,
                Payload: new BecaSuspendidaV1(
                    beca.Id,
                    beca.PostulanteId,
                    beca.ProgramaId,
                    GestionBecaComun.NombreTipo(pausa.Tipo),
                    pausa.FechaRevision,
                    pausa.Motivo.Texto,
                    AccionRequerida: null),
                correlationId,
                ahoraUtc));
        }
        else
        {
            var solicitud = beca.RechazarPausa(request.SolicitudId, request.Justificacion, actor.UsuarioId, ahoraUtc);

            registro = CrearRegistro(beca, actor, solicitud, estadoAnterior, request.Justificacion, ahoraUtc, correlationId,
                new { fase = "RECHAZADA", solicitudId = solicitud.Id });
        }

        await unidadTrabajo.ConfirmarDecisionAsync(registro, eventos, cancellationToken);
        beca.LimpiarEventos();

        return new OperacionBecaConfirmada(beca.Id, beca.Estado.ToString(), correlationId, beca.Version);
    }

    private static RegistroDecision CrearRegistro(
        Beca beca,
        ActorActual actor,
        SolicitudPausa solicitud,
        EstadoBeca estadoAnterior,
        string? justificacion,
        DateTimeOffset ahoraUtc,
        Guid correlationId,
        object datos) =>
        RegistroDecision.Crear(
            TipoDecision.PAUSA,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            justificacion,
            GestionBecaComun.ServicioOrigen,
            correlationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: solicitud.SolicitanteUsuarioId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(datos, JsonOptions));
}
