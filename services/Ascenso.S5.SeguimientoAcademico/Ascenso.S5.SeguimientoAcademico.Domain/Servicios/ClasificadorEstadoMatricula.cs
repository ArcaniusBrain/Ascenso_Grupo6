using System.Globalization;
using System.Text;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Servicios;

/// <summary>
/// Servicio de dominio que clasifica el estado de matrícula en texto libre (ADR-29 §3, C10, R37/A7).
/// Normaliza sin distinguir mayúsculas, acentos ni espacios y aplica el diccionario por defecto del ADR-29.
/// Lo que no coincide queda como <see cref="EstadoMatricula.NO_RECONOCIDO"/> sin rechazar el reporte (ADR-29 §4).
/// El diccionario configurable por universidad llega con HU-24.3.
/// </summary>
public sealed class ClasificadorEstadoMatricula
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

    public EstadoMatriculaClasificado Clasificar(string textoOriginal)
    {
        var clave = Normalizar(textoOriginal);
        var clasificacion = DiccionarioPorDefecto.TryGetValue(clave, out var valor)
            ? valor
            : EstadoMatricula.NO_RECONOCIDO;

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
