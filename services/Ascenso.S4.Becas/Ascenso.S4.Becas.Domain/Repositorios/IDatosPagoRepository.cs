using Ascenso.S4.Becas.Domain.Agregados;

namespace Ascenso.S4.Becas.Domain.Repositorios;

/// <summary>Repositorio del agregado raíz <see cref="DatosPago"/> y su bitácora de lectura (DDD_v3.3 §11a, DDD-12).</summary>
public interface IDatosPagoRepository
{
    Task<DatosPago?> ObtenerPorBecarioAsync(Guid becarioId, CancellationToken ct = default);

    Task AgregarAsync(DatosPago datosPago, CancellationToken ct = default);

    Task AgregarConsultaAsync(ConsultaDatosPago consulta, CancellationToken ct = default);
}
