using System.Globalization;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

/// <summary>
/// Comando para emitir una oferta formal de beca sobre una postulación seleccionada (RF-15, HU-15.1).
/// No exige código de un solo uso (OTP) ni segundo factor en la operación.
/// </summary>
public sealed record EmitirOfertaCommand(
    ActorActual? Actor,
    Guid PostulacionId,
    DateOnly FechaLimite,
    Guid OperationId) : IRequest<ResultadoEmisionOferta>;

/// <summary>
/// Handler orquestador de emisión de oferta (DDD_v3.3 §16.4a):
/// valida autorización y estado, reserva autoritativamente en S2 (R32), guarda carta (ADR-06)
/// y persiste Oferta + RegistroDecision + OfertaEmitidaV1 con compensación en S2 si falla.
/// </summary>
public sealed class EmitirOfertaHandler(
    IOfertaRepository ofertas,
    IConsultaPostulacionSeleccionada postulacionesSeleccionadas,
    IReferenciaProgramaOferta programas,
    IClienteReservasS2 clienteReservas,
    IAlmacenamientoArchivos almacenamiento,
    IUnidadTrabajoOfertas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<EmitirOfertaCommand, ResultadoEmisionOferta>
{
    public const string NombreEventoOfertaEmitida = "OfertaEmitida.v1";

    public async Task<ResultadoEmisionOferta> Handle(EmitirOfertaCommand request, CancellationToken cancellationToken)
    {
        OfertasComun.ValidarAutenticado(request.Actor);
        var actor = request.Actor!;

        if (!OfertasComun.TieneRol(actor, "COORDINADOR"))
        {
            throw new ExcepcionDeDominio(MensajesOferta.ProgramaNoAsignado, "ACCESO_DENEGADO_OFERTA");
        }

        if (request.OperationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el operationId de idempotencia.", "OPERATION_ID_INVALIDO");
        }

        if (request.PostulacionId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la postulación es obligatorio.", "POSTULACION_ID_INVALIDO");
        }

        // Idempotencia previa: si el coordinador reintenta el mismo operationId tras una emisión ya confirmada.
        var existentePorOperacion = await ofertas.ObtenerEmitidaPorOperacionAsync(
            request.PostulacionId,
            request.OperationId,
            cancellationToken);

        if (existentePorOperacion is not null)
        {
            OfertasComun.ExigirCoordinadorDePrograma(actor, existentePorOperacion.ProgramaId);
            return new ResultadoEmisionOferta(
                existentePorOperacion.Id,
                existentePorOperacion.ReservaId,
                existentePorOperacion.Estado.ToString().ToUpperInvariant());
        }

        var postulacion = await postulacionesSeleccionadas.ObtenerPorPostulacionIdAsync(
            request.PostulacionId,
            cancellationToken)
            ?? throw new ExcepcionDeDominio(OfertasComun.MensajePostulacionNoEncontrada, "POSTULACION_NO_ENCONTRADA");

        OfertasComun.ExigirCoordinadorDePrograma(actor, postulacion.ProgramaId);

        if (!string.Equals(postulacion.EstadoPostulacion, "EnEvaluacion", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(
                MensajesOferta.PostulacionNoAdmitida(postulacion.EstadoPostulacion),
                "POSTULACION_ESTADO_INVALIDO");
        }

        var programa = await programas.ObtenerAsync(postulacion.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        var condiciones = ConstruirCondiciones(programa);

        if (await ofertas.ExistePendientePorPostulacionAsync(postulacion.PostulacionId, postulacion.CicloId, cancellationToken))
        {
            throw new ExcepcionDeDominio(MensajesOferta.OfertaDuplicadaPendiente, "OFERTA_DUPLICADA_PENDIENTE");
        }

        var fechaLimite = new FechaLimite(request.FechaLimite);
        var ahoraUtc = reloj.AhoraUtc;
        if (fechaLimite.Vencida(ahoraUtc))
        {
            throw new ExcepcionDeDominio(
                "La fecha límite de aceptación de la oferta ya está vencida.",
                "FECHA_LIMITE_VENCIDA");
        }

        // Transacción 1 (en S2): reserva autoritativa por toda la duración de la beca (R32 / A2).
        var reserva = await clienteReservas.ReservarOfertaAsync(
            postulacion.ProgramaId,
            postulacion.PostulacionId,
            postulacion.CicloId,
            request.OperationId,
            postulacion.CodigoPeriodo,
            cancellationToken);

        if (reserva.DuracionPeriodos <= 0 || reserva.MontoCalculado <= 0m)
        {
            await CompensarReservaSilenciosamenteAsync(reserva.ReservaId, request.OperationId, cancellationToken);
            throw new ExcepcionDeDominio(
                "La reserva devuelta por el catálogo de fondos no contiene monto o duración válidos.",
                "RESERVA_S2_INVALIDA");
        }

        var montoPorPeriodo = Math.Round(
            reserva.MontoCalculado / reserva.DuracionPeriodos,
            2,
            MidpointRounding.AwayFromZero);

        var ofertaId = Guid.NewGuid();
        var periodo = new CodigoPeriodo(postulacion.CodigoPeriodo);
        var dineroPeriodo = new Dinero(montoPorPeriodo, reserva.Moneda);

        ReferenciaArchivo carta;
        try
        {
            carta = await almacenamiento.GuardarCartaOfertaAsync(
                new SolicitudCartaOferta(
                    ofertaId,
                    postulacion.PostulacionId,
                    postulacion.PostulanteId,
                    postulacion.ProgramaId,
                    programa.Nombre,
                    periodo.Valor,
                    dineroPeriodo.Cantidad,
                    reserva.DuracionPeriodos,
                    dineroPeriodo.Moneda,
                    condiciones,
                    fechaLimite.Fecha),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await CompensarReservaSilenciosamenteAsync(reserva.ReservaId, request.OperationId, cancellationToken);
            throw new ExcepcionDeDominio(MensajesOferta.CartaNoGuardada, "CARTA_NO_GUARDADA");
        }

        try
        {
            var oferta = OfertaFactory.Emitir(
                ofertaId,
                postulacion.PostulacionId,
                postulacion.PostulanteId,
                postulacion.ProgramaId,
                postulacion.UniversidadId,
                postulacion.CicloId,
                reserva.ReservaId,
                periodo,
                dineroPeriodo,
                reserva.DuracionPeriodos,
                programa.ExigeCompromiso,
                condiciones,
                fechaLimite,
                carta,
                ahoraUtc);

            ofertas.Agregar(oferta);

            var registro = RegistroDecision.Crear(
                TipoDecision.OFERTA_EMITIDA,
                SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, postulacion.PostulacionId),
                ActorDecision.Usuario(actor.UsuarioId, "COORDINADOR"),
                ahoraUtc,
                "Oferta formal de beca emitida para el postulante seleccionado.",
                OfertasComun.ServicioOrigen,
                request.OperationId,
                programaId: postulacion.ProgramaId,
                propietarioUsuarioId: postulacion.PostulanteId,
                estadoNuevo: oferta.Estado.ToString());

            var eventos = ConstruirEventosIntegracion(oferta, reserva.MontoCalculado, ahoraUtc, request.OperationId);
            await unidadTrabajo.ConfirmarDecisionAsync(registro, eventos, cancellationToken);

            return new ResultadoEmisionOferta(
                oferta.Id,
                oferta.ReservaId,
                oferta.Estado.ToString().ToUpperInvariant());
        }
        catch
        {
            await CompensarReservaSilenciosamenteAsync(reserva.ReservaId, request.OperationId, cancellationToken);
            throw;
        }
    }

    private static CondicionesPermanencia ConstruirCondiciones(ReferenciaProgramaOfertaDto programa)
    {
        if (!programa.TieneCondicionesPermanencia || string.IsNullOrWhiteSpace(programa.ReportesExigidos))
        {
            throw new ExcepcionDeDominio(MensajesOferta.ProgramaSinCondiciones, "PROGRAMA_SIN_CONDICIONES");
        }

        var promedio = 0m;
        if (!string.IsNullOrWhiteSpace(programa.PromedioMinimo)
            && !decimal.TryParse(
                programa.PromedioMinimo.Trim().Replace(',', '.'),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out promedio))
        {
            throw new ExcepcionDeDominio(MensajesOferta.ProgramaSinCondiciones, "PROGRAMA_SIN_CONDICIONES");
        }

        if (string.IsNullOrWhiteSpace(programa.PromedioMinimo))
        {
            throw new ExcepcionDeDominio(MensajesOferta.ProgramaSinCondiciones, "PROGRAMA_SIN_CONDICIONES");
        }

        return new CondicionesPermanencia(
            promedio,
            programa.HorasServicio ?? 0,
            programa.ReportesExigidos);
    }

    private async Task CompensarReservaSilenciosamenteAsync(
        Guid reservaId,
        Guid operationIdOriginal,
        CancellationToken ct)
    {
        try
        {
            var opCompensacion = DeterministicoCompensacion(operationIdOriginal);
            await clienteReservas.LiberarReservaAsync(reservaId, opCompensacion, "COMPENSACION", ct);
        }
        catch
        {
            // Si la compensación inmediata falla por red/S2, S2 reconcilia de forma segura vía ADR-26.
        }
    }

    private static Guid DeterministicoCompensacion(Guid operationId)
    {
        Span<byte> bytes = stackalloc byte[16];
        operationId.TryWriteBytes(bytes);
        bytes[15] ^= 0x5A;
        return new Guid(bytes);
    }

    private static IReadOnlyCollection<EventoIntegracionSaliente> ConstruirEventosIntegracion(
        Oferta oferta,
        decimal montoTotalReservado,
        DateTimeOffset ahoraUtc,
        Guid correlationId) =>
        [
            new(
                NombreEventoOfertaEmitida,
                SchemaVersion: 1,
                AggregateId: oferta.Id,
                Payload: new OfertaEmitidaV1(
                    oferta.Id,
                    oferta.ReservaId,
                    oferta.PostulacionId,
                    oferta.PostulanteId,
                    oferta.ProgramaId,
                    oferta.CicloId,
                    oferta.Periodo.Valor,
                    montoTotalReservado,
                    oferta.DuracionPeriodos,
                    oferta.Monto.Moneda,
                    oferta.FechaLimite.Fecha),
                CorrelationId: correlationId,
                OccurredAtUtc: ahoraUtc)
        ];
}
