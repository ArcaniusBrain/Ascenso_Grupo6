using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;

/// <summary>
/// Evento de dominio emitido cuando un ciclo de postulación pasa a estado publicado (HU-02.2, DDD §9a).
/// </summary>
public sealed record CicloPublicadoDominio(
    Guid CicloId,
    Guid ProgramaId,
    string CodigoPeriodo,
    int CupoNuevos,
    DateOnly FechaApertura,
    DateOnly FechaCierre,
    DateTimeOffset Fecha) : IEventoDeDominio;
