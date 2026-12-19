namespace Ascenso.Contracts.Eventos;

public sealed record OfertaEmitidaV1(
    Guid OfertaId,
    Guid ReservaId,
    Guid PostulacionId,
    Guid PostulanteId,
    Guid ProgramaId,
    Guid CicloId,
    string CodigoPeriodo,
    decimal MontoTotalReservado,
    int DuracionPeriodos,
    string Moneda,
    DateOnly FechaLimite);

public sealed record OfertaAceptadaV1(
    Guid OfertaId,
    Guid ReservaId,
    Guid PostulacionId,
    Guid PostulanteId,
    Guid ProgramaId,
    Guid CicloId,
    string CodigoPeriodo,
    decimal MontoTotal,
    string Moneda);

public sealed record OfertaRechazadaV1(
    Guid OfertaId,
    Guid ReservaId,
    Guid PostulacionId,
    Guid ProgramaId,
    Guid CicloId,
    decimal MontoLiberado,
    string Moneda);

public sealed record OfertaExpiradaV1(
    Guid OfertaId,
    Guid ReservaId,
    Guid PostulacionId,
    Guid ProgramaId,
    Guid CicloId,
    decimal MontoLiberado,
    string Moneda);

/// <summary>
/// Beca activada o reanudada (HU-16.1, HU-21.2). <c>UniversidadId</c> es opcional (compatible con v1):
/// S5 lo usa para autorizar al enlace de universidad sobre los becarios de su universidad (HU-24.2).
/// <c>PostulacionId</c> es opcional (compatible con v1): S6 enlaza la beca con la copia de su postulación
/// para desglosar el reporte institucional por universidad y carrera (HU-34.1).
/// Los mensajes publicados antes de agregarlos los deserializan como <c>null</c>.
/// </summary>
public sealed record BecaActivadaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string CodigoPeriodo,
    Guid? UniversidadId = null,
    Guid? PostulacionId = null);

/// <summary>
/// Beca suspendida (HU-21.1). <c>FechaRevision</c> nula significa suspensión indefinida.
/// <c>Motivo</c> y <c>AccionRequerida</c> son opcionales (compatibles con v1) y permiten a S6 incluir
/// el motivo en el correo al becario, como confirmó el cliente.
/// <c>CodigoPeriodo</c> es opcional (compatible con v1): periodo en que ocurre, para el reporte institucional (HU-34.1).
/// </summary>
public sealed record BecaSuspendidaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string TipoSuspension,
    DateOnly? FechaRevision,
    string? Motivo = null,
    string? AccionRequerida = null,
    string? CodigoPeriodo = null);

/// <summary>
/// Llegó la fecha de revisión (UTC-4) de una suspensión que sigue vigente (HU-21.3) o el día de vencimiento de una
/// pausa (HU-27.2). S6 avisa al coordinador responsable del programa; el estado de la beca no cambia.
/// <c>TipoSuspension</c> es opcional (compatible con v1): <c>"SUSPENSION"</c> o <c>"PAUSA"</c>; los mensajes publicados
/// antes de agregarlo lo deserializan como <c>null</c>, que equivale a <c>"SUSPENSION"</c>.
/// </summary>
public sealed record RevisionSuspensionAlcanzadaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    Guid SuspensionId,
    string Motivo,
    DateOnly FechaRevision,
    string? TipoSuspension = null);

/// <summary>
/// Beca revocada (HU-22.1). <c>CodigoPeriodo</c> es opcional (compatible con v1): periodo en que ocurre,
/// para el reporte institucional (HU-34.1).
/// </summary>
public sealed record BecaRevocadaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    decimal MontoNoDesembolsado,
    string Moneda,
    string? CodigoPeriodo = null);

/// <summary>
/// Consecuencia aplicada por incumplimiento de las condiciones de permanencia (RF-25, HU-25.2). S5 la registra en
/// <c>EvaluacionCumplimiento</c> y la muestra al becario; S6 la usa para notificarlo (HU-29.1). <c>Consecuencia</c>
/// usa los códigos <c>LLAMADO_ATENCION</c>, <c>SUSPENSION</c> y <c>REVOCACION</c>. No incluye la justificación
/// interna del coordinador (Anexo B HU-25.2 #2).
/// </summary>
public sealed record ConsecuenciaPermanenciaAplicadaV1(
    Guid EvaluacionCumplimientoId,
    Guid BecaId,
    string CodigoPeriodo,
    IReadOnlyList<string> CondicionesIncumplidas,
    string Consecuencia,
    string SiguientePaso,
    DateTimeOffset AplicadaUtc);

/// <summary>
/// Solicitud de renovación registrada como pendiente (RF-26, HU-26.1). El monto es el del último tramo de la beca,
/// fijado al enviar la solicitud (R31). <c>ReservaId</c> solo existe cuando el periodo renovado excede la duración
/// original de la beca, porque dentro de esa duración la oferta ya reservó el presupuesto (R32); en ese caso S2 puede
/// vincular la reserva. S6 avisa al coordinador (RF-29).
/// </summary>
public sealed record RenovacionSolicitadaV1(
    Guid SolicitudRenovacionId,
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string CodigoPeriodo,
    Guid? ReservaId,
    bool ExcedeDuracionOriginal,
    decimal Monto,
    string Moneda);

/// <summary>
/// Renovación aprobada por el coordinador (RF-26, HU-26.2): la beca pasa a Renovada con el monto fijado al solicitar.
/// <c>ReservaId</c> solo existe si la renovación excedió la duración original de la beca; con él, S2 confirma la
/// reserva (de renovaciones pendientes a otorgado). S6 avisa al becario (HU-29.1). No lleva la justificación del
/// coordinador (Anexo B HU-25.2).
/// </summary>
public sealed record RenovacionAprobadaV1(
    Guid SolicitudRenovacionId,
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string CodigoPeriodo,
    Guid? ReservaId,
    bool ExcedeDuracionOriginal,
    decimal Monto,
    string Moneda);

/// <summary>
/// Renovación rechazada por el coordinador (RF-26, HU-26.2). Con <c>ReservaId</c>, S2 libera la reserva como respaldo
/// de la liberación síncrona de S4. S6 avisa al becario (HU-29.1). No lleva la justificación del coordinador.
/// </summary>
public sealed record RenovacionRechazadaV1(
    Guid SolicitudRenovacionId,
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string CodigoPeriodo,
    Guid? ReservaId,
    bool ExcedeDuracionOriginal,
    decimal Monto,
    string Moneda);

/// <summary>
/// Beca inactiva (C3). <c>CodigoPeriodo</c> es opcional (compatible con v1): periodo para el que queda
/// inactiva, para el reporte institucional (HU-34.1).
/// </summary>
public sealed record BecaInactivadaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string Motivo,
    string? CodigoPeriodo = null);

/// <summary>
/// Pago confirmado de un desembolso (HU-20.1). <c>CodigoPeriodo</c> es opcional (compatible con v1):
/// periodo del desembolso, para el reporte institucional (HU-34.1).
/// </summary>
public sealed record PagoConfirmadoV1(
    Guid BecaId,
    Guid ProgramaId,
    Guid DesembolsoId,
    Guid PagoId,
    decimal Monto,
    string Moneda,
    string Destinatario,
    DateOnly FechaPago,
    string? CodigoPeriodo = null);

/// <summary>
/// Pago confirmado que se marca como fallido (HU-20.2). <c>CodigoPeriodo</c> es opcional (compatible con v1).
/// </summary>
public sealed record PagoFallidoV1(
    Guid BecaId,
    Guid DesembolsoId,
    Guid PagoId,
    string Motivo,
    string? CodigoPeriodo = null);

/// <summary>
/// Pago confirmado que se marca como devuelto (HU-20.2). <c>CodigoPeriodo</c> es opcional (compatible con v1).
/// </summary>
public sealed record PagoDevueltoV1(
    Guid BecaId,
    Guid DesembolsoId,
    Guid PagoId,
    string Motivo,
    string? CodigoPeriodo = null);
