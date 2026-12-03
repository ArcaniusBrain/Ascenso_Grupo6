using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Domain.Becas;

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

/// <summary>Llegó la fecha de revisión de una suspensión vigente (HU-21.3). No cambia el estado de la beca.</summary>
public sealed record RevisionSuspensionAlcanzada(
    Guid BecaId,
    Guid SuspensionId,
    DateOnly FechaRevision,
    DateTimeOffset Fecha) : IEventoDeDominio;
