using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>Motivos admitidos de una pausa de la beca (RF-27, HU-27.1; DDD_v3.3 §11b <c>MotivoPausa</c>).</summary>
public enum MotivoPausa
{
    LicenciaMedica,
    RetiroTemporal
}

/// <summary>Estados de la solicitud de pausa (DDD_v3.3 §15.12).</summary>
public enum EstadoSolicitudPausa
{
    Pendiente,
    Aprobada,
    Rechazada
}

/// <summary>Resultado que registra el coordinador al verificar de nuevo el estatus académico (HU-27.2).</summary>
public enum ResultadoVerificacionAcademica
{
    Favorable,
    NoFavorable
}

/// <summary>
/// Solicitud de pausa dentro del agregado <see cref="Beca"/> (DDD_v3.3 §11b, §15.12, HU-27.1). La solicita el becario
/// y la resuelve el coordinador; una solicitud resuelta no vuelve a cambiar. La pausa aprobada es una
/// <see cref="Suspension"/> de tipo <see cref="TipoSuspension.Pausa"/> (supuesto S5).
/// </summary>
public sealed class SolicitudPausa : Entidad<Guid>
{
    public const int LongitudMaximaExplicacion = 2000;

    public MotivoPausa Motivo { get; private set; }
    public int DuracionMeses { get; private set; }

    /// <summary>Explicación del becario. Puede contener datos médicos: no viaja en eventos ni en el registro de decisiones.</summary>
    public string Explicacion { get; private set; } = string.Empty;

    public EstadoSolicitudPausa Estado { get; private set; }
    public Guid SolicitanteUsuarioId { get; private set; }
    public DateTimeOffset SolicitadaUtc { get; private set; }
    public Guid? ResueltaPorUsuarioId { get; private set; }
    public DateTimeOffset? ResueltaUtc { get; private set; }
    public string? JustificacionResolucion { get; private set; }

    /// <summary>Pausa (suspensión de tipo Pausa) creada al aprobar la solicitud.</summary>
    public Guid? SuspensionId { get; private set; }

    public bool EstaPendiente => Estado == EstadoSolicitudPausa.Pendiente;

    private SolicitudPausa()
    {
    }

    internal SolicitudPausa(
        Guid id,
        MotivoPausa motivo,
        int duracionMeses,
        string? explicacion,
        Guid solicitanteUsuarioId,
        DateTimeOffset solicitadaUtc)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la solicitud de pausa es obligatorio.", "SOLICITUD_PAUSA_ID_INVALIDO");
        }

        var texto = (explicacion ?? string.Empty).Trim();
        if (texto.Length > LongitudMaximaExplicacion)
        {
            throw new ExcepcionDeDominio(
                $"La explicación de la pausa no puede superar {LongitudMaximaExplicacion} caracteres.",
                "EXPLICACION_PAUSA_DEMASIADO_LARGA");
        }

        Motivo = motivo;
        DuracionMeses = duracionMeses;
        Explicacion = texto;
        SolicitanteUsuarioId = solicitanteUsuarioId;
        SolicitadaUtc = solicitadaUtc;
        Estado = EstadoSolicitudPausa.Pendiente;
    }

    internal void Aprobar(Justificacion justificacion, Guid autorId, Guid suspensionId, DateTimeOffset ahoraUtc)
    {
        Resolver(EstadoSolicitudPausa.Aprobada, justificacion, autorId, ahoraUtc);
        SuspensionId = suspensionId;
    }

    internal void Rechazar(Justificacion justificacion, Guid autorId, DateTimeOffset ahoraUtc) =>
        Resolver(EstadoSolicitudPausa.Rechazada, justificacion, autorId, ahoraUtc);

    private void Resolver(EstadoSolicitudPausa destino, Justificacion justificacion, Guid autorId, DateTimeOffset ahoraUtc)
    {
        Estado = destino;
        JustificacionResolucion = justificacion.Texto;
        ResueltaPorUsuarioId = autorId;
        ResueltaUtc = ahoraUtc;
    }
}

/// <summary>Resultado de <see cref="Beca.ReactivarTrasPausa"/>: si la beca volvió a Activa y la pausa evaluada.</summary>
public sealed record ResultadoReactivacionTrasPausa(bool Reactivada, ResultadoVerificacionAcademica Resultado, Suspension Pausa);
