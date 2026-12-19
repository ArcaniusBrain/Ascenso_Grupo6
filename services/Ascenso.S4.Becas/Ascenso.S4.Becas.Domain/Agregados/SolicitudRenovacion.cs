using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>Estados de la solicitud de renovación (DDD_v3.3 §15.11).</summary>
public enum EstadoSolicitudRenovacion
{
    Pendiente,
    Aprobada,
    Rechazada
}

/// <summary>
/// Resultado de la última evaluación de cumplimiento del becario, proyectado desde S5 (RF-25, HU-25.1, HU-26.2).
/// </summary>
public enum ResultadoCumplimiento
{
    Cumple,
    NoCumple
}

/// <summary>
/// Monto que compromete una renovación y si excede la duración original de la beca (RF-26, R31, R32).
/// Dentro de la duración original el presupuesto ya lo reservó la oferta; solo el exceso se reserva en S2.
/// </summary>
public sealed record CompromisoRenovacion(Dinero Monto, bool ExcedeDuracionOriginal);

/// <summary>
/// Solicitud de renovación de una beca dentro del agregado <see cref="Beca"/> (DDD_v3.3 §11b, §15.11, HU-26.1).
/// El monto se fija al enviarla (R31) y no se recalcula. Solo tiene reserva propia en S2 si el periodo excede la
/// duración original de la beca.
/// </summary>
public sealed class SolicitudRenovacion : Entidad<Guid>
{
    public CodigoPeriodo Periodo { get; private set; } = null!;
    public Guid VentanaRenovacionId { get; private set; }
    public Dinero MontoComprometido { get; private set; } = null!;
    public bool ExcedeDuracionOriginal { get; private set; }
    public Guid? ReservaId { get; private set; }
    public Guid OperationId { get; private set; }
    public EstadoSolicitudRenovacion Estado { get; private set; }
    public Guid SolicitadaPor { get; private set; }
    public DateTimeOffset SolicitadaUtc { get; private set; }

    /// <summary>Coordinador que aprobó o rechazó la solicitud (HU-26.2, RF-35).</summary>
    public Guid? ResueltaPor { get; private set; }
    public DateTimeOffset? ResueltaUtc { get; private set; }
    public string? JustificacionResolucion { get; private set; }

    /// <summary>operationId de la aprobación o el rechazo: hace idempotente la resolución.</summary>
    public Guid? OperationIdResolucion { get; private set; }

    public bool EstaPendiente => Estado == EstadoSolicitudRenovacion.Pendiente;

    private SolicitudRenovacion()
    {
    }

    public SolicitudRenovacion(
        Guid id,
        CodigoPeriodo periodo,
        Guid ventanaRenovacionId,
        CompromisoRenovacion compromiso,
        Guid? reservaId,
        Guid operationId,
        Guid solicitadaPor,
        DateTimeOffset solicitadaUtc,
        EstadoSolicitudRenovacion estado = EstadoSolicitudRenovacion.Pendiente)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la solicitud de renovación es obligatorio.", "SOLICITUD_RENOVACION_ID_INVALIDO");
        }

        ArgumentNullException.ThrowIfNull(periodo);
        ArgumentNullException.ThrowIfNull(compromiso);

        // La reserva existe si y solo si la renovación excede la duración original (decisión del usuario, R31 + R32).
        if (compromiso.ExcedeDuracionOriginal != (reservaId is { } r && r != Guid.Empty))
        {
            throw new ExcepcionDeDominio(
                compromiso.ExcedeDuracionOriginal
                    ? "La renovación excede la duración original de la beca y necesita una reserva de presupuesto."
                    : "La renovación está dentro de la duración original de la beca y no lleva reserva propia.",
                "RESERVA_RENOVACION_INCOHERENTE");
        }

        Periodo = periodo;
        VentanaRenovacionId = ventanaRenovacionId;
        MontoComprometido = compromiso.Monto;
        ExcedeDuracionOriginal = compromiso.ExcedeDuracionOriginal;
        ReservaId = reservaId;
        OperationId = operationId;
        SolicitadaPor = solicitadaPor;
        SolicitadaUtc = solicitadaUtc;
        Estado = estado;
    }

    /// <summary>Pendiente → Aprobada (DDD_v3.3 §15.11). Solo la invoca <see cref="Beca"/>.</summary>
    internal void Aprobar(Justificacion justificacion, Guid autor, Guid operationId, DateTimeOffset ahoraUtc) =>
        Resolver(EstadoSolicitudRenovacion.Aprobada, justificacion, autor, operationId, ahoraUtc);

    /// <summary>Pendiente → Rechazada (DDD_v3.3 §15.11). Solo la invoca <see cref="Beca"/>.</summary>
    internal void Rechazar(Justificacion justificacion, Guid autor, Guid operationId, DateTimeOffset ahoraUtc) =>
        Resolver(EstadoSolicitudRenovacion.Rechazada, justificacion, autor, operationId, ahoraUtc);

    private void Resolver(
        EstadoSolicitudRenovacion destino,
        Justificacion justificacion,
        Guid autor,
        Guid operationId,
        DateTimeOffset ahoraUtc)
    {
        if (!EstaPendiente)
        {
            throw new ExcepcionDeDominio(MensajesBeca.SolicitudRenovacionYaResuelta, "SOLICITUD_YA_RESUELTA");
        }

        Estado = destino;
        JustificacionResolucion = justificacion.Texto;
        ResueltaPor = autor;
        OperationIdResolucion = operationId;
        ResueltaUtc = ahoraUtc;
    }
}
