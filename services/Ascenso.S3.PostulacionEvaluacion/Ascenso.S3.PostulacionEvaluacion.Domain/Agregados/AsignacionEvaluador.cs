using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

/// <summary>
/// Entidad interna de Postulacion que registra evaluadores o responsables asignados al caso
/// para el control de acceso a datos socioeconómicos (HU-01.1 E5, E9).
/// </summary>
public sealed class AsignacionEvaluador
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? ReemplazaId { get; private set; }
    public Guid? AsignadaPor { get; private set; }
    public DateTimeOffset? AsignadaEnUtc { get; private set; }
    public DateTimeOffset? RetiradaEnUtc { get; private set; }
    internal void Retirar(DateTimeOffset fecha) => RetiradaEnUtc ??= fecha;

    public Guid PostulacionId { get; private set; }
    public Guid EvaluadorUsuarioId { get; private set; }

    private AsignacionEvaluador()
    {
    }

    internal AsignacionEvaluador(Guid postulacionId, Guid evaluadorUsuarioId,
        DateTimeOffset? fecha = null, Guid? autor = null, Guid? reemplaza = null)
    {
        if (postulacionId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador de la postulación es obligatorio para la asignación.",
                "ASIGNACION_EVALUADOR_INVALIDA");
        }

        if (evaluadorUsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador del evaluador es obligatorio para la asignación.",
                "ASIGNACION_EVALUADOR_INVALIDA");
        }

        PostulacionId = postulacionId;
        EvaluadorUsuarioId = evaluadorUsuarioId;
        AsignadaEnUtc = fecha?.ToUniversalTime();
        AsignadaPor = autor;
        ReemplazaId = reemplaza;
    }
}
