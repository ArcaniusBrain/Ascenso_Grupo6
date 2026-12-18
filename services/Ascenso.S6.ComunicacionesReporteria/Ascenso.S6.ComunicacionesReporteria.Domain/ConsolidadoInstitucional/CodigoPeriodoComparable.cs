using System.Globalization;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;

/// <summary>
/// Código de periodo académico con orden cronológico (HU-34.1, design D4). Usa la misma regla de orden que el
/// calendario de S2 (C15): compara numéricamente los segmentos separados por '-' o '/', de modo que 2025-2 va
/// antes que 2026-1 y 2026-2 antes que 2026-10. El formato lo valida <see cref="CodigoPeriodo"/> del Shared Kernel.
/// </summary>
public sealed class CodigoPeriodoComparable : IComparable<CodigoPeriodoComparable>, IEquatable<CodigoPeriodoComparable>
{
    private readonly string[] _segmentos;

    private CodigoPeriodoComparable(CodigoPeriodo codigo)
    {
        Valor = codigo.Valor;
        _segmentos = Valor.Split(['-', '/'], StringSplitOptions.RemoveEmptyEntries);
    }

    public string Valor { get; }

    /// <summary>Crea el código; lanza <c>CODIGO_PERIODO_INVALIDO</c> si está vacío o supera 20 caracteres.</summary>
    public static CodigoPeriodoComparable Crear(string valor) => new(new CodigoPeriodo(valor));

    public static bool TryCrear(string? valor, out CodigoPeriodoComparable? codigo)
    {
        codigo = null;
        var limpio = (valor ?? string.Empty).Trim();
        if (limpio.Length == 0 || limpio.Length > 20)
        {
            return false;
        }

        codigo = Crear(limpio);
        return true;
    }

    public int CompareTo(CodigoPeriodoComparable? otro)
    {
        if (otro is null) return 1;

        var longitudMin = Math.Min(_segmentos.Length, otro._segmentos.Length);
        for (var i = 0; i < longitudMin; i++)
        {
            var esNumX = int.TryParse(_segmentos[i], NumberStyles.None, CultureInfo.InvariantCulture, out var numX);
            var esNumY = int.TryParse(otro._segmentos[i], NumberStyles.None, CultureInfo.InvariantCulture, out var numY);

            var cmp = esNumX && esNumY
                ? numX.CompareTo(numY)
                : string.Compare(_segmentos[i], otro._segmentos[i], StringComparison.OrdinalIgnoreCase);

            if (cmp != 0) return cmp;
        }

        return _segmentos.Length != otro._segmentos.Length
            ? _segmentos.Length.CompareTo(otro._segmentos.Length)
            : string.Compare(Valor, otro.Valor, StringComparison.OrdinalIgnoreCase);
    }

    public bool Equals(CodigoPeriodoComparable? otro) => otro is not null && CompareTo(otro) == 0;

    public override bool Equals(object? obj) => obj is CodigoPeriodoComparable otro && Equals(otro);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Valor);

    public override string ToString() => Valor;
}
