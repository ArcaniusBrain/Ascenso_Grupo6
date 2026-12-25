using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;

/// <summary>
/// Evento de dominio emitido cuando todos los documentos obligatorios de una postulación quedan cargados
/// y esta transiciona de Recibida a EnVerificacion (HU-03.1, HU-03.2, DDD §15.1).
/// </summary>
public sealed record DocumentosCompletadosDominio(
    Guid PostulacionId,
    Guid PostulanteId,
    Guid CicloId,
    Guid ProgramaId,
    DateTimeOffset Fecha) : IEventoDeDominio;
