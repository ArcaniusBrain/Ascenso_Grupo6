using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Consecuencia por incumplimiento de las condiciones de permanencia (RF-25, HU-25.2). Mismos nombres que la
/// enumeración <c>Consecuencia</c> de S2 y de <c>contracts/openapi.yaml</c>. El orden es de gravedad (R41), no una
/// secuencia obligatoria: el coordinador elige cualquiera que contemple la política vigente (DDD-19).
/// </summary>
public enum Consecuencia
{
    LLAMADO_ATENCION = 1,
    SUSPENSION = 2,
    REVOCACION = 3
}

/// <summary>
/// Caso "No cumple" que S5 publica con <c>IncumplimientoDetectado.v1</c> y S4 proyecta localmente (design.md §4).
/// Es la entrada de <see cref="Beca.AplicarConsecuenciaPermanencia"/>.
/// </summary>
public sealed record CasoIncumplimiento(
    Guid EvaluacionCumplimientoId,
    Guid BecaId,
    CodigoPeriodo CodigoPeriodo,
    IReadOnlyList<string> CondicionesIncumplidas);

/// <summary>
/// Entidad interna de <see cref="Beca"/> con la consecuencia aplicada por un incumplimiento de permanencia
/// (DDD-18, HU-25.2). Una sola por evaluación de cumplimiento (Anexo B HU-25.2 #1, provisional).
/// </summary>
public sealed class ConsecuenciaPermanencia : Entidad<Guid>
{
    public Guid EvaluacionCumplimientoId { get; private set; }
    public CodigoPeriodo CodigoPeriodo { get; private set; } = null!;
    public IReadOnlyList<string> CondicionesIncumplidas { get; private set; } = [];
    public Consecuencia Tipo { get; private set; }

    /// <summary>Lo que el becario ve como siguiente paso (HU-25.2 FA-1, E4).</summary>
    public string SiguientePaso { get; private set; } = string.Empty;

    /// <summary>Justificación interna del coordinador; no se muestra al becario (Anexo B HU-25.2 #2, provisional).</summary>
    public Justificacion Justificacion { get; private set; } = null!;

    public Guid AutorId { get; private set; }
    public DateTimeOffset AplicadaUtc { get; private set; }

    private ConsecuenciaPermanencia()
    {
    }

    internal ConsecuenciaPermanencia(
        Guid id,
        CasoIncumplimiento caso,
        Consecuencia tipo,
        string siguientePaso,
        Justificacion justificacion,
        Guid autorId,
        DateTimeOffset aplicadaUtc)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la consecuencia es obligatorio.", "CONSECUENCIA_ID_INVALIDO");
        }

        if (autorId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El autor de la consecuencia es obligatorio.", "AUTOR_CONSECUENCIA_OBLIGATORIO");
        }

        EvaluacionCumplimientoId = caso.EvaluacionCumplimientoId;
        CodigoPeriodo = caso.CodigoPeriodo;
        CondicionesIncumplidas = caso.CondicionesIncumplidas.ToArray();
        Tipo = tipo;
        SiguientePaso = siguientePaso.Trim();
        Justificacion = justificacion;
        AutorId = autorId;
        AplicadaUtc = aplicadaUtc;
    }
}

/// <summary>
/// Resultado de <see cref="Beca.AplicarConsecuenciaPermanencia"/>: la consecuencia registrada y, según el tipo, la
/// suspensión creada (HU-21.1) o el monto no desembolsado que recupera el programa (HU-22.2).
/// </summary>
public sealed record ResultadoConsecuenciaPermanencia(
    ConsecuenciaPermanencia Consecuencia,
    Suspension? Suspension,
    Dinero? MontoNoDesembolsado);
