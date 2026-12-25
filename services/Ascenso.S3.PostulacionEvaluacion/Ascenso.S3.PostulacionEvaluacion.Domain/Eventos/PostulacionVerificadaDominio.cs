using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;

/// <summary>
/// Evento de dominio emitido al concluir la verificación automática de elegibilidad (HU-04.1, DDD §15.1).
/// </summary>
public sealed record PostulacionVerificadaDominio(
    Guid PostulacionId,
    bool EsElegible,
    DateTimeOffset Fecha) : IEventoDeDominio;
