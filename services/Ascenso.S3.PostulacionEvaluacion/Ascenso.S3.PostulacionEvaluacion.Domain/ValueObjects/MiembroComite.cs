using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;

public sealed record MiembroComite
{
    public Guid UsuarioId { get; private init; }
    public string Nombre { get; private init; }
    public bool EsJefatura { get; private init; }

    public MiembroComite(Guid usuarioId, string nombre, bool esJefatura)
    {
        if (usuarioId == Guid.Empty || string.IsNullOrWhiteSpace(nombre))
            throw new ExcepcionDeDominio("El evaluador no es válido.", "EVALUADOR_INVALIDO");

        UsuarioId = usuarioId;
        Nombre = nombre.Trim();
        EsJefatura = esJefatura;
    }
}
