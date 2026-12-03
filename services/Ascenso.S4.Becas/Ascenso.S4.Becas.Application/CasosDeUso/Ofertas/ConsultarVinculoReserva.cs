using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

/// <summary>
/// Consulta autoritativa para conciliación segura S2 -> S4 de reservas sin vincular (ADR-26 / C19).
/// </summary>
public sealed record ConsultarVinculoReservaQuery(Guid ReservaId) : IRequest<EstadoVinculoReservaDto>;

public sealed class ConsultarVinculoReservaHandler(
    IOfertaRepository ofertas,
    IRelojNegocio reloj) : IRequestHandler<ConsultarVinculoReservaQuery, EstadoVinculoReservaDto>
{
    public async Task<EstadoVinculoReservaDto> Handle(
        ConsultarVinculoReservaQuery request,
        CancellationToken cancellationToken)
    {
        var oferta = await ofertas.ObtenerPorReservaIdAsync(request.ReservaId, cancellationToken);

        return new EstadoVinculoReservaDto(
            request.ReservaId,
            ExisteVinculo: oferta is not null,
            TipoVinculo: oferta is not null ? "OFERTA" : "NINGUNO",
            RecursoId: oferta?.Id,
            ConsultadoEnUtc: reloj.AhoraUtc);
    }
}
