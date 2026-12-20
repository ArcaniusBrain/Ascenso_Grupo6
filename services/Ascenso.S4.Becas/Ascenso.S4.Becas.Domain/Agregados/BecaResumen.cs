using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Lecturas del resumen de la beca (HU-17.2, HU-18.1, HU-21.1; design §5 de preparar-base-frontend-becas).
/// No cambian el estado del agregado.
/// </summary>
public sealed partial class Beca
{
    /// <summary>Periodo vigente de la beca: el del tramo más reciente (mismo orden que <see cref="MontoRenovacion"/>).</summary>
    public CodigoPeriodo? PeriodoVigente() =>
        _tramos
            .OrderByDescending(t => t.Periodo.Valor, StringComparer.Ordinal)
            .FirstOrDefault()?
            .Periodo;

    /// <summary>
    /// Periodos de la beca, del primero al último. La beca nace con todos sus tramos (R32), así que el último no es
    /// necesariamente el periodo en curso: quien conoce el calendario (S2) elige cuál mostrar.
    /// </summary>
    public IReadOnlyList<string> PeriodosOrdenados() =>
        _tramos
            .Select(t => t.Periodo.Valor)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

    /// <summary>Monto aprobado de la beca: la suma de los montos de todos sus tramos. Es nulo si no tiene tramos.</summary>
    public Dinero? MontoAprobadoTotal()
    {
        Dinero? total = null;
        foreach (var tramo in _tramos)
        {
            total = total is null ? tramo.MontoAprobado : total.Sumar(tramo.MontoAprobado);
        }

        return total;
    }
}
