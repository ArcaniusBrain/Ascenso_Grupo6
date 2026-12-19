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
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;

/// <summary>
/// Paso 2 de HU-20.1: confirma un pago registrado validando OTP en S1, presupuesto del programa y versión de Beca.
/// </summary>
public sealed record ConfirmarPagoCommand(
    ActorActual? Actor,
    Guid BecaId,
    Guid DesembolsoId,
    Guid? PagoId,
    Guid ChallengeId,
    string? Codigo,
    Guid OperationId) : IRequest<PagoConfirmadoRespuesta>;

public sealed class ConfirmarPagoHandler(
    IBecaRepository repositorio,
    IConsultaPresupuestoProgramaDesembolso presupuestoPrograma,
    IValidadorOtp validadorOtp,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
    : IRequestHandler<ConfirmarPagoCommand, PagoConfirmadoRespuesta>
{
    public const string NombreEventoIntegracion = "PagoConfirmado.v1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<PagoConfirmadoRespuesta> Handle(
        ConfirmarPagoCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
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
            var pagoYaConfirmado = beca.Desembolsos
                .FirstOrDefault(d => d.Id == request.DesembolsoId)?
                .Pagos.LastOrDefault(p => p.Estado == EstadoPago.Confirmado);

            if (pagoYaConfirmado is not null)
            {
                return new PagoConfirmadoRespuesta(pagoYaConfirmado.Id, request.DesembolsoId, "CONFIRMADO", beca.Version);
            }
        }

        // Prevalidación antes de consumir OTP en S1 (R42): estado de beca, no doble pago, monto tramo y presupuesto programa.
        var (_, pagoPrevalidado) = beca.ValidarConfirmacionPago(request.DesembolsoId, request.PagoId);
        await ExigirDentroDelPresupuestoAsync(beca.ProgramaId, pagoPrevalidado.Monto.Cantidad, cancellationToken);

        if (request.ChallengeId == Guid.Empty || string.IsNullOrWhiteSpace(request.Codigo))
        {
            throw new ExcepcionDeDominio(MensajesBeca.CodigoConfirmacionDesembolsoNoValido, ErroresOtp.CodigoInvalido);
        }

        var actor = request.Actor!;
        try
        {
            await validadorOtp.ValidarYConsumirAsync(
                actor.UsuarioId,
                TipoOperacionSensible.CONFIRMAR_PAGO,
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

        // Revalidar presupuesto tras el llamado externo (defensa ante concurrencia entre becas del mismo programa).
        await ExigirDentroDelPresupuestoAsync(beca.ProgramaId, pagoPrevalidado.Monto.Cantidad, cancellationToken);

        var ahoraUtc = reloj.AhoraUtc;
        var pago = beca.ConfirmarPago(
            request.DesembolsoId,
            request.PagoId,
            actor.UsuarioId,
            DestinatarioPagoHelper.NombreActor(actor),
            ahoraUtc);

        var registro = RegistroDecision.Crear(
            TipoDecision.PAGO_CONFIRMADO,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            $"Confirmación de desembolso {request.DesembolsoId} por {pago.Monto.Cantidad} {pago.Monto.Moneda}",
            GestionBecaComun.ServicioOrigen,
            request.OperationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: EstadoPago.Registrado.ToString(),
            estadoNuevo: EstadoPago.Confirmado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    desembolsoId = request.DesembolsoId,
                    pagoId = pago.Id,
                    monto = pago.Monto.Cantidad,
                    moneda = pago.Monto.Moneda,
                    destinatario = pago.Destinatario.ToString(),
                    fecha = pago.Fecha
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
                pago.Id,
                pago.Monto.Cantidad,
                pago.Monto.Moneda,
                pago.Destinatario.ToString(),
                pago.Fecha,
                beca.Desembolsos.FirstOrDefault(d => d.Id == request.DesembolsoId)?.Periodo.Valor),
            request.OperationId,
            ahoraUtc);

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        }
        catch (ExcepcionDeDominio ex) when (ex.Codigo is "CONCURRENCIA_BECA" or "FALLO_PERSISTENCIA_DECISION")
        {
            var actual = await repositorio.ObtenerPorIdAsync(request.BecaId, cancellationToken);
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
        return new PagoConfirmadoRespuesta(pago.Id, request.DesembolsoId, "CONFIRMADO", beca.Version);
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
