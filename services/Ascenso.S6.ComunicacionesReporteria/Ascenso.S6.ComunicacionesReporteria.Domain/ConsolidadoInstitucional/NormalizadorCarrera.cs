using System.Globalization;
using System.Text;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;

/// <summary>
/// Normaliza el nombre de una carrera para compararlo entre la copia del perfil de S3 (texto libre) y los
/// convenios de S2: sin espacios extremos ni repetidos, en minúsculas y sin diacríticos (design D7).
/// </summary>
public static class NormalizadorCarrera
{
    public static string Normalizar(string? carrera)
    {
        if (string.IsNullOrWhiteSpace(carrera))
        {
            return string.Empty;
        }

        var descompuesta = carrera.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(descompuesta.Length);
        var espacioPrevio = false;

        foreach (var c in descompuesta)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (!espacioPrevio)
                {
                    sb.Append(' ');
                }

                espacioPrevio = true;
                continue;
            }

            espacioPrevio = false;
            sb.Append(char.ToLowerInvariant(c));
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
