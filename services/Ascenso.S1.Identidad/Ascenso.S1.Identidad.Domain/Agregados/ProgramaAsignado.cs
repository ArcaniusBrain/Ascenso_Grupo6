namespace Ascenso.S1.Identidad.Domain.Agregados;

/// <summary>
/// Programa asignado a un usuario con el rol de coordinador (HU-37.1, DDD v3.3 Context Map).
/// Es parte del agregado <see cref="Usuario"/>: solo guarda el identificador del programa de S2,
/// sin validarlo contra S2 porque ADR-02 no permite la llamada S1 → S2.
/// </summary>
public sealed class ProgramaAsignado
{
    public Guid ProgramaId { get; private set; }

    private ProgramaAsignado()
    {
    }

    internal ProgramaAsignado(Guid programaId)
    {
        ProgramaId = programaId;
    }
}
