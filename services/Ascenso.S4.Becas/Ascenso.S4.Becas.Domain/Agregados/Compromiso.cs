using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Compromiso de becario firmado electrónicamente al aceptar las condiciones del programa (DDD_v3.3 §11b, HU-17.2).
/// Es inmutable una vez registrado (RF-35, HU-17.2 E8).
/// </summary>
public sealed record Compromiso
{
    public const int LongitudMaximaCondiciones = 4000;

    public string Condiciones { get; private set; } = string.Empty;
    public DateTimeOffset FirmadoEnUtc { get; private set; }

    private Compromiso()
    {
    }

    public Compromiso(string condiciones, DateTimeOffset firmadoEnUtc)
    {
        var texto = (condiciones ?? string.Empty).Trim();
        if (texto.Length == 0)
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.CompromisoCondicionesNoDefinidas,
                "COMPROMISO_CONDICIONES_NO_DEFINIDAS");
        }

        if (texto.Length > LongitudMaximaCondiciones)
        {
            throw new ExcepcionDeDominio(
                $"Las condiciones del compromiso no pueden superar los {LongitudMaximaCondiciones} caracteres.",
                "COMPROMISO_CONDICIONES_EXCEDIDAS");
        }

        Condiciones = texto;
        FirmadoEnUtc = firmadoEnUtc;
    }
}
