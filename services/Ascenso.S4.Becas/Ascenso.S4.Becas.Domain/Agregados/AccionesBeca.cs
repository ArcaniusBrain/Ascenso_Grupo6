namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>Acciones de ciclo de vida que el coordinador puede ofrecer sobre una beca (RF-21, RF-22, RF-27).</summary>
public enum AccionBeca
{
    Suspender,
    Reanudar,
    Revocar,
    ReactivarTrasPausa
}

/// <summary>
/// Disponibilidad de una acción sobre la beca y, si no está disponible, el motivo que se muestra
/// (HU-21.1 Escenarios 4 y 8, HU-21.2 Escenarios 3, 4 y 5).
/// </summary>
public sealed record AccionBecaDisponible(AccionBeca Accion, bool Disponible, string? MotivoNoDisponible);
