using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

public sealed class ConflictoInteres : RaizDeAgregado<Guid>
{
    public const string BloqueoEvaluacion = "Declaraste un conflicto de interés con este postulante. No puedes participar en su evaluación.";
    public const string BloqueoDecision = "Declaraste un conflicto de interés con este postulante. No puedes decidir sobre su postulación.";
    public const string Duplicado = "Ya declaraste un conflicto de interés con este postulante.";

    public Guid UsuarioId { get; private set; }
    public Guid PostulanteId { get; private set; }
    public DateTimeOffset DeclaradoEnUtc { get; private set; }

    private ConflictoInteres() { }
    private ConflictoInteres(Guid usuario, Guid postulante, DateTimeOffset fecha) : base(Guid.NewGuid())
    {
        UsuarioId = usuario;
        PostulanteId = postulante;
        DeclaradoEnUtc = fecha.ToUniversalTime();
    }

    public static ConflictoInteres Declarar(Guid usuario, Guid postulante, DateTimeOffset fecha)
    {
        if (usuario == Guid.Empty || postulante == Guid.Empty || fecha == default)
            throw new ExcepcionDeDominio("Se requiere usuario, postulante y fecha.", "CONFLICTO_INVALIDO");
        return new(usuario, postulante, fecha);
    }
}
