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

public sealed record BecaActivadaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string CodigoPeriodo);

/// <summary>
/// Beca suspendida (HU-21.1). <c>FechaRevision</c> nula significa suspensión indefinida.
/// <c>Motivo</c> y <c>AccionRequerida</c> son opcionales (compatibles con v1) y permiten a S6 incluir
/// el motivo en el correo al becario, como confirmó el cliente.
/// </summary>
public sealed record BecaSuspendidaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string TipoSuspension,
    DateOnly? FechaRevision,
    string? Motivo = null,
    string? AccionRequerida = null);

/// <summary>
/// Llegó la fecha de revisión (UTC-4) de una suspensión que sigue vigente (HU-21.3). S6 avisa al
/// coordinador responsable del programa; el estado de la beca no cambia.
/// </summary>
public sealed record RevisionSuspensionAlcanzadaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    Guid SuspensionId,
    string Motivo,
    DateOnly FechaRevision);

public sealed record BecaRevocadaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    decimal MontoNoDesembolsado,
    string Moneda);

public sealed record BecaInactivadaV1(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string Motivo);

public sealed record PagoConfirmadoV1(
    Guid BecaId,
    Guid ProgramaId,
    Guid DesembolsoId,
    Guid PagoId,
    decimal Monto,
    string Moneda,
    string Destinatario,
    DateOnly FechaPago);

public sealed record PagoFallidoV1(
    Guid BecaId,
    Guid DesembolsoId,
    Guid PagoId,
    string Motivo);

public sealed record PagoDevueltoV1(
    Guid BecaId,
    Guid DesembolsoId,
    Guid PagoId,
    string Motivo);
