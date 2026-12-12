using System.Text.Json;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;

/// <summary>
/// Paso 1 de HU-20.1: registra un desembolso efectivamente realizado, dejándolo pendiente de confirmación OTP.
/// </summary>
public sealed record RegistrarPagoCommand(
    ActorActual? Actor,
    Guid BecaId,
    Guid DesembolsoId,
    DateOnly Fecha,
    decimal Monto,
    string? Moneda,
    string? Metodo,
    string? Destinatario,
    Guid? OperationId = null) : IRequest<PagoRegistradoRespuesta>;

public sealed class RegistrarPagoHandler(
    IBecaRepository repositorio,
    IUnidadTrabajoBecas unidadTrabajo,
    IRelojNegocio reloj)
    : IRequestHandler<RegistrarPagoCommand, PagoRegistradoRespuesta>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<PagoRegistradoRespuesta> Handle(
        RegistrarPagoCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(request.Actor);
        var beca = await GestionBecaComun.CargarBecaAsync(repositorio, request.BecaId, cancellationToken);
        PoliticaAutorizacionCalendarioDesembolsos.ExigirFinanzasParaEditar(request.Actor, beca.ProgramaId);

        var operationId = request.OperationId is { } op && op != Guid.Empty ? op : Guid.NewGuid();
        if (request.OperationId is { } opExistente &&
            opExistente != Guid.Empty &&
            await repositorio.ExisteDecisionConOperacionAsync(
                TipoDecision.PAGO_REGISTRADO,
                TipoSujeto.BECA,
                beca.Id,
                opExistente,
                cancellationToken))
        {
            var desembolsoPrevio = beca.Desembolsos.FirstOrDefault(d => d.Id == request.DesembolsoId);
            var pagoPrevio = desembolsoPrevio?.Pagos.LastOrDefault();
            if (pagoPrevio is not null)
            {
                return new PagoRegistradoRespuesta(
                    pagoPrevio.Id,
                    request.DesembolsoId,
                    beca.Id,
                    pagoPrevio.Estado.ToString(),
                    pagoPrevio.Monto.Cantidad,
                    pagoPrevio.Monto.Moneda,
                    pagoPrevio.Destinatario.ToString(),
                    pagoPrevio.Fecha,
                    beca.Version);
            }
        }

        var destinatario = DestinatarioPagoHelper.Parsear(request.Destinatario);
        var moneda = string.IsNullOrWhiteSpace(request.Moneda)
            ? beca.Desembolsos.FirstOrDefault(d => d.Id == request.DesembolsoId)?.Monto.Moneda ?? "USD"
            : request.Moneda.Trim().ToUpperInvariant();

        var actor = request.Actor!;
        var ahoraUtc = reloj.AhoraUtc;
        var estadoAnterior = beca.Desembolsos.FirstOrDefault(d => d.Id == request.DesembolsoId)?.Estado;

        var pago = beca.RegistrarPago(
            request.DesembolsoId,
            request.Fecha,
            new Dinero(request.Monto, moneda),
            request.Metodo,
            destinatario,
            actor.UsuarioId,
            DestinatarioPagoHelper.NombreActor(actor),
            ahoraUtc);

        var registro = RegistroDecision.Crear(
            TipoDecision.PAGO_REGISTRADO,
            SujetoRef.DesdeGuid(TipoSujeto.BECA, beca.Id),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            $"Pago registrado pendiente de confirmación para desembolso {request.DesembolsoId}",
            GestionBecaComun.ServicioOrigen,
            operationId,
            programaId: beca.ProgramaId,
            propietarioUsuarioId: beca.PostulanteId,
            estadoAnterior: estadoAnterior?.ToString(),
            estadoNuevo: pago.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    desembolsoId = request.DesembolsoId,
                    pagoId = pago.Id,
                    monto = pago.Monto.Cantidad,
                    moneda = pago.Monto.Moneda,
                    metodo = pago.Metodo,
                    destinatario = pago.Destinatario.ToString(),
                    fecha = pago.Fecha
                },
                JsonOptions));

        try
        {
            await unidadTrabajo.ConfirmarDecisionAsync(registro, [], cancellationToken);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ConflictoConcurrenciaCalendario, "CONCURRENCIA_BECA");
        }

        beca.LimpiarEventos();

        return new PagoRegistradoRespuesta(
            pago.Id,
            request.DesembolsoId,
            beca.Id,
            pago.Estado.ToString(),
            pago.Monto.Cantidad,
            pago.Monto.Moneda,
            pago.Destinatario.ToString(),
            pago.Fecha,
            beca.Version);
    }
}
