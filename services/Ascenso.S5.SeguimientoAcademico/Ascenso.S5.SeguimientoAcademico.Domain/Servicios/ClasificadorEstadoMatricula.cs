using System.Globalization;
using System.Text;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Servicios;

/// <summary>
/// Servicio de dominio que clasifica el estado de matrícula en texto libre (ADR-29 §3, C10, R37/A7).
/// Normaliza sin distinguir mayúsculas, acentos ni espacios y aplica el diccionario por defecto del ADR-29.
/// Lo que no coincide queda como <see cref="EstadoMatricula.NO_RECONOCIDO"/> sin rechazar el reporte (ADR-29 §4).
/// Los sinónimos propios de una universidad (HU-24.3) tienen prioridad sobre el diccionario general y solo se aplican
/// a los reportes de esa universidad.
/// </summary>
public sealed class ClasificadorEstadoMatricula(
    IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, EstadoMatricula>>? sinonimosPorUniversidad = null)
{
    private static readonly IReadOnlyDictionary<string, EstadoMatricula> DiccionarioPorDefecto =
        new Dictionary<string, EstadoMatricula>(StringComparer.Ordinal)
        {
            ["activo"] = EstadoMatricula.INSCRITO,
            ["matriculado"] = EstadoMatricula.INSCRITO,
            ["regular"] = EstadoMatricula.INSCRITO,
            ["inscrito"] = EstadoMatricula.INSCRITO,
            ["retirado"] = EstadoMatricula.RETIRADO,
            ["baja"] = EstadoMatricula.RETIRADO,
            ["desincorporado"] = EstadoMatricula.RETIRADO,
            ["congelado"] = EstadoMatricula.CONGELADO,
            ["permiso"] = EstadoMatricula.CONGELADO,
            ["licencia"] = EstadoMatricula.CONGELADO,
            ["egresado"] = EstadoMatricula.EGRESADO,
            ["graduado"] = EstadoMatricula.EGRESADO
        };

    private readonly Dictionary<Guid, Dictionary<string, EstadoMatricula>> _sinonimos =
        (sinonimosPorUniversidad ?? new Dictionary<Guid, IReadOnlyDictionary<string, EstadoMatricula>>())
        .ToDictionary(
            u => u.Key,
            u => u.Value.ToDictionary(s => Normalizar(s.Key), s => s.Value, StringComparer.Ordinal));

    public EstadoMatriculaClasificado Clasificar(string textoOriginal, Guid? universidadId = null)
    {
        var clave = Normalizar(textoOriginal);
        EstadoMatricula clasificacion;

        if (universidadId is { } universidad
            && _sinonimos.TryGetValue(universidad, out var propios)
            && propios.TryGetValue(clave, out var propio))
        {
            clasificacion = propio;
        }
        else if (!DiccionarioPorDefecto.TryGetValue(clave, out clasificacion))
        {
            clasificacion = EstadoMatricula.NO_RECONOCIDO;
        }

        return new EstadoMatriculaClasificado(textoOriginal, clasificacion);
    }

    /// <summary>Minúsculas, sin acentos y sin espacios (ADR-29 §3).</summary>
    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return string.Empty;
        }

        var descompuesto = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var resultado = new StringBuilder(descompuesto.Length);

        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) == UnicodeCategory.NonSpacingMark || char.IsWhiteSpace(caracter))
            {
                continue;
            }

            resultado.Append(caracter);
        }

        return resultado.ToString().Normalize(NormalizationForm.FormC);
    }
}
