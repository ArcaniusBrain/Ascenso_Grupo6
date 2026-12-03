using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Domain.Repositorios;

/// <summary>Repositorio de <see cref="Oferta"/> en el schema s4_becas (DDD_v3.3 §11a).</summary>
public interface IOfertaRepository
{
    Task<Oferta?> ObtenerPorIdAsync(Guid ofertaId, CancellationToken ct = default);

    Task<Oferta?> ObtenerPorReservaIdAsync(Guid reservaId, CancellationToken ct = default);

    Task<bool> ExisteAceptacionConOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default);

    Task<bool> ExistePendientePorPostulacionAsync(Guid postulacionId, Guid cicloId, CancellationToken ct = default);

    Task<Oferta?> ObtenerEmitidaPorOperacionAsync(Guid postulacionId, Guid operationId, CancellationToken ct = default);

    Task<IReadOnlyList<Oferta>> ListarPendientesVencidasAsync(DateOnly fechaCorteUtcMinus4, CancellationToken ct = default);

    void Agregar(Oferta oferta);
}
