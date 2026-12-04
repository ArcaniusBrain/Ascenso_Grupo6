using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Domain.Eventos;

/// <summary>Evento de dominio OfertaEmitida (DDD_v3.3 §11a).</summary>
public sealed record OfertaEmitida(
    Guid OfertaId,
    Guid PostulacionId,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio OfertaAceptada (DDD_v3.3 §11a, HU-16.1).</summary>
public sealed record OfertaAceptada(
    Guid OfertaId,
    Guid PostulacionId,
    decimal MontoPeriodo,
    decimal MontoTotal,
    string Moneda,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio OfertaRechazada (DDD_v3.3 §11a, HU-16.2).</summary>
public sealed record OfertaRechazada(
    Guid OfertaId,
    Guid PostulacionId,
    decimal MontoLiberado,
    string Moneda,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>Evento de dominio OfertaExpirada (DDD_v3.3 §11a, HU-15.2).</summary>
public sealed record OfertaExpirada(
    Guid OfertaId,
    Guid PostulacionId,
    decimal MontoLiberado,
    string Moneda,
    DateTimeOffset Fecha) : IEventoDeDominio;
