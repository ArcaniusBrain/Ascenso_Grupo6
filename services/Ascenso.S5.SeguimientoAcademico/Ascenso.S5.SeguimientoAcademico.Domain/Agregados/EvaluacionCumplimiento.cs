using Ascenso.S5.SeguimientoAcademico.Domain.Eventos;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S5.SeguimientoAcademico.Domain.Agregados;

/// <summary>Resultado global de la evaluación de permanencia (DDD_v3.3 §12).</summary>
public enum ResultadoGlobal
{
    CUMPLE = 1,
    NO_CUMPLE = 2
}

/// <summary>
/// Consecuencia aplicada por incumplimiento (DDD_v3.3 §12, HU-25.2). Mismos nombres que en S2, S4 y
/// <c>contracts/openapi.yaml</c>; el orden es de gravedad (R41), no una secuencia obligatoria (DDD-19).
/// </summary>
public enum Consecuencia
{
    LLAMADO_ATENCION = 1,
    SUSPENSION = 2,
    REVOCACION = 3
}

/// <summary>Marca del coordinador sobre una condición de permanencia (entrada de la evaluación, HU-25.1 paso 6).</summary>
public sealed record MarcaCondicion(string? Condicion, bool? Cumple);

/// <summary>
/// Resultado de una condición de permanencia evaluada (DDD_v3.3 §12). Guarda la etiqueta evaluada, no una
/// referencia a las condiciones del programa, para que un cambio posterior en HU-11.2 no reescriba lo evaluado.
/// </summary>
public sealed class ResultadoCondicion
{
    public int Orden { get; private set; }
    public string Condicion { get; private set; } = string.Empty;
    public bool Cumple { get; private set; }

    private ResultadoCondicion()
    {
    }

    internal ResultadoCondicion(int orden, string condicion, bool cumple)
    {
        Orden = orden;
        Condicion = condicion;
        Cumple = cumple;
    }
}

/// <summary>
/// Agregado EvaluacionCumplimiento (DDD_v3.3 §12, RF-25, HU-25.1): evaluación de las condiciones de permanencia
/// sobre un reporte académico. Protege: una evaluación por reporte (índice único y <c>ExisteParaReporte</c>),
/// todas las condiciones marcadas y el resultado derivado de las marcas. Su único método de modificación es
/// <see cref="RegistrarConsecuencia"/>, que refleja la consecuencia que S4 aplicó sobre la beca (HU-25.2, DDD-18).
/// </summary>
public sealed class EvaluacionCumplimiento : RaizDeAgregado<Guid>
{
    private readonly List<ResultadoCondicion> _resultados = [];

    public Guid ReporteId { get; private set; }
    public Guid BecaId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public CodigoPeriodo Periodo { get; private set; } = null!;
    public ResultadoGlobal Resultado { get; private set; }
    public Guid EvaluadorId { get; private set; }
    public DateTimeOffset EvaluadoUtc { get; private set; }

    /// <summary>Consecuencia aplicada en S4 por este incumplimiento (HU-25.2); nula mientras no se aplique.</summary>
    public Consecuencia? Consecuencia { get; private set; }

    /// <summary>Siguiente paso que ve el becario (HU-25.2 E4). La justificación interna no llega a S5.</summary>
    public string? SiguientePaso { get; private set; }

    public DateTimeOffset? ConsecuenciaAplicadaUtc { get; private set; }

    public IReadOnlyList<ResultadoCondicion> Resultados => _resultados.OrderBy(r => r.Orden).ToList().AsReadOnly();

    public IReadOnlyList<string> CondicionesIncumplidas =>
        Resultados.Where(r => !r.Cumple).Select(r => r.Condicion).ToList().AsReadOnly();

    private EvaluacionCumplimiento()
    {
    }

    private EvaluacionCumplimiento(
        Guid id,
        Guid reporteId,
        Guid becaId,
        Guid programaId,
        CodigoPeriodo periodo,
        Guid evaluadorId,
        DateTimeOffset evaluadoUtc)
        : base(id)
    {
        ReporteId = reporteId;
        BecaId = becaId;
        ProgramaId = programaId;
        Periodo = periodo;
        EvaluadorId = evaluadorId;
        EvaluadoUtc = evaluadoUtc;
    }

    /// <summary>
    /// Evalúa el reporte frente a las condiciones vigentes del programa (HU-25.1 pasos 5–8). Exige una marca por
    /// cada condición (FA-3, mensaje literal) y rechaza marcas de condiciones que el programa ya no tiene. Con alguna
    /// condición no cumplida el resultado es <see cref="ResultadoGlobal.NO_CUMPLE"/> y registra
    /// <see cref="IncumplimientoDetectado"/>; no cambia el estado de la beca.
    /// </summary>
    public static EvaluacionCumplimiento Evaluar(
        Guid id,
        ReporteAcademico reporte,
        Guid programaId,
        CondicionesPermanenciaPrograma? condiciones,
        IReadOnlyCollection<MarcaCondicion>? marcas,
        Guid evaluadorId,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(reporte);

        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la evaluación es obligatorio.", "EVALUACION_ID_INVALIDO");
        }

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El programa de la beca es obligatorio.", "PROGRAMA_ID_INVALIDO");
        }

        if (evaluadorId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El autor de la evaluación es obligatorio.", "AUTOR_OBLIGATORIO");
        }

        if (condiciones is null)
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.ProgramaSinCondiciones, "PROGRAMA_SIN_CONDICIONES");
        }

        var etiquetas = condiciones.Enumerar();
        var marcasPorCondicion = IndexarMarcas(marcas ?? []);

        if (marcasPorCondicion.Keys.Any(c => !etiquetas.Contains(c, StringComparer.OrdinalIgnoreCase)))
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.CondicionesDesactualizadas, "CONDICIONES_DESACTUALIZADAS");
        }

        var evaluacion = new EvaluacionCumplimiento(
            id,
            reporte.Id,
            reporte.BecaId,
            programaId,
            reporte.Periodo,
            evaluadorId,
            ahoraUtc);

        for (var i = 0; i < etiquetas.Count; i++)
        {
            if (!marcasPorCondicion.TryGetValue(etiquetas[i], out var cumple) || cumple is null)
            {
                throw new ExcepcionDeDominio(MensajesSeguimiento.CondicionSinMarcar, "CONDICION_SIN_MARCAR");
            }

            evaluacion._resultados.Add(new ResultadoCondicion(i + 1, etiquetas[i], cumple.Value));
        }

        var incumplidas = evaluacion.CondicionesIncumplidas;
        evaluacion.Resultado = incumplidas.Count == 0 ? ResultadoGlobal.CUMPLE : ResultadoGlobal.NO_CUMPLE;

        if (evaluacion.Resultado == ResultadoGlobal.NO_CUMPLE)
        {
            evaluacion.Registrar(new IncumplimientoDetectado(
                evaluacion.Id,
                evaluacion.ReporteId,
                evaluacion.BecaId,
                evaluacion.Periodo.Valor,
                incumplidas,
                ahoraUtc));
        }

        return evaluacion;
    }

    /// <summary>
    /// Registra la consecuencia que S4 aplicó al consumir <c>ConsecuenciaPermanenciaAplicada.v1</c> (DDD_v3.3 §12,
    /// DDD-18; design.md §7). Solo se admite sobre un resultado <see cref="ResultadoGlobal.NO_CUMPLE"/>. Es idempotente:
    /// si ya hay una consecuencia registrada no cambia nada y devuelve <c>false</c>. Sube la versión una vez.
    /// </summary>
    public bool RegistrarConsecuencia(Consecuencia tipo, string? siguientePaso, DateTimeOffset aplicadaUtc)
    {
        if (Resultado != ResultadoGlobal.NO_CUMPLE)
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.ConsecuenciaSinIncumplimiento, "CONSECUENCIA_SIN_INCUMPLIMIENTO");
        }

        if (Consecuencia is not null)
        {
            return false;
        }

        if (!Enum.IsDefined(tipo))
        {
            throw new ExcepcionDeDominio("La consecuencia no es válida.", "CONSECUENCIA_INVALIDA");
        }

        if (string.IsNullOrWhiteSpace(siguientePaso))
        {
            throw new ExcepcionDeDominio(MensajesSeguimiento.SiguientePasoObligatorio, "SIGUIENTE_PASO_OBLIGATORIO");
        }

        Consecuencia = tipo;
        SiguientePaso = siguientePaso.Trim();
        ConsecuenciaAplicadaUtc = aplicadaUtc;
        IncrementarVersion();
        return true;
    }

    private static Dictionary<string, bool?> IndexarMarcas(IReadOnlyCollection<MarcaCondicion> marcas)
    {
        var resultado = new Dictionary<string, bool?>(StringComparer.OrdinalIgnoreCase);
        foreach (var marca in marcas)
        {
            var condicion = (marca?.Condicion ?? string.Empty).Trim();
            if (condicion.Length == 0)
            {
                continue;
            }

            if (!resultado.TryAdd(condicion, marca!.Cumple))
            {
                throw new ExcepcionDeDominio(MensajesSeguimiento.CondicionDuplicada, "CONDICION_DUPLICADA");
            }
        }

        return resultado;
    }
}
