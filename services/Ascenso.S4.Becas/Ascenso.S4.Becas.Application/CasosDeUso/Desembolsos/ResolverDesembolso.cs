using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;

/// <summary>
/// Resuelve un desembolso fallido o devuelto mediante un nuevo pago confirmado con OTP RESOLVER_PAGO (HU-20.2).
/// </summary>
public sealed record ResolverDesembolsoCommand(
    ActorActual? Actor,
    Guid DesembolsoId,
    string? DescripcionResolucion,
    DateOnly FechaNuevoPago,
    decimal? MontoNuevoPago,
    string? Moneda,
    string? MetodoNuevoPago,
    string? Destinatario,
    Guid ChallengeId,
    string? Codigo,
    Guid OperationId) : IRequest<DesembolsoResueltoRespuesta>;

public sealed class ResolverDesembolsoHandler(
    IBecaRepository repositorio,
    IConsultaPresupuestoProgramaDesembolso presupuestoPrograma,
    IValidadorOtp validadorOtp,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
    : IRequestHandler<ResolverDesembolsoCommand, DesembolsoResueltoRespuesta>
{
    public const string NombreEventoIntegracion = "PagoConfirmado.v1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DesembolsoResueltoRespuesta> Handle(
        ResolverDesembolsoCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);

        var beca = await repositorio.ObtenerPorDesembolsoIdAsync(request.DesembolsoId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El desembolso indicado no existe.", "DESEMBOLSO_NO_ENCONTRADO");

        PoliticaAutorizacionCalendarioDesembolsos.ExigirFinanzasParaEditar(request.Actor, beca.ProgramaId);

        if (request.OperationId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(RevocarBecaHandler.MensajeOperacionObligatoria, "OPERATION_ID_INVALIDO");
        }

        if (await repositorio.ExisteDecisionConOperacionAsync(
                TipoDecision.PAGO_CONFIRMADO,
                TipoSujeto.BECA,
                beca.Id,
                request.OperationId,
                cancellationToken))
        {
            var resueltoPrevio = beca.Desembolsos
                .FirstOrDefault(d => d.Id == request.DesembolsoId)?
                .Pagos.LastOrDefault(p => p.Estado == EstadoPago.Confirmado && p.PagoAnteriorId.HasValue);

            if (resueltoPrevio is not null)
            {
                return new DesembolsoResueltoRespuesta(
                    request.DesembolsoId,
                    resueltoPrevio.Id,
                    "PAGADO",
                    request.OperationId,
                    resueltoPrevio.DescripcionResolucion,
                    resueltoPrevio.ConfirmadoPorNombre,
                    resueltoPrevio.ConfirmadoEnUtc,
                    beca.Version);
            }
        }

        var desembolso = beca.Desembolsos.First(d => d.Id == request.DesembolsoId);
        var monto = request.MontoNuevoPago ?? desembolso.Monto.Cantidad;
        var moneda = string.IsNullOrWhiteSpace(request.Moneda)
            ? desembolso.Monto.Moneda
            : request.Moneda.Trim().ToUpperInvariant();
        var destinatario = DestinatarioPagoHelper.Parsear(request.Destinatario);
        var dinero = new Dinero(monto, moneda);

        // Prevalidar dominio y presupuesto antes de consumir OTP RESOLVER_PAGO.
        beca.ValidarResolucionDesembolso(
            request.DesembolsoId,
            dinero,
            request.MetodoNuevoPago,
            destinatario,
            request.DescripcionResolucion);

        await ExigirDentroDelPresupuestoAsync(beca.ProgramaId, dinero.Cantidad, cancellationToken);

        if (request.ChallengeId == Guid.Empty || string.IsNullOrWhiteSpace(request.Codigo))
        {
            throw new ExcepcionDeDominio(MensajesBeca.CodigoConfirmacionDesembolsoNoValido, ErroresOtp.CodigoInvalido);
        }

        var actor = request.Actor!;
        try
        {
            await validadorOtp.ValidarYConsumirAsync(
                actor.UsuarioId,
                TipoOperacionSensible.RESOLVER_PAGO,
                request.DesembolsoId,
                request.ChallengeId,
                request.Codigo.Trim(),
                request.OperationId,
                cancellationToken);
        }
        catch (ExcepcionDeDominio ex) when (ex.Codigo == ErroresOtp.CodigoInvalido)
        {
            throw new ExcepcionDeDominio(MensajesBeca.CodigoConfirmacionDesembolsoNoValido, ErroresOtp.CodigoInvalido);
        }

        await ExigirDentroDelPresupuestoAsync(beca.ProgramaId, dinero.Cantidad, cancellationToken);

        var ahoraUtc = reloj.AhoraUtc;
        var actorNombre = DestinatarioPagoHelper.NombreActor(actor);

        var nuevoPago = beca.ResolverDesembolso(
            request.DesembolsoId,
            request.FechaNuevoPago,
            dinero,
            request.MetodoNuevoPago,
            destinatario,
            request.DescripcionResolucion,
            actor.UsuarioId,
            actorNombre,
            ahoraUtc);

        var registro = RegistroDecision.Crear(
            TipoDecision.PAGO_CONFIRMADO,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            request.DescripcionResolucion!.Trim(),
            GestionBecaComun.ServicioOrigen,
            request.OperationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: EstadoDesembolso.ConIncidencia.ToString(),
            estadoNuevo: EstadoDesembolso.Pagado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    desembolsoId = request.DesembolsoId,
                    pagoId = nuevoPago.Id,
                    pagoAnteriorId = nuevoPago.PagoAnteriorId,
                    descripcionResolucion = nuevoPago.DescripcionResolucion,
                    resolucionIncidencia = true,
                    monto = nuevoPago.Monto.Cantidad,
                    moneda = nuevoPago.Monto.Moneda,
                    metodo = nuevoPago.Metodo,
                    destinatario = nuevoPago.Destinatario.ToString(),
                    fecha = nuevoPago.Fecha
                },
                JsonOptions));

        var evento = new EventoIntegracionSaliente(
            NombreEventoIntegracion,
            SchemaVersion: 1,
            AggregateId: beca.Id,
            Payload: new PagoConfirmadoV1(
                beca.Id,
                beca.ProgramaId,
                request.DesembolsoId,
                nuevoPago.Id,
                nuevoPago.Monto.Cantidad,
                nuevoPago.Monto.Moneda,
                nuevoPago.Destinatario.ToString(),
                nuevoPago.Fecha,
                desembolso.Periodo.Valor),
            request.OperationId,
            ahoraUtc);

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        }
        catch (ExcepcionDeDominio ex) when (ex.Codigo is "CONCURRENCIA_BECA" or "FALLO_PERSISTENCIA_DECISION")
        {
            var actual = await repositorio.ObtenerPorIdAsync(beca.Id, cancellationToken);
            if (actual?.Estado == EstadoBeca.Revocada)
            {
                throw new ExcepcionDeDominio(MensajesBeca.BecaRevocadaNoConfirmaDesembolso, "BECA_REVOCADA");
            }

            if (actual?.Estado == EstadoBeca.Suspendida)
            {
                throw new ExcepcionDeDominio(MensajesBeca.DesembolsosEnPausa, "BECA_SUSPENDIDA");
            }

            if (actual?.Estado == EstadoBeca.Concluida)
            {
                throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaConcluida, "BECA_CONCLUIDA");
            }

            if (actual?.Estado == EstadoBeca.Inactiva)
            {
                throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaInactiva, "BECA_INACTIVA");
            }

            if (actual?.Desembolsos.FirstOrDefault(d => d.Id == request.DesembolsoId)?.Estado == EstadoDesembolso.Pagado)
            {
                throw new ExcepcionDeDominio(MensajesBeca.DesembolsoYaConfirmado, "DESEMBOLSO_YA_CONFIRMADO");
            }

            throw new ExcepcionDeDominio(MensajesBeca.ConfirmacionFallidaTrasCodigo, "CONFIRMACION_NO_COMPLETADA");
        }

        beca.LimpiarEventos();

        return new DesembolsoResueltoRespuesta(
            request.DesembolsoId,
            nuevoPago.Id,
            "PAGADO",
            request.OperationId,
            nuevoPago.DescripcionResolucion,
            nuevoPago.ConfirmadoPorNombre,
            nuevoPago.ConfirmadoEnUtc,
            beca.Version);
    }

    private async Task ExigirDentroDelPresupuestoAsync(Guid programaId, decimal montoPago, CancellationToken ct)
    {
        var estado = await presupuestoPrograma.ObtenerAsync(programaId, ct);
        if (estado is { PresupuestoAprobado: { } aprobado } &&
            estado.TotalDesembolsadoPrograma + montoPago > aprobado)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ExcedePresupuestoPrograma, "EXCEDE_PRESUPUESTO_PROGRAMA");
        }
    }
}
