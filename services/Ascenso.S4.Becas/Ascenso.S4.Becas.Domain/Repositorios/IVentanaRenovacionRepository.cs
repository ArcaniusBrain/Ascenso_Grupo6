using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Repositorios;

/// <summary>Repositorio del agregado <see cref="VentanaRenovacion"/> (DDD_v3.3 §11a, §19, RF-26).</summary>
public interface IVentanaRenovacionRepository
{
    Task<VentanaRenovacion?> ObtenerPorIdAsync(Guid ventanaId, CancellationToken ct = default);

    Task<VentanaRenovacion?> ObtenerPorProgramaYPeriodoAsync(Guid programaId, CodigoPeriodo periodo, CancellationToken ct = default);

    /// <summary>
    /// Ventana "vigente" del programa para el becario (HU-26.1 E3, E9): la abierta ahora; si no hay, la próxima por
    /// abrir; si no, la última cerrada. Nula si el programa no tiene ventanas.
    /// </summary>
    Task<VentanaRenovacion?> ObtenerVigenteDelProgramaAsync(Guid programaId, DateTimeOffset ahoraUtc, CancellationToken ct = default);

    /// <summary>
    /// Guarda una ventana nueva. Si otra ventana del mismo programa y periodo se guardó antes (índice único), lanza
    /// <c>ExcepcionDeDominio</c> con el código <c>VENTANA_YA_DEFINIDA</c> (HU-26.1 FA-2).
    /// </summary>
    Task GuardarNuevaAsync(VentanaRenovacion ventana, CancellationToken ct = default);
}
