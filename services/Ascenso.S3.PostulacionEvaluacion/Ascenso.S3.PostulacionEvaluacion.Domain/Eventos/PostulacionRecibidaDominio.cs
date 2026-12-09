using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;

/// <summary>
/// Evento de dominio emitido cuando se recibe y registra una nueva postulación (HU-01.1, DDD §9b).
/// </summary>
public sealed record PostulacionRecibidaDominio(
    Guid PostulacionId,
    Guid PostulanteId,
    Guid CicloId,
    Guid ProgramaId,
    string CodigoPeriodo,
    DateTimeOffset Fecha) : IEventoDeDominio;
