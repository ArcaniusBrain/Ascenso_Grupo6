namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Máquina de estados explícita de la beca (ADR-08, DDD_v3.3 §15.2): cada estado acepta solo sus transiciones.
/// Los métodos de <see cref="Beca"/> la consultan antes de cambiar de estado; RF-22, RF-26 y RF-27
/// agregan aquí sus métodos sin tocar la tabla.
/// </summary>
public static class TransicionesBeca
{
    private static readonly IReadOnlySet<(EstadoBeca Origen, EstadoBeca Destino)> Permitidas =
        new HashSet<(EstadoBeca, EstadoBeca)>
        {
            (EstadoBeca.Otorgada, EstadoBeca.Activa),
            (EstadoBeca.Activa, EstadoBeca.Suspendida),
            (EstadoBeca.Suspendida, EstadoBeca.Activa),
            (EstadoBeca.Suspendida, EstadoBeca.Inactiva),
            (EstadoBeca.Suspendida, EstadoBeca.Revocada),
            (EstadoBeca.Activa, EstadoBeca.Renovada),
            (EstadoBeca.Renovada, EstadoBeca.Activa),
            (EstadoBeca.Activa, EstadoBeca.Inactiva),
            (EstadoBeca.Inactiva, EstadoBeca.Activa),
            (EstadoBeca.Inactiva, EstadoBeca.Concluida),
            (EstadoBeca.Inactiva, EstadoBeca.Revocada),
            (EstadoBeca.Activa, EstadoBeca.Concluida),
            (EstadoBeca.Activa, EstadoBeca.Revocada)
        };

    public static bool Permite(EstadoBeca origen, EstadoBeca destino) => Permitidas.Contains((origen, destino));

    public static bool EsFinal(EstadoBeca estado) => estado is EstadoBeca.Concluida or EstadoBeca.Revocada;
}
