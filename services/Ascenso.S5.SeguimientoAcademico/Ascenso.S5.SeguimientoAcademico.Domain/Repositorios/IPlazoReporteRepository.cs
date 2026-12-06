using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;

/// <summary>Repositorio del agregado PlazoReporte (DDD_v3.3 §12).</summary>
public interface IPlazoReporteRepository
{
    Task<PlazoReporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    Task<PlazoReporte?> ObtenerPorProgramaYPeriodoAsync(Guid programaId, CodigoPeriodo periodo, CancellationToken ct = default);

    Task AgregarAsync(PlazoReporte plazo, CancellationToken ct = default);
}
