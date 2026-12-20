using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Recepcion;

/// <summary>
/// Código con el que una universidad identifica a su estudiante (R40, HU-24.3). Identifica a la persona, no a una
/// beca (DDD-23). Se compara sin espacios en los extremos y sin distinguir mayúsculas.
/// </summary>
public sealed record CodigoEstudiante
{
    public const int LongitudMaxima = 50;

    public string Valor { get; }
    public string Normalizado { get; }

    public CodigoEstudiante(string? valor)
    {
        var limpio = (valor ?? string.Empty).Trim();
        if (limpio.Length == 0)
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.CodigoEstudianteObligatorio, "CODIGO_ESTUDIANTE_OBLIGATORIO");
        }

        if (limpio.Length > LongitudMaxima)
        {
            throw new ExcepcionDeDominio(
                $"El código de estudiante no puede superar los {LongitudMaxima} caracteres.",
                "CODIGO_ESTUDIANTE_INVALIDO");
        }

        Valor = limpio;
        Normalizado = Normalizar(limpio);
    }

    public static string Normalizar(string? valor) => (valor ?? string.Empty).Trim().ToUpperInvariant();
}
