using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

/// <summary>Rechazar formalmente una oferta pendiente y vigente (RF-16, HU-16.2, sin OTP).</summary>
public sealed record RechazarOfertaCommand(
    ActorActual? Actor,
    Guid OfertaId,
    string? Justificacion,
    Guid? CorrelationId = null) : IRequest<ResultadoOperacionOferta>;

/// <summary>
/// Handler del flujo de rechazo de oferta (HU-16.2, DDD_v3.3 §11a, RF-35):
/// registra la decisión inmutable y publica OfertaRechazada.v1 vía Outbox para que S3 retire
/// la postulación / sugiera lista de espera y S2 libere la reserva y el cupo.
/// </summary>
public sealed class RechazarOfertaHandler(
    IOfertaRepository ofertas,
    IUnidadTrabajoOfertas unidadTrabajo,
    IRelojNegocio reloj) : IRequestHandler<RechazarOfertaCommand, ResultadoOperacionOferta>
{
    public const string EventoOfertaRechazada = "OfertaRechazada.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ResultadoOperacionOferta> Handle(RechazarOfertaCommand request, CancellationToken cancellationToken)
    {
        if (request.Actor is null || request.Actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        var oferta = await OfertasComun.CargarOfertaAsync(ofertas, request.OfertaId, cancellationToken);
        OfertasComun.ExigirTitular(request.Actor, oferta.PostulanteId);

        if (string.IsNullOrWhiteSpace(request.Justificacion) || request.Justificacion.Trim().Length < 3)
        {
            throw new ExcepcionDeDominio(
                "La justificación del rechazo debe tener al menos 3 caracteres.",
                "JUSTIFICACION_RECHAZO_INVALIDA");
        }

        var actor = request.Actor!;
        var ahoraUtc = reloj.AhoraUtc;
        var correlationId = OfertasComun.ResolverCorrelationId(request.CorrelationId);
        var estadoAnterior = oferta.Estado;

        oferta.Rechazar(ahoraUtc);

        var motivo = request.Justificacion.Trim();
        var registro = RegistroDecision.Crear(
            TipoDecision.OFERTA_RECHAZADA,
            SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, oferta.PostulacionId),
            ActorDecision.Usuario(actor.UsuarioId, actor.Rol),
            ahoraUtc,
            motivo,
            OfertasComun.ServicioOrigen,
            correlationId,
            programaId: oferta.ProgramaId,
            propietarioUsuarioId: oferta.PostulanteId,
            estadoAnterior: estadoAnterior.ToString(),
            estadoNuevo: oferta.Estado.ToString(),
            datosJson: JsonSerializer.Serialize(
                new
                {
                    ofertaId = oferta.Id,
                    reservaId = oferta.ReservaId,
                    montoLiberado = oferta.MontoTotal.Cantidad,
                    moneda = oferta.Monto.Moneda
                },
                JsonOptions));

        var evento = new EventoIntegracionSaliente(
            EventoOfertaRechazada,
            SchemaVersion: 1,
            AggregateId: oferta.Id,
            Payload: new OfertaRechazadaV1(
                oferta.Id,
                oferta.ReservaId,
                oferta.PostulacionId,
                oferta.ProgramaId,
                oferta.CicloId,
                oferta.MontoTotal.Cantidad,
                oferta.Monto.Moneda),
            correlationId,
            ahoraUtc);

        await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
        oferta.LimpiarEventos();

        return new ResultadoOperacionOferta(oferta.Id, oferta.Estado.ToString(), correlationId, oferta.Version);
    }
}
