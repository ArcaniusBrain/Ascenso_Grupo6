using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

public sealed record Consolidacion(decimal Total, bool? Discrepancia, Guid[] Evaluaciones,
    Guid[] Asignaciones, DateTimeOffset Fecha);
public sealed record Seleccion(string Origen, Guid DecididaPor, DateTimeOffset Fecha,
    string Justificacion, int PuestoOriginal, Guid Operacion);
public sealed record ListaEspera(int Puesto, DateOnly VigenteHasta, Guid Autor, DateTimeOffset Fecha);

public sealed partial class Postulacion
{
    public Consolidacion? Consolidado { get; private set; }
    public Seleccion? Seleccion { get; private set; }
    public ListaEspera? Espera { get; private set; }

    public AsignacionEvaluador[] Vigentes() => EvaluadoresAsignados
        .Where(a => a.RetiradaEnUtc == null && !TieneConflicto(a.EvaluadorUsuarioId))
        .OrderBy(a => a.Id).ToArray();

    public bool ConsolidacionVigente() => Estado == EstadoPostulacion.EnEvaluacion &&
        Consolidado is { } c && c.Asignaciones.SequenceEqual(Vigentes().Select(a => a.Id));

    public void Consolidar(Consolidacion resultado)
    {
        if (Consolidado != null || Estado != EstadoPostulacion.EnEvaluacion ||
            !resultado.Asignaciones.SequenceEqual(Vigentes().Select(a => a.Id)) ||
            resultado.Evaluaciones.Distinct().Count() != resultado.Asignaciones.Length ||
            resultado.Asignaciones.Length < (ExcepcionAutorizadaPor.HasValue ? 1 : 2))
            throw new ExcepcionDeDominio("Consolidación inválida o ya registrada.", "SELECCION_CONFLICTO");
        Consolidado = resultado;
        IncrementarVersion();
    }

    public void Seleccionar(Seleccion decision)
    {
        ExigirSinConflicto(decision.DecididaPor, decision: true);
        if (!ConsolidacionVigente() || Seleccion != null || decision.DecididaPor == Guid.Empty ||
            decision.Operacion == Guid.Empty || string.IsNullOrWhiteSpace(decision.Justificacion))
            throw new ExcepcionDeDominio("Selección inválida o repetida.", "SELECCION_CONFLICTO");
        Seleccion = decision;
        IncrementarVersion();
    }

    public void IncluirEnEspera(ListaEspera entrada, DateOnly hoy)
    {
        ExigirSinConflicto(entrada.Autor, decision: true);
        if (!ConsolidacionVigente() || Seleccion != null || Espera != null || entrada.Puesto < 1 ||
            entrada.Autor == Guid.Empty || entrada.VigenteHasta <= hoy)
            throw new ExcepcionDeDominio("No se puede incorporar a la lista.", "SELECCION_CONFLICTO");
        Espera = entrada;
        IncrementarVersion();
    }

    public bool EnEspera(DateOnly hoy) => ConsolidacionVigente() && Seleccion == null &&
        OfertaPendienteId == null && Espera is { } e && hoy < e.VigenteHasta;
}