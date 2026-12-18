using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;

/// <summary>El becario solicita la renovación de su beca para el periodo de una ventana (HU-26.1 pasos 5–7).</summary>
public sealed record SolicitarRenovacionCommand(
    ActorActual? Actor,
    Guid BecaId,
    string? CodigoPeriodo,
    Guid OperationId) : IRequest<SolicitudRenovacionDto>;

/// <summary>
/// Handler delgado (design.md §3 de solicitar-renovacion-beca, DDD D-1):
/// 1. autoriza al becario dueño y valida en el dominio, sin reservar todavía;
/// 2. calcula el compromiso con la duración original de la oferta (R32) y, solo si la renovación la excede, reserva
///    en S2 de forma síncrona (R31, ADR-02);
/// 3. registra la solicitud con su <see cref="RegistroDecision"/> y <c>RenovacionSolicitada.v1</c> en una transacción;
/// 4. si el registro falla y hubo reserva, la compensa en S2 (el conciliador de ADR-26 es el respaldo).
/// </summary>
public sealed class SolicitarRenovacionHandler(
    IBecaRepository becas,
    IVentanaRenovacionRepository ventanas,
    IOfertaRepository ofertas,
    IReferenciaPersonasBeca referenciaPersonas,
    IClienteReservasS2 clienteReservas,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<SolicitarRenovacionCommand, SolicitudRenovacionDto>
{
    public const string NombreEventoIntegracion = "RenovacionSolicitada.v1";
    public const string MotivoCompensacion = "COMPENSACION";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<SolicitudRenovacionDto> Handle(SolicitarRenovacionCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var actor = request.Actor!;

        var beca = await becas.ObtenerPorIdAsync(request.BecaId, cancellationToken)
            ?? throw RenovacionesComun.BecaNoEncontrada();

        var cedula = await referenciaPersonas.ObtenerCedulaAsync(beca.PostulanteId, cancellationToken);
        if (!PoliticaAutorizacionGestionBeca.EsBecarioDueno(actor, cedula))
        {
            throw RenovacionesComun.BecaNoEncontrada();
        }

        if (request.OperationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el operationId de idempotencia.", "OPERATION_ID_INVALIDO");
        }

        // Idempotencia: el mismo operationId devuelve la solicitud ya registrada, sin una segunda reserva.
        if (beca.SolicitudesRenovacion.FirstOrDefault(s => s.OperationId == request.OperationId) is { } existente)
        {
            return RenovacionesComun.ADto(beca.Id, existente);
        }

        var periodo = new CodigoPeriodo(request.CodigoPeriodo ?? string.Empty);
        var ahoraUtc = reloj.AhoraUtc;

        // HU-26.1 FA-5: solo la ventana del programa de la beca; sin ventana para ese periodo, no está abierta (FA-3).
        var ventana = await ventanas.ObtenerPorProgramaYPeriodoAsync(beca.ProgramaId, periodo, cancellationToken)
            ?? throw new ExcepcionDeDominio(MensajesBeca.VentanaRenovacionNoAbierta(periodo.Valor), "VENTANA_NO_ABIERTA");

        beca.ValidarSolicitudRenovacion(ventana, ahoraUtc);

        var oferta = await ofertas.ObtenerPorIdAsync(beca.OfertaId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "No se encontró la oferta de la beca para conocer su duración original.",
                "OFERTA_DE_BECA_NO_ENCONTRADA");

        var compromiso = beca.CalcularCompromisoRenovacion(oferta.DuracionPeriodos);

        // Transacción 1 (S2), solo para el exceso sobre la duración original (decisión del usuario, R31 + R32).
        Guid? reservaId = null;
        if (compromiso.ExcedeDuracionOriginal)
        {
            var reserva = await clienteReservas.ReservarRenovacionAsync(
                beca.ProgramaId,
                beca.Id,
                periodo.Valor,
                compromiso.Monto.Cantidad,
                compromiso.Monto.Moneda,
                request.OperationId,
                cancellationToken);
            reservaId = reserva.ReservaId;
        }

        try
        {
            var estadoBeca = beca.Estado.ToString();
            var solicitud = beca.SolicitarRenovacion(
                Guid.NewGuid(),
                ventana,
                compromiso,
                reservaId,
                request.OperationId,
                actor.UsuarioId,
                ahoraUtc);

            var registro = RegistroDecision.Crear(
                TipoDecision.RENOVACION_SOLICITADA,
                SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
                ActorDecision.Usuario(actor.UsuarioId, RenovacionesComun.RolBecario),
                ahoraUtc,
                $"Solicitud de renovación para {solicitud.Periodo.Valor}.",
                RenovacionesComun.ServicioOrigen,
                request.OperationId,
                programaId: beca.ProgramaId,
                propietarioUsuarioId: beca.PostulanteId,
                estadoAnterior: estadoBeca,
                estadoNuevo: estadoBeca,
                datosJson: JsonSerializer.Serialize(
                    new
                    {
                        solicitudId = solicitud.Id,
                        codigoPeriodo = solicitud.Periodo.Valor,
                        estadoSolicitud = solicitud.Estado.ToString().ToUpperInvariant(),
                        monto = solicitud.MontoComprometido.Cantidad,
                        moneda = solicitud.MontoComprometido.Moneda,
                        excedeDuracionOriginal = solicitud.ExcedeDuracionOriginal,
                        reservaId = solicitud.ReservaId
                    },
                    JsonOptions));

            var evento = new EventoIntegracionSaliente(
                NombreEventoIntegracion,
                SchemaVersion: 1,
                AggregateId: beca.Id,
                Payload: new RenovacionSolicitadaV1(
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

            return RenovacionesComun.ADto(beca.Id, solicitud);
        }
        catch when (reservaId is { } reservada)
        {
            await CompensarSilenciosamenteAsync(reservada, request.OperationId, cancellationToken);
            throw;
        }
    }

    private async Task CompensarSilenciosamenteAsync(Guid reservaId, Guid operationId, CancellationToken ct)
    {
        try
        {
            await clienteReservas.LiberarReservaAsync(reservaId, OperacionCompensacion(operationId), MotivoCompensacion, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // El conciliador de S2 la libera a los 30 minutos: el vínculo de S4 responderá false (ADR-26).
        }
    }

    /// <summary>operationId determinista de la compensación, distinto del de la reserva.</summary>
    public static Guid OperacionCompensacion(Guid operationId)
    {
        Span<byte> bytes = stackalloc byte[16];
        operationId.TryWriteBytes(bytes);
        bytes[15] ^= 0xC5;
        return new Guid(bytes);
    }
}
