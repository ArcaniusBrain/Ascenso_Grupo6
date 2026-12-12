namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

/// <summary>
/// Registro append-only propio de S3 para intentos indebidos de acceso a datos socioeconómicos
/// o de acceso/retiro horizontal (HU-01.1 E8/E9, HU-05.1 E7), sin alterar el catálogo cerrado TipoDecision.
/// </summary>
public sealed class AuditoriaAccesoDenegado
{
    public Guid Id { get; private set; }
    public Guid ActorUsuarioId { get; private set; }
    public string ActorRol { get; private set; } = string.Empty;
    public string RecursoTipo { get; private set; } = string.Empty;
    public Guid RecursoId { get; private set; }
    public string Accion { get; private set; } = string.Empty;
    public string Motivo { get; private set; } = string.Empty;
    public Guid CorrelationId { get; private set; }
    public DateTimeOffset OcurridoEnUtc { get; private set; }

    private AuditoriaAccesoDenegado()
    {
    }

    public static AuditoriaAccesoDenegado Crear(
        Guid actorUsuarioId,
        string actorRol,
        string recursoTipo,
        Guid recursoId,
        string accion,
        string motivo,
        Guid correlationId,
        DateTimeOffset ocurridoEnUtc)
    {
        return new AuditoriaAccesoDenegado
        {
            Id = Guid.NewGuid(),
            ActorUsuarioId = actorUsuarioId,
            ActorRol = (actorRol ?? string.Empty).Trim(),
            RecursoTipo = (recursoTipo ?? string.Empty).Trim(),
            RecursoId = recursoId,
            Accion = (accion ?? string.Empty).Trim(),
            Motivo = (motivo ?? string.Empty).Trim(),
            CorrelationId = correlationId == Guid.Empty ? Guid.NewGuid() : correlationId,
            OcurridoEnUtc = ocurridoEnUtc
        };
    }
}
