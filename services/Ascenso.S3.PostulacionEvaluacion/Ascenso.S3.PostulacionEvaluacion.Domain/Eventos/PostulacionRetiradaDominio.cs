using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;

/// <summary>
/// Evento de dominio emitido cuando una postulación pasa a estado Retirada (HU-05.1, D-9, DDD §9b).
/// </summary>
public sealed record PostulacionRetiradaDominio(
    Guid PostulacionId,
    Guid PostulanteId,
    Guid CicloId,
    Guid ProgramaId,
    MotivoRetiro Motivo,
    string? Justificacion,
    DateTimeOffset Fecha) : IEventoDeDominio;
