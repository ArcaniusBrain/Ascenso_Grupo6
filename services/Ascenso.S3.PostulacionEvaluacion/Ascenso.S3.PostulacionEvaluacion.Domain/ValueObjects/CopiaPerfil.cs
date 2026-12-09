using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

/// <summary>
/// Copia inmutable del perfil del postulante congelada al momento de enviar una postulación (R22, HU-01.1).
/// Incluye UniversidadId y Condicion para verificar universidad aliada y condición sin acoplarse a ediciones posteriores del perfil vivo.
/// </summary>
public sealed record CopiaPerfil
{
    public DateTimeOffset TomadaEnUtc { get; private set; }
    public Guid UniversidadId { get; private set; }
    public CondicionMatricula Condicion { get; private set; }
    public string Carrera { get; private set; } = null!;
    public CodigoPeriodo PeriodoActual { get; private set; } = null!;
    public decimal IngresoFamiliar { get; private set; }
    public string MonedaIngreso { get; private set; } = DatosSocioeconomicos.MonedaPorDefecto;
    public int ComposicionFamiliar { get; private set; }

    private CopiaPerfil()
    {
    }

    public CopiaPerfil(
        DateTimeOffset tomadaEnUtc,
        Guid universidadId,
        CondicionMatricula condicion,
        string carrera,
        CodigoPeriodo periodoActual,
        decimal ingresoFamiliar,
        string monedaIngreso,
        int composicionFamiliar)
    {
        if (universidadId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "La universidad aliada es obligatoria en la copia del perfil.",
                "COPIA_PERFIL_INVALIDA");
        }

        var carreraLimpia = (carrera ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(carreraLimpia))
        {
            throw new ExcepcionDeDominio(
                "La carrera es obligatoria en la copia del perfil.",
                "COPIA_PERFIL_INVALIDA");
        }

        ArgumentNullException.ThrowIfNull(periodoActual);

        if (ingresoFamiliar < 0m)
        {
            throw new ExcepcionDeDominio(
                "El ingreso familiar no puede ser negativo en la copia del perfil.",
                "COPIA_PERFIL_INVALIDA");
        }

        if (composicionFamiliar < 1)
        {
            throw new ExcepcionDeDominio(
                "La composición familiar debe ser al menos 1 persona en la copia del perfil.",
                "COPIA_PERFIL_INVALIDA");
        }

        var moneda = string.IsNullOrWhiteSpace(monedaIngreso)
            ? DatosSocioeconomicos.MonedaPorDefecto
            : monedaIngreso.Trim().ToUpperInvariant();

        TomadaEnUtc = tomadaEnUtc;
        UniversidadId = universidadId;
        Condicion = condicion;
        Carrera = carreraLimpia;
        PeriodoActual = periodoActual;
        IngresoFamiliar = ingresoFamiliar;
        MonedaIngreso = moneda;
        ComposicionFamiliar = composicionFamiliar;
    }
}
