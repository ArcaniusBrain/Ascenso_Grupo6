using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

/// <summary>
/// Sección socioeconómica del perfil vivo del postulante, tolerante a guardado parcial (HU-01.1, C16, DDD §9b).
/// </summary>
public sealed record DatosSocioeconomicos
{
    public const string MonedaPorDefecto = "USD";

    public decimal? IngresoFamiliar { get; private set; }
    public string MonedaIngreso { get; private set; } = MonedaPorDefecto;
    public int? ComposicionFamiliar { get; private set; }

    public bool EstaCompleto =>
        IngresoFamiliar.HasValue &&
        ComposicionFamiliar.HasValue;

    public static DatosSocioeconomicos Vacio => new(null, MonedaPorDefecto, null);

    private DatosSocioeconomicos()
    {
    }

    public DatosSocioeconomicos(
        decimal? ingresoFamiliar,
        string? monedaIngreso,
        int? composicionFamiliar)
    {
        if (ingresoFamiliar.HasValue && ingresoFamiliar.Value < 0m)
        {
            throw new ExcepcionDeDominio(
                "El ingreso familiar declarado no puede ser negativo.",
                "INGRESO_FAMILIAR_INVALIDO");
        }

        if (composicionFamiliar.HasValue && composicionFamiliar.Value < 1)
        {
            throw new ExcepcionDeDominio(
                "La composición familiar debe ser de al menos 1 persona.",
                "COMPOSICION_FAMILIAR_INVALIDA");
        }

        var moneda = string.IsNullOrWhiteSpace(monedaIngreso)
            ? MonedaPorDefecto
            : monedaIngreso.Trim().ToUpperInvariant();

        if (moneda.Length > 10)
        {
            throw new ExcepcionDeDominio(
                "El código de moneda del ingreso familiar no es válido.",
                "MONEDA_INGRESO_INVALIDA");
        }

        IngresoFamiliar = ingresoFamiliar;
        MonedaIngreso = moneda;
        ComposicionFamiliar = composicionFamiliar;
    }
}
