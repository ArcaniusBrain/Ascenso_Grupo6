using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;

public interface IPoliticaTotal
{
    decimal? Calcular(RubricaAplicada rubrica, Evaluacion evaluacion);
}

public sealed record Calculo(Consolidacion? Resultado, string? Pendiente);

public sealed class ConsolidadorPuntuaciones(IPoliticaTotal politica)
{
    public Calculo Calcular(Postulacion p, RubricaAplicada rubrica, IEnumerable<Evaluacion> evaluaciones,
        DateTimeOffset ahora)
    {
        if (p.Estado != EstadoPostulacion.EnEvaluacion || p.CicloId != rubrica.CicloId)
            return new(null, "Postulación fuera de evaluación.");
        if (p.Consolidado != null)
            return new(null, p.ConsolidacionVigente() ? "Ya consolidada." : "Requiere revisión de asignaciones.");
        var activos = p.Vigentes();
        var requeridos = Math.Max(activos.Length, p.ExcepcionAutorizadaPor.HasValue ? 1 : 2);
        var enviadas = evaluaciones.Where(e => e.PostulacionId == p.Id && e.RubricaAplicadaId == rubrica.Id &&
            e.EnviadaUtc.HasValue && activos.Any(a => a.EvaluadorUsuarioId == e.EvaluadorId)).ToArray();
        var n = enviadas.Select(e => e.EvaluadorId).Distinct().Count();
        if (n != requeridos || n != enviadas.Length)
            return new(null, $"Pendiente: {n} de {requeridos} evaluaciones enviadas.");
        if (rubrica.Metodo != "PROMEDIO")
            return new(null, "Define el método de consolidación del programa.");
        var valores = enviadas.Select(e => politica.Calcular(rubrica, e)).ToArray();
        if (valores.Any(v => !v.HasValue)) return new(null, "Falta definir la fórmula del total individual.");
        var totales = valores.Select(v => v!.Value).ToArray();
        bool? diferencia = n == 1 ? false : null;
        if (n == 2 && rubrica.Umbral is decimal umbral && Math.Abs(totales[0] - totales[1]) != umbral)
            diferencia = Math.Abs(totales[0] - totales[1]) > umbral;
        return new(new(totales.Average(), diferencia, enviadas.Select(e => e.Id).ToArray(),
            activos.Select(a => a.Id).ToArray(), ahora), null);
    }
}

public sealed record Fondos(decimal Disponible, int CupoDisponible, decimal Monto);
public sealed record Posicion(Guid Id, int Puesto, decimal Total, bool? Discrepancia, bool Dentro, bool Empate, int Version);
public sealed record Ranking(int Cupo, bool Insuficiente, Posicion[] Filas)
{
    public static Ranking Generar(IEnumerable<Postulacion> casos, int nuevos, Fondos fondos)
    {
        if (fondos.Monto <= 0 || fondos.Disponible < 0 || fondos.CupoDisponible < 0)
            throw new ExcepcionDeDominio("Disponibilidad incompleta.", "FONDOS_NO_DISPONIBLES");
        var limite = Math.Min(nuevos, fondos.CupoDisponible);
        var cupo = (int)Math.Min(limite, decimal.Floor(fondos.Disponible / fondos.Monto));
        var orden = casos.Where(p => p.ConsolidacionVigente()).OrderByDescending(p => p.Consolidado!.Total)
            .ThenBy(p => p.Id).ToArray();
        decimal? corte = cupo > 0 && cupo < orden.Length &&
            orden[cupo - 1].Consolidado!.Total == orden[cupo].Consolidado!.Total ? orden[cupo].Consolidado!.Total : null;
        return new(cupo, cupo < limite, orden.Select((p, i) => new Posicion(p.Id, i + 1, p.Consolidado!.Total,
            p.Consolidado.Discrepancia, i < cupo && p.Consolidado.Total != corte, p.Consolidado.Total == corte, p.Version)).ToArray());
    }

    public void Validar(Guid[] ids, string motivo, int nuevos, Fondos fondos)
    {
        if (string.IsNullOrWhiteSpace(motivo))
            throw new ExcepcionDeDominio("Escribe la justificación de esta decisión.", "FALTA_JUSTIFICACION");
        if (ids.Length == 0 || ids.Distinct().Count() != ids.Length || ids.Any(id => !Filas.Any(f => f.Id == id)))
            throw new ExcepcionDeDominio("Selección inválida.", "SELECCION_INVALIDA");
        if (ids.Length > Math.Min(nuevos, fondos.CupoDisponible))
            throw new ExcepcionDeDominio("La selección supera el cupo disponible del programa.", "CUPO_INVALIDO");
        if (ids.Length > Cupo)
            throw new ExcepcionDeDominio("La selección supera el presupuesto disponible del programa.", "PRESUPUESTO_INVALIDO");
    }
}