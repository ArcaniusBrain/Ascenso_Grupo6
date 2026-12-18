using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;

/// <summary>Resultado de aprobar o rechazar una solicitud de renovación (HU-26.2).</summary>
public sealed record ResolucionRenovacionDto(
    Guid SolicitudId,
    Guid BecaId,
    string EstadoSolicitud,
    string EstadoBeca,
    Guid OperationId,
    int Version);

/// <summary>El coordinador aprueba una solicitud de renovación pendiente (HU-26.2 pasos 3–5, E1, E2, E7, E8).</summary>
public sealed record AprobarRenovacionCommand(
    ActorActual? Actor,
    Guid BecaId,
    Guid SolicitudId,
    string? Justificacion,
    Guid OperationId) : IRequest<ResolucionRenovacionDto>;

/// <summary>El coordinador rechaza una solicitud de renovación pendiente (HU-26.2 FA-3, E13).</summary>
public sealed record RechazarRenovacionCommand(
    ActorActual? Actor,
    Guid BecaId,
    Guid SolicitudId,
    string? Justificacion,
    Guid OperationId) : IRequest<ResolucionRenovacionDto>;

/// <summary>
/// Handler delgado de la aprobación (design.md §2 y §4 de resolver-solicitud-renovacion): autoriza al coordinador del
/// programa, lee la última evaluación de cumplimiento de la proyección local e invoca
/// <see cref="Beca.AprobarRenovacion"/>. No llama a S2: el monto ya está comprometido (por la oferta o por la reserva
/// al solicitar); S2 confirma la reserva al consumir <c>RenovacionAprobada.v1</c> si la hubo.
/// </summary>
public sealed class AprobarRenovacionHandler(
    IBecaRepository becas,
    IConsultaCumplimientoBeca cumplimiento,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<AprobarRenovacionCommand, ResolucionRenovacionDto>
{
    public const string NombreEventoIntegracion = "RenovacionAprobada.v1";

    public async Task<ResolucionRenovacionDto> Handle(AprobarRenovacionCommand request, CancellationToken cancellationToken)
    {
        var (beca, actor) = await ResolucionRenovacionComun.CargarAsync(becas, request.Actor, request.BecaId, request.OperationId, cancellationToken);

        if (ResolucionRenovacionComun.YaResueltaConOperacion(beca, request.SolicitudId, request.OperationId) is { } previa)
        {
            return ResolucionRenovacionComun.ADto(beca, previa, request.OperationId);
        }

        var evaluacion = await cumplimiento.ObtenerUltimaAsync(beca.Id, cancellationToken);
        var ahoraUtc = reloj.AhoraUtc;
        var estadoAnterior = beca.Estado;

        var solicitud = beca.AprobarRenovacion(
            request.SolicitudId,
            evaluacion?.Resultado,
            request.Justificacion,
            actor.UsuarioId,
            request.OperationId,
            ahoraUtc);

        var registro = ResolucionRenovacionComun.Registro(
            TipoDecision.RENOVACION_APROBADA, beca, solicitud, actor, estadoAnterior, evaluacion, request.OperationId, ahoraUtc);

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new RenovacionAprobadaV1(
                solicitud.Id,
                beca.Id,
                beca.PostulanteId,
                beca.ProgramaId,
                solicitud.Periodo.Valor,
                solicitud.ReservaId,
                solicitud.ExcedeDuracionOriginal,
                solicitud.MontoComprometido.Cantidad,
                solicitud.MontoComprometido.Moneda),
            request.OperationId,
            ahoraUtc);

        await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        beca.LimpiarEventos();

        return ResolucionRenovacionComun.ADto(beca, solicitud, request.OperationId);
    }
}

/// <summary>
/// Handler delgado del rechazo: confirma la solicitud rechazada con su <see cref="RegistroDecision"/> y
/// <c>RenovacionRechazada.v1</c> y, después y solo si la solicitud tenía reserva propia, la libera en S2 con motivo
/// RECHAZO (ADR-02). Si S2 falla, el rechazo queda firme y S2 libera al consumir el evento.
/// </summary>
public sealed class RechazarRenovacionHandler(
    IBecaRepository becas,
    IConsultaCumplimientoBeca cumplimiento,
    IClienteReservasS2 clienteReservas,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<RechazarRenovacionCommand, ResolucionRenovacionDto>
{
    public const string NombreEventoIntegracion = "RenovacionRechazada.v1";
    public const string MotivoLiberacion = "RECHAZO";

    public async Task<ResolucionRenovacionDto> Handle(RechazarRenovacionCommand request, CancellationToken cancellationToken)
    {
        var (beca, actor) = await ResolucionRenovacionComun.CargarAsync(becas, request.Actor, request.BecaId, request.OperationId, cancellationToken);

        if (ResolucionRenovacionComun.YaResueltaConOperacion(beca, request.SolicitudId, request.OperationId) is { } previa)
        {
            // Reintento: la liberación es idempotente en S2 y se repite por si la primera falló.
            await LiberarSiCorrespondeAsync(previa, cancellationToken);
            return ResolucionRenovacionComun.ADto(beca, previa, request.OperationId);
        }

        var evaluacion = await cumplimiento.ObtenerUltimaAsync(beca.Id, cancellationToken);
        var ahoraUtc = reloj.AhoraUtc;
        var estadoAnterior = beca.Estado;

        var solicitud = beca.RechazarRenovacion(
            request.SolicitudId,
            request.Justificacion,
            actor.UsuarioId,
            request.OperationId,
            ahoraUtc);

        var registro = ResolucionRenovacionComun.Registro(
            TipoDecision.RENOVACION_RECHAZADA, beca, solicitud, actor, estadoAnterior, evaluacion, request.OperationId, ahoraUtc);

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new RenovacionRechazadaV1(
                solicitud.Id,
                beca.Id,
                beca.PostulanteId,
                beca.ProgramaId,
                solicitud.Periodo.Valor,
                solicitud.ReservaId,
                solicitud.ExcedeDuracionOriginal,
                solicitud.MontoComprometido.Cantidad,
                solicitud.MontoComprometido.Moneda),
            request.OperationId,
            ahoraUtc);

        await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        beca.LimpiarEventos();

        await LiberarSiCorrespondeAsync(solicitud, cancellationToken);

        return ResolucionRenovacionComun.ADto(beca, solicitud, request.OperationId);
    }

    private async Task LiberarSiCorrespondeAsync(SolicitudRenovacion solicitud, CancellationToken ct)
    {
        if (solicitud.ReservaId is not { } reservaId)
        {
            // Dentro de la duración original no hubo reserva propia: no hay nada que liberar (R32).
            return;
        }

        try
        {
            await clienteReservas.LiberarReservaAsync(reservaId, OperacionLiberacion(solicitud.Id), MotivoLiberacion, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // El rechazo y RenovacionRechazada.v1 en el Outbox quedan firmes; S2 libera al consumir el evento.
        }
    }

    /// <summary>operationId determinista de la liberación por rechazo de una solicitud.</summary>
    public static Guid OperacionLiberacion(Guid solicitudId)
    {
        Span<byte> bytes = stackalloc byte[16];
        solicitudId.TryWriteBytes(bytes);
        bytes[15] ^= 0x5E;
        return new Guid(bytes);
    }
}

internal static class ResolucionRenovacionComun
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Carga la beca y exige al coordinador de su programa (HU-26.2 FA-8, E9).</summary>
    public static async Task<(Beca Beca, ActorActual Actor)> CargarAsync(
        IBecaRepository becas,
        ActorActual? actor,
        Guid becaId,
        Guid operationId,
        CancellationToken ct)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(actor);

        if (operationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el operationId de idempotencia.", "OPERATION_ID_INVALIDO");
        }

        var beca = await becas.ObtenerPorIdAsync(becaId, ct) ?? throw RenovacionesComun.BecaNoEncontrada();
        PoliticaAutorizacionGestionBeca.ExigirCoordinadorDePrograma(actor, beca.ProgramaId);
        return (beca, actor!);
    }

    public static SolicitudRenovacion? YaResueltaConOperacion(Beca beca, Guid solicitudId, Guid operationId) =>
        beca.SolicitudesRenovacion.FirstOrDefault(s =>
            s.Id == solicitudId && !s.EstaPendiente && s.OperationIdResolucion == operationId);

    public static RegistroDecision Registro(
        TipoDecision tipo,
        Beca beca,
        SolicitudRenovacion solicitud,
        ActorActual actor,
        EstadoBeca estadoAnterior,
        CumplimientoBecaDto? evaluacion,
        Guid operationId,
        DateTimeOffset ahoraUtc) =>
        RegistroDecision.Crear(
            tipo,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, PoliticaAutorizacionGestionBeca.RolCoordinador),
            ahoraUtc,
            solicitud.JustificacionResolucion!,
            RenovacionesComun.ServicioOrigen,
            operationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: beca.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    solicitudId = solicitud.Id,
                    codigoPeriodo = solicitud.Periodo.Valor,
                    monto = solicitud.MontoComprometido.Cantidad,
                    moneda = solicitud.MontoComprometido.Moneda,
                    excedeDuracionOriginal = solicitud.ExcedeDuracionOriginal,
                    reservaId = solicitud.ReservaId,
                    resultadoCumplimiento = evaluacion?.Resultado.ToString(),
                    periodoCumplimiento = evaluacion?.CodigoPeriodo
                },
                JsonOptions));

    public static ResolucionRenovacionDto ADto(Beca beca, SolicitudRenovacion solicitud, Guid operationId) =>
        new(
            solicitud.Id,
            beca.Id,
            solicitud.Estado.ToString().ToUpperInvariant(),
            beca.Estado.ToString(),
            operationId,
            beca.Version);
}
