using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;

/// <summary>Dimensión por la que Dirección desglosa el reporte (HU-34.1).</summary>
public enum TipoDesglose
{
    NINGUNO = 0,
    PERIODO = 1,
    UNIVERSIDAD = 2,
    CARRERA = 3
}

/// <summary>
/// Desglose elegido y su valor: código de periodo, identificador de universidad o nombre de carrera.
/// </summary>
public sealed record CriterioDesglose
{
    private CriterioDesglose(TipoDesglose tipo, string? valor)
    {
        Tipo = tipo;
        Valor = valor;
    }

    public TipoDesglose Tipo { get; }

    public string? Valor { get; }

    public static CriterioDesglose VistaGeneral { get; } = new(TipoDesglose.NINGUNO, null);

    public static CriterioDesglose Crear(TipoDesglose tipo, string? valor)
    {
        var limpio = valor?.Trim();
        switch (tipo)
        {
            case TipoDesglose.NINGUNO:
                return VistaGeneral;

            case TipoDesglose.PERIODO:
                if (string.IsNullOrWhiteSpace(limpio))
                {
                    throw Invalido("Indique el periodo del desglose.");
                }

                return new(tipo, CodigoPeriodoComparable.Crear(limpio).Valor);

            case TipoDesglose.UNIVERSIDAD:
                if (!Guid.TryParse(limpio, out var universidadId) || universidadId == Guid.Empty)
                {
                    throw Invalido("Indique la universidad del desglose.");
                }

                return new(tipo, universidadId.ToString());

            case TipoDesglose.CARRERA:
                if (string.IsNullOrWhiteSpace(limpio))
                {
                    throw Invalido("Indique la carrera del desglose.");
                }

                return new(tipo, limpio);

            default:
                throw Invalido("El tipo de desglose no es válido.");
        }
    }

    private static ExcepcionDeDominio Invalido(string mensaje) => new(mensaje, "DESGLOSE_INVALIDO");
}
