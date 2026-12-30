using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

public sealed record CriterioAplicado(Guid Id, string Nombre, decimal Peso, decimal Minimo, decimal Maximo);
public sealed record Puntuacion(Guid CriterioId, [property: System.Text.Json.Serialization.JsonRequired] decimal Puntos, string? Comentario);

public sealed class RubricaAplicada
{
    public Guid Id { get; }
    public Guid CicloId { get; }
    public int Version { get; }
    public IReadOnlyList<CriterioAplicado> Criterios { get; }

    public string? Metodo { get; }
    public decimal? Umbral { get; }

    public RubricaAplicada(Guid id, Guid cicloId, int version, IReadOnlyList<CriterioAplicado> criterios,
        string? metodo = null, decimal? umbral = null)
    {
        if (id == Guid.Empty || cicloId == Guid.Empty || version < 0 || criterios is not { Count: > 0 })
            throw new ExcepcionDeDominio("Rúbrica incompleta.", "RUBRICA_INVALIDA");
        var ids = new HashSet<Guid>();
        foreach (var c in criterios)
        {
            if (c is null || c.Id == Guid.Empty || !ids.Add(c.Id) || c.Peso is <= 0 or > 100)
                throw new ExcepcionDeDominio("Criterio o peso inválido.", "CRITERIO_INVALIDO");
            if (string.IsNullOrWhiteSpace(c.Nombre))
                throw new ExcepcionDeDominio("El criterio necesita un nombre.", "CRITERIO_INVALIDO");
            if (c.Minimo >= c.Maximo)
                throw new ExcepcionDeDominio("El valor mínimo del rango debe ser menor que el máximo.", "RANGO_INVALIDO");
        }
        var suma = criterios.Sum(c => c.Peso);
        if (suma != 100)
            throw new ExcepcionDeDominio($"Los pesos suman {suma} %. Deben sumar 100 %.", "PESO_INVALIDO");
        Id = id;
        CicloId = cicloId;
        Version = version;
        Metodo = metodo;
        Umbral = umbral;
        Criterios = Array.AsReadOnly(criterios.ToArray());
    }
}

public sealed class Evaluacion : RaizDeAgregado<Guid>
{
    private Evaluacion() { }
    public Guid PostulacionId { get; private set; }
    public Guid EvaluadorId { get; private set; }
    public Guid RubricaAplicadaId { get; private set; }
    public IReadOnlyList<Puntuacion> Puntuaciones { get; private set; } = [];
    public string? Observaciones { get; private set; }
    public DateTimeOffset ActualizadaUtc { get; private set; }
    public DateTimeOffset? EnviadaUtc { get; private set; }

    public Evaluacion(Guid postulacion, Guid evaluador, RubricaAplicada rubrica) : base(Guid.NewGuid())
    {
        if (postulacion == Guid.Empty || evaluador == Guid.Empty)
            throw new ExcepcionDeDominio("Evaluación inválida.", "EVALUACION_INVALIDA");
        PostulacionId = postulacion;
        EvaluadorId = evaluador;
        RubricaAplicadaId = rubrica.Id;
    }

    public void Guardar(RubricaAplicada rubrica, int version, IReadOnlyList<Puntuacion> notas,
        string? observaciones, bool enviar, DateTimeOffset ahora)
    {
        if (EnviadaUtc.HasValue || Version != version || rubrica.Id != RubricaAplicadaId)
            throw new ExcepcionDeDominio("Evaluación enviada o desactualizada. Actualiza la vista.", "EVALUACION_CONFLICTO");
        var vistos = new HashSet<Guid>();
        foreach (var n in notas)
        {
            if (n is null || !vistos.Add(n.CriterioId) ||
                rubrica.Criterios.FirstOrDefault(c => c.Id == n.CriterioId) is not { } c)
                throw new ExcepcionDeDominio("Criterio desconocido o repetido.", "CRITERIO_INVALIDO");
            if (n.Puntos < c.Minimo || n.Puntos > c.Maximo)
                throw new ExcepcionDeDominio($"La puntuación de '{c.Nombre}' debe estar entre {c.Minimo} y {c.Maximo}.", "PUNTOS_INVALIDOS");
        }
        if (enviar && rubrica.Criterios.FirstOrDefault(c => !vistos.Contains(c.Id)) is { } falta)
            throw new ExcepcionDeDominio($"Falta puntuar: {falta.Nombre}.", "EVALUACION_INCOMPLETA");
        Puntuaciones = Array.AsReadOnly(notas.ToArray());
        Observaciones = observaciones;
        ActualizadaUtc = ahora;
        if (enviar) EnviadaUtc = ahora;
        IncrementarVersion();
    }
}