using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

/// <summary>
/// Consulta autoritativa para conciliación segura S2 -> S4 de reservas sin vincular (ADR-26 / C19): ofertas y
/// solicitudes de renovación con reserva propia (RF-26).
/// </summary>
public sealed record ConsultarVinculoReservaQuery(Guid ReservaId) : IRequest<EstadoVinculoReservaDto>;

public sealed class ConsultarVinculoReservaHandler(
    IOfertaRepository ofertas,
    IBecaRepository becas,
    IRelojNegocio reloj) : IRequestHandler<ConsultarVinculoReservaQuery, EstadoVinculoReservaDto>
{
    public async Task<EstadoVinculoReservaDto> Handle(
        ConsultarVinculoReservaQuery request,
        CancellationToken cancellationToken)
    {
        var oferta = await ofertas.ObtenerPorReservaIdAsync(request.ReservaId, cancellationToken);
        if (oferta is not null)
        {
            return new EstadoVinculoReservaDto(
                request.ReservaId,
                ExisteVinculo: true,
                TipoVinculo: "OFERTA",
                RecursoId: oferta.Id,
                ConsultadoEnUtc: reloj.AhoraUtc);
        }

        // RF-26: reservas de renovaciones que exceden la duración original de la beca (las únicas con reserva propia).
        var beca = await becas.ObtenerPorReservaRenovacionAsync(request.ReservaId, cancellationToken);
        var solicitud = beca?.SolicitudesRenovacion.FirstOrDefault(s => s.ReservaId == request.ReservaId);

        return new EstadoVinculoReservaDto(
            request.ReservaId,
            ExisteVinculo: solicitud is not null,
            TipoVinculo: solicitud is not null ? "SOLICITUD_RENOVACION" : "NINGUNO",
            RecursoId: solicitud?.Id,
            ConsultadoEnUtc: reloj.AhoraUtc);
    }
}
