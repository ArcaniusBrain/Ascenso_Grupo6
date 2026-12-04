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

/// <summary>Comando interno ejecutado por el proceso programado para expirar ofertas vencidas (HU-15.2).</summary>
public sealed record ExpirarOfertasVencidasCommand : IRequest<ResultadoExpiracionOfertas>;

/// <summary>
/// Expira ofertas pendientes vencidas después de las 23:59 (UTC-4), una transacción por agregado,
/// protegiendo la consistencia frente a respuestas simultáneas por <c>Version</c> (HU-15.2 Escenario 5).
/// </summary>
public sealed class ExpirarOfertasVencidasHandler(
    IOfertaRepository ofertas,
    IUnidadTrabajoOfertas unidadTrabajo,
    IClienteReservasS2 clienteReservas,
    IRelojNegocio reloj) : IRequestHandler<ExpirarOfertasVencidasCommand, ResultadoExpiracionOfertas>
{
    public const string NombreEventoOfertaExpirada = "OfertaExpirada.v1";

    public async Task<ResultadoExpiracionOfertas> Handle(
        ExpirarOfertasVencidasCommand request,
        CancellationToken cancellationToken)
    {
        var ahoraUtc = reloj.AhoraUtc;
        var candidatas = await ofertas.ListarPendientesVencidasAsync(reloj.HoyCaracas, cancellationToken);

        var expiradas = 0;
        var omitidas = 0;
        var liberacionesFallidas = 0;

        foreach (var candidata in candidatas)
        {
            var oferta = await ofertas.ObtenerPorIdAsync(candidata.Id, cancellationToken);
            if (oferta is null || oferta.Estado != EstadoOferta.Pendiente || !oferta.FechaLimite.Vencida(ahoraUtc))
            {
                continue;
            }

            oferta.Expirar(ahoraUtc);

            var correlationId = Guid.NewGuid();
            var registro = RegistroDecision.CrearAutomatica(
                TipoDecision.OFERTA_EXPIRADA,
                SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, oferta.PostulacionId),
                ahoraUtc,
                MensajesOferta.MotivoOfertaExpirada,
                OfertasComun.ServicioOrigen,
                correlationId,
                programaId: oferta.ProgramaId,
                propietarioUsuarioId: oferta.PostulanteId,
                estadoAnterior: EstadoOferta.Pendiente.ToString(),
                estadoNuevo: EstadoOferta.Expirada.ToString());

            var evento = new EventoIntegracionSaliente(
                NombreEventoOfertaExpirada,
                SchemaVersion: 1,
                AggregateId: oferta.Id,
                Payload: new OfertaExpiradaV1(
                    oferta.Id,
                    oferta.ReservaId,
                    oferta.PostulacionId,
                    oferta.ProgramaId,
                    oferta.CicloId,
                    oferta.MontoTotal.Cantidad,
                    oferta.Monto.Moneda),
                CorrelationId: correlationId,
                OccurredAtUtc: ahoraUtc);

            try
            {
                await unidadTrabajo.ConfirmarDecisionAsync(registro, [evento], cancellationToken);
                expiradas++;
            }
            catch (ExcepcionDeDominio ex) when (ex.Codigo is "CONCURRENCIA_OFERTA" or "CONCURRENCIA_BECA")
            {
                // Otra operación simultánea (aceptación o rechazo) ganó la carrera sobre esta oferta (HU-15.2 E5).
                omitidas++;
                continue;
            }

            try
            {
                await clienteReservas.LiberarReservaAsync(
                    oferta.ReservaId,
                    DeterministicoExpiracion(oferta.Id),
                    "EXPIRACION",
                    cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // La expiración local y OfertaExpiradaV1 en Outbox quedan firmes; S2 puede liberar vía evento.
                liberacionesFallidas++;
            }
        }

        return new ResultadoExpiracionOfertas(expiradas, omitidas, liberacionesFallidas);
    }

    private static Guid DeterministicoExpiracion(Guid ofertaId)
    {
        Span<byte> bytes = stackalloc byte[16];
        ofertaId.TryWriteBytes(bytes);
        bytes[15] ^= 0xE1;
        return new Guid(bytes);
    }
}

/// <summary>
/// Trabajo recurrente invocado por Hangfire desde Infrastructure (HU-15.2).
/// No depende de Hangfire; delega al handler de expiración de Application.
/// </summary>
public sealed class ExpirarOfertasVencidasJob(ISender sender)
{
    public Task<ResultadoExpiracionOfertas> EjecutarAsync(CancellationToken ct = default) =>
        sender.Send(new ExpirarOfertasVencidasCommand(), ct);
}
