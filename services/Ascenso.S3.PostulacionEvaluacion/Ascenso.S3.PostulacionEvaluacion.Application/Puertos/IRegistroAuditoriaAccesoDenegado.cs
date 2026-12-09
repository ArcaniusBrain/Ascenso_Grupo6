namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Entrada append-only para registrar intentos indebidos de acceso a datos socioeconómicos
/// o de acceso/retiro horizontal en s3_postulacion_evaluacion.auditoria_accesos_denegados (HU-01.1 E8/E9, HU-05.1 E7).
/// </summary>
public sealed record EntradaAuditoriaAccesoDenegado(
    Guid ActorUsuarioId,
    string ActorRol,
    string RecursoTipo,
    Guid RecursoId,
    string Accion,
    string Motivo,
    Guid CorrelationId,
    DateTimeOffset OcurridoEnUtc);

/// <summary>
/// Puerto append-only propio de S3 para trazabilidad de accesos denegados sin modificar el catálogo cerrado TipoDecision.
/// </summary>
public interface IRegistroAuditoriaAccesoDenegado
{
    Task RegistrarAsync(EntradaAuditoriaAccesoDenegado entrada, CancellationToken ct = default);
}
