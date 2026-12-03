using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Domain.Repositorios;

/// <summary>Acceso para crear de forma idempotente la <see cref="Beca"/> a partir de una oferta aceptada.</summary>
public interface IBecaPorOfertaRepository
{
    Task<Beca?> ObtenerPorOfertaIdAsync(Guid ofertaId, CancellationToken ct = default);

    void Agregar(Beca beca);
}
