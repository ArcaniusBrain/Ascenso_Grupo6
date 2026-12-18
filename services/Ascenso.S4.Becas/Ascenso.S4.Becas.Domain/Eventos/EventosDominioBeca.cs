using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Domain.Eventos;

/// <summary>Evento de dominio CompromisoFirmado cuando el becario firma electrónicamente su compromiso (DDD_v3.3 §11b, HU-17.2).</summary>
public sealed record CompromisoFirmado(
    Guid BecaId,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio BecaActivada al pasar de Otorgada a Activa sin firma o tras firmarla (DDD_v3.3 §11b, S10, HU-16.1, HU-17.2).</summary>
public sealed record BecaActivada(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string CodigoPeriodo,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio BecaSuspendida (DDD_v3.3 §11b, HU-21.1).</summary>
public sealed record BecaSuspendida(
    Guid BecaId,
    Guid SuspensionId,
    string Motivo,
    string AccionRequerida,
    DateOnly? FechaRevision,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio BecaReanudada (DDD_v3.3 §11b, HU-21.2).</summary>
public sealed record BecaReanudada(
    Guid BecaId,
    Guid SuspensionId,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio BecaRevocada (DDD_v3.3 §11b, HU-22.1, HU-22.2).</summary>
public sealed record BecaRevocada(
    Guid BecaId,
    string Motivo,
    bool IncumplimientoGrave,
    decimal MontoNoDesembolsado,
    string Moneda,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>
/// Se aplicó una consecuencia por incumplimiento de permanencia (HU-25.2, DDD-18). Acompaña a
/// <see cref="BecaSuspendida"/> o <see cref="BecaRevocada"/> cuando la consecuencia cambia el estado.
/// </summary>
public sealed record ConsecuenciaPermanenciaAplicada(
    Guid BecaId,
    Guid ConsecuenciaId,
    Guid EvaluacionCumplimientoId,
    string Tipo,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Llegó la fecha de revisión de una suspensión vigente (HU-21.3). No cambia el estado de la beca.</summary>
public sealed record RevisionSuspensionAlcanzada(
    Guid BecaId,
    Guid SuspensionId,
    DateOnly FechaRevision,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Se definió o actualizó el calendario de desembolsos de un periodo en la beca (RF-19, HU-19.1).</summary>
public sealed record CalendarioDesembolsosProgramado(
    Guid BecaId,
    string CodigoPeriodo,
    decimal TotalProgramado,
    string Moneda,
    int CantidadDesembolsos,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Se registró un pago pendiente de confirmación OTP sobre un desembolso (RF-20, HU-20.1).</summary>
public sealed record PagoRegistrado(
    Guid BecaId,
    Guid DesembolsoId,
    Guid PagoId,
    decimal Monto,
    string Moneda,
    DateOnly FechaPago,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Se confirmó un pago con OTP y el desembolso quedó pagado (RF-20, HU-20.1, HU-20.2).</summary>
public sealed record PagoConfirmado(
    Guid BecaId,
    Guid DesembolsoId,
    Guid PagoId,
    decimal Monto,
    string Moneda,
    string Destinatario,
    DateOnly FechaPago,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Un pago confirmado fue marcado como fallido (RF-20, HU-20.2).</summary>
public sealed record PagoFallido(
    Guid BecaId,
    Guid DesembolsoId,
    Guid PagoId,
    Guid ActorUsuarioId,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Un pago confirmado fue marcado como devuelto (RF-20, HU-20.2).</summary>
public sealed record PagoDevuelto(
    Guid BecaId,
    Guid DesembolsoId,
    Guid PagoId,
    Guid ActorUsuarioId,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Se registraron por primera vez los datos de pago de un becario (RF-20, HU-20.3).</summary>
public sealed record DatosPagoRegistrados(
    Guid DatosPagoId,
    Guid BecarioId,
    string UltimosDigitos,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Se modificaron los datos de pago de un becario (RF-20, HU-20.3).</summary>
public sealed record DatosPagoModificados(
    Guid DatosPagoId,
    Guid BecarioId,
    string UltimosDigitos,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>
/// Evento de dominio RenovacionSolicitada (DDD_v3.3 §16.2, HU-26.1). <c>ReservaId</c> solo existe si la renovación
/// excede la duración original de la beca (R31 + R32).
/// </summary>
public sealed record RenovacionSolicitada(
    Guid BecaId,
    Guid SolicitudRenovacionId,
    string CodigoPeriodo,
    decimal Monto,
    string Moneda,
    bool ExcedeDuracionOriginal,
    Guid? ReservaId,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio RenovacionAprobada (DDD_v3.3 §16.2, HU-26.2).</summary>
public sealed record RenovacionAprobada(
    Guid BecaId,
    Guid SolicitudRenovacionId,
    string CodigoPeriodo,
    decimal Monto,
    string Moneda,
    Guid? ReservaId,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio RenovacionRechazada (DDD_v3.3 §16.2, HU-26.2).</summary>
public sealed record RenovacionRechazada(
    Guid BecaId,
    Guid SolicitudRenovacionId,
    string CodigoPeriodo,
    decimal Monto,
    string Moneda,
    Guid? ReservaId,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio BecaRenovada: la beca pasa de Activa a Renovada para el periodo (DDD_v3.3 §16.2, HU-26.2).</summary>
public sealed record BecaRenovada(
    Guid BecaId,
    string CodigoPeriodo,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>
/// Evento de dominio BecaInactivada al cerrar la ventana de renovación sin renovar la beca (DDD_v3.3 §16.2, HU-26.2,
/// R38) o al vencer una pausa sin reactivarse (RF-27, HU-27.2; <c>CodigoPeriodo</c> vacío). La beca conserva su
/// presupuesto y su cupo (R27).
/// </summary>
public sealed record BecaInactivada(
    Guid BecaId,
    string CodigoPeriodo,
    string Motivo,
    DateTimeOffset Fecha) : IEventoDeDominio;
