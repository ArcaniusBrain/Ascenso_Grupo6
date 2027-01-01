using System.Globalization;
using System.Text.Json;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S2.CatalogoFondos.Domain.Agregados;

/// <summary>
/// Criterio individual de la plantilla de rúbrica de evaluación de un programa (RF-07 · HU-07.1).
/// </summary>
public sealed record CriterioRubricaPrograma(
    Guid Id,
    string Nombre,
    decimal Peso,
    decimal Minimo,
    decimal Maximo);

/// <summary>
/// Value Object de la plantilla de rúbrica vigente de un programa en S2 (DDD v3.3 §8, RF-07 · HU-07.1).
/// Valida criterios con nombre, rango mínimo menor que máximo y suma exacta de pesos al 100 %.
/// </summary>
public sealed record RubricaPrograma
{
    public const string MensajeSinCriterios = "La rúbrica debe tener al menos un criterio.";
    public const string MensajeNombreCriterioObligatorio = "El criterio necesita un nombre.";
    public const string MensajeRangoInvalido = "El valor mínimo del rango debe ser menor que el máximo.";
    public const string MensajePesoInvalido = "El peso de cada criterio debe ser mayor que cero y hasta 100 %.";
    public const string MensajeUmbralInvalido = "El umbral de discrepancia no puede ser negativo.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly List<CriterioRubricaPrograma> _criterios = [];

    public int Version { get; private set; }
    public string? MetodoConsolidacion { get; private set; }
    public decimal? UmbralDiscrepancia { get; private set; }
    public DateTimeOffset ActualizadaEnUtc { get; private set; }
    public IReadOnlyList<CriterioRubricaPrograma> Criterios => _criterios.AsReadOnly();

    private RubricaPrograma()
    {
    }

    private RubricaPrograma(
        int version,
        IEnumerable<CriterioRubricaPrograma> criterios,
        string? metodoConsolidacion,
        decimal? umbralDiscrepancia,
        DateTimeOffset actualizadaEnUtc)
    {
        Version = version;
        _criterios.AddRange(criterios);
        MetodoConsolidacion = metodoConsolidacion;
        UmbralDiscrepancia = umbralDiscrepancia;
        ActualizadaEnUtc = actualizadaEnUtc;
    }

    public static RubricaPrograma Crear(
        int version,
        IEnumerable<CriterioRubricaPrograma>? criterios,
        string? metodoConsolidacion,
        decimal? umbralDiscrepancia,
        DateTimeOffset actualizadaEnUtc)
    {
        if (version <= 0)
        {
            throw new ExcepcionDeDominio("La versión de la rúbrica debe ser mayor que cero.", "VERSION_RUBRICA_INVALIDA");
        }

        var entrada = criterios?.ToList() ?? [];
        if (entrada.Count == 0)
        {
            throw new ExcepcionDeDominio(MensajeSinCriterios, "RUBRICA_SIN_CRITERIOS");
        }

        if (umbralDiscrepancia.HasValue && umbralDiscrepancia.Value < 0)
        {
            throw new ExcepcionDeDominio(MensajeUmbralInvalido, "UMBRAL_RUBRICA_INVALIDO");
        }

        var ids = new HashSet<Guid>();
        var normalizados = new List<CriterioRubricaPrograma>(entrada.Count);

        foreach (var item in entrada)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Nombre))
            {
                throw new ExcepcionDeDominio(MensajeNombreCriterioObligatorio, "CRITERIO_NOMBRE_OBLIGATORIO");
            }

            if (item.Minimo >= item.Maximo)
            {
                throw new ExcepcionDeDominio(MensajeRangoInvalido, "RANGO_CRITERIO_INVALIDO");
            }

            if (item.Peso <= 0 || item.Peso > 100)
            {
                throw new ExcepcionDeDominio(MensajePesoInvalido, "PESO_CRITERIO_INVALIDO");
            }

            var criterioId = item.Id == Guid.Empty ? Guid.NewGuid() : item.Id;
            if (!ids.Add(criterioId))
            {
                throw new ExcepcionDeDominio("Los criterios de la rúbrica no pueden repetir identificador.", "CRITERIO_DUPLICADO");
            }

            normalizados.Add(new CriterioRubricaPrograma(
                criterioId,
                item.Nombre.Trim(),
                item.Peso,
                item.Minimo,
                item.Maximo));
        }

        var suma = normalizados.Sum(c => c.Peso);
        if (suma != 100m)
        {
            throw new ExcepcionDeDominio(
                $"Los pesos suman {FormatearPorcentaje(suma)} %. Deben sumar 100 %.",
                "PESOS_RUBRICA_INVALIDOS");
        }

        var metodoLimpio = string.IsNullOrWhiteSpace(metodoConsolidacion)
            ? null
            : metodoConsolidacion.Trim().ToUpperInvariant();

        return new RubricaPrograma(version, normalizados, metodoLimpio, umbralDiscrepancia, actualizadaEnUtc);
    }

    public string CriteriosJson
    {
        get => JsonSerializer.Serialize(_criterios, JsonOptions);
        private set
        {
            _criterios.Clear();
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            var deserializados = JsonSerializer.Deserialize<List<CriterioRubricaPrograma>>(value, JsonOptions);
            if (deserializados is { Count: > 0 })
            {
                _criterios.AddRange(deserializados);
            }
        }
    }

    private static string FormatearPorcentaje(decimal valor) =>
        valor == decimal.Truncate(valor)
            ? decimal.Truncate(valor).ToString(CultureInfo.InvariantCulture)
            : valor.ToString("0.##", CultureInfo.InvariantCulture);
}
