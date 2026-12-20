using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;

/// <summary>
/// Repositorio del agregado ReporteAcademico (DDD_v3.3 §12). Append-only: solo agrega y consulta;
/// no ofrece actualizar ni eliminar (HU-24.2 Escenario 5).
/// </summary>
public interface IReporteAcademicoRepository
{
    Task<ReporteAcademico?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<ReporteAcademico>> ListarPorBecaAsync(Guid becaId, CancellationToken ct = default);

    /// <summary>Indica si la beca ya tiene un reporte recibido por API para el periodo (HU-24.3 FA-5).</summary>
    Task<bool> ExisteDeApiAsync(Guid becaId, CodigoPeriodo periodo, CancellationToken ct = default);

    Task AgregarAsync(ReporteAcademico reporte, CancellationToken ct = default);
}
