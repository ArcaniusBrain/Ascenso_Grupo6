using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Excepción del programa registrada por el coordinador para una beca Activa sin solicitud de renovación en un periodo
/// (RF-26, HU-26.2 E5, E12; DDD_v3.3 §11b). La beca exceptuada no se inactiva al cerrar la ventana. En qué consiste la
/// excepción y qué pasa después sigue abierto (Anexo B HU-26.2 #1): por ahora solo queda registrada.
/// </summary>
public sealed class ExcepcionRenovacion : Entidad<Guid>
{
    public CodigoPeriodo Periodo { get; private set; } = null!;
    public Justificacion Justificacion { get; private set; } = null!;
    public Guid RegistradaPor { get; private set; }
    public DateTimeOffset RegistradaUtc { get; private set; }

    private ExcepcionRenovacion()
    {
    }

    public ExcepcionRenovacion(Guid id, CodigoPeriodo periodo, Justificacion justificacion, Guid registradaPor, DateTimeOffset registradaUtc)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la excepción de renovación es obligatorio.", "EXCEPCION_RENOVACION_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(justificacion);

        Periodo = periodo;
        Justificacion = justificacion;
        RegistradaPor = registradaPor;
        RegistradaUtc = registradaUtc;
    }
}

/// <summary>Por qué una beca quedó Inactiva al cerrar la ventana de renovación (RF-26, HU-26.2, R38).</summary>
public enum MotivoInactivacionRenovacion
{
    SinSolicitud,
    RenovacionRechazada
}

/// <summary>Resultado de <see cref="Beca.InactivarPorNoRenovacion"/> cuando la beca sí se inactiva.</summary>
public sealed record InactivacionPorNoRenovacion(MotivoInactivacionRenovacion Motivo, string Justificacion);
