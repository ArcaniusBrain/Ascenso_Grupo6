using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S2.CatalogoFondos.Domain.Agregados;

/// <summary>
/// Consecuencias posibles por incumplimiento de permanencia, de menor a mayor gravedad (DDD v3.3 §8, RF-25, R41).
/// El orden es de gravedad, no una secuencia obligatoria (decisión del 17-dic-2026; HU-25.2 E11, R19).
/// </summary>
public enum Consecuencia
{
    LLAMADO_ATENCION = 1,
    SUSPENSION = 2,
    REVOCACION = 3
}

/// <summary>
/// Value Object de la política de consecuencias del programa (DDD v3.3 §8, HU-25.1): qué consecuencias contempla y la
/// descripción de la política. Configuración que se reemplaza completa.
/// </summary>
public sealed record PoliticaConsecuencias
{
    public const string MensajeSinConsecuencias = "Marca al menos una consecuencia de la política del programa.";
    public const int LongitudMaximaDescripcion = 4000;
    public const string MensajeDescripcionExcedida =
        "La descripción de la política no puede superar los 4000 caracteres.";

    private readonly List<Consecuencia> _contempladas = [];

    /// <summary>Consecuencias contempladas, sin duplicados y en el orden de gravedad de la enumeración.</summary>
    public IReadOnlyList<Consecuencia> Contempladas => _contempladas.AsReadOnly();

    public string Descripcion { get; private set; } = string.Empty;

    private PoliticaConsecuencias()
    {
    }

    private PoliticaConsecuencias(IEnumerable<Consecuencia> contempladas, string descripcion)
    {
        _contempladas.AddRange(contempladas);
        Descripcion = descripcion;
    }

    /// <summary>
    /// Crea la política. Exige al menos una consecuencia (HU-25.1 FA-1, literal). La descripción es opcional: la HU no
    /// fija mensaje para dejarla vacía (design.md §1, pregunta abierta 2).
    /// </summary>
    public static PoliticaConsecuencias Crear(IEnumerable<Consecuencia>? contempladas, string? descripcion)
    {
        var lista = (contempladas ?? []).Distinct().Order().ToList();
        if (lista.Count == 0)
        {
            throw new ExcepcionDeDominio(MensajeSinConsecuencias, "POLITICA_SIN_CONSECUENCIAS");
        }

        if (lista.Any(c => !Enum.IsDefined(c)))
        {
            throw new ExcepcionDeDominio("La consecuencia indicada no existe.", "CONSECUENCIA_DESCONOCIDA");
        }

        var texto = (descripcion ?? string.Empty).Trim();
        if (texto.Length > LongitudMaximaDescripcion)
        {
            throw new ExcepcionDeDominio(MensajeDescripcionExcedida, "DESCRIPCION_POLITICA_EXCEDIDA");
        }

        return new PoliticaConsecuencias(lista, texto);
    }

    public bool Contempla(Consecuencia consecuencia) => _contempladas.Contains(consecuencia);

    /// <summary>Representación persistida: códigos separados por "||", igual que los reportes exigidos.</summary>
    public string ContempladasTexto
    {
        get => string.Join("||", _contempladas);
        private set
        {
            _contempladas.Clear();
            _contempladas.AddRange((value ?? string.Empty)
                .Split("||", StringSplitOptions.RemoveEmptyEntries)
                .Select(Enum.Parse<Consecuencia>));
        }
    }
}
