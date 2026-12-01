using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

/// <summary>
/// Tipos extensibles de criterios de elegibilidad adicionales por ciclo (HU-02.1, DDD §9a).
/// </summary>
public enum TipoCriterioElegibilidad
{
    PROMEDIO_MINIMO = 1,
    CARRERA_ESPECIFICA = 2,
    UMBRAL_INGRESO = 3
}

/// <summary>
/// Operadores de evaluación para criterios de elegibilidad adicionales (HU-02.1).
/// </summary>
public enum OperadorCriterio
{
    MAYOR_O_IGUAL = 1,
    MENOR_O_IGUAL = 2,
    IGUAL = 3,
    EN_LISTA = 4
}

/// <summary>
/// Value Object extensible de criterio de elegibilidad adicional asociado a un ciclo (HU-02.1).
/// </summary>
public sealed record CriterioElegibilidad
{
    public TipoCriterioElegibilidad Tipo { get; }
    public OperadorCriterio Operador { get; }
    public string Valor { get; }

    public CriterioElegibilidad(TipoCriterioElegibilidad tipo, OperadorCriterio operador, string? valor)
    {
        if (!Enum.IsDefined(tipo))
        {
            throw new ExcepcionDeDominio(
                "El tipo de criterio de elegibilidad no es válido.",
                "CICLO_CRITERIO_TIPO_INVALIDO");
        }

        if (!Enum.IsDefined(operador))
        {
            throw new ExcepcionDeDominio(
                "El operador del criterio de elegibilidad no es válido.",
                "CICLO_CRITERIO_OPERADOR_INVALIDO");
        }

        var valorLimpio = (valor ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(valorLimpio))
        {
            throw new ExcepcionDeDominio(
                $"Indica el valor de '{ObtenerEtiqueta(tipo)}'.",
                "CICLO_CRITERIO_SIN_VALOR");
        }

        Tipo = tipo;
        Operador = operador;
        Valor = valorLimpio;
    }

    public static string ObtenerEtiqueta(TipoCriterioElegibilidad tipo) => tipo switch
    {
        TipoCriterioElegibilidad.PROMEDIO_MINIMO => "Promedio mínimo",
        TipoCriterioElegibilidad.CARRERA_ESPECIFICA => "Carrera específica",
        TipoCriterioElegibilidad.UMBRAL_INGRESO => "Umbral de ingreso",
        _ => tipo.ToString()
    };
}
