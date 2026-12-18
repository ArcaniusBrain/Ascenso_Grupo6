using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Domain.Eventos;

/// <summary>El becario solicitó una pausa de su beca (HU-27.1). La beca sigue Activa.</summary>
public sealed record PausaSolicitada(
    Guid BecaId,
    Guid SolicitudId,
    string Motivo,
    int DuracionMeses,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>El coordinador rechazó una solicitud de pausa (HU-27.1 FA-3). La beca sigue Activa.</summary>
public sealed record PausaRechazada(
    Guid BecaId,
    Guid SolicitudId,
    DateTimeOffset Fecha) : IEventoDeDominio;

/// <summary>La beca en pausa volvió a Activa tras una verificación académica favorable (HU-27.2).</summary>
public sealed record BecaReactivadaTrasPausa(
    Guid BecaId,
    Guid SuspensionId,
    DateTimeOffset Fecha) : IEventoDeDominio;

// BecaInactivada lo define RF-26 en EventosDominioBeca.cs; la pausa vencida lo reutiliza sin periodo de ventana.
