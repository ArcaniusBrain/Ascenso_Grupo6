using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

public sealed partial class Postulacion
{
    private HashSet<Guid> _conflictos = [];
    public Guid? ExcepcionAutorizadaPor { get; private set; }
    public DateTimeOffset? ExcepcionAutorizadaEnUtc { get; private set; }

    // Referencia transitoria para denegar acceso incluso antes de materializar las retiradas.
    public void CargarConflictos(IEnumerable<Guid> usuarios) => _conflictos = usuarios.ToHashSet();

    public bool TieneConflicto(Guid usuario) => _conflictos.Contains(usuario) ||
        _evaluadoresAsignados.Any(a => a.EvaluadorUsuarioId == usuario && a.RetiradaEnUtc != null);

    public void ExigirSinConflicto(Guid usuario, bool decision = false)
    {
        if (TieneConflicto(usuario))
            throw new ExcepcionDeDominio(decision ? ConflictoInteres.BloqueoDecision : ConflictoInteres.BloqueoEvaluacion,
                "ACCESO_DENEGADO_CONFLICTO");
    }

    public bool RetirarPorConflicto(ConflictoInteres conflicto)
    {
        if (conflicto.PostulanteId != PostulanteId) return false;
        var previa = _evaluadoresAsignados.SingleOrDefault(a =>
            a.EvaluadorUsuarioId == conflicto.UsuarioId && a.RetiradaEnUtc == null);
        if (previa is null) return false;
        previa.Retirar(conflicto.DeclaradoEnUtc);
        ExcepcionAutorizadaPor = null;
        ExcepcionAutorizadaEnUtc = null;
        IncrementarVersion();
        return true;
    }

    public bool ConfigurarEvaluadores(Comite comite, IReadOnlyList<Guid> usuarios, bool excepcion,
        Guid coordinador, DateTimeOffset fecha, int versionEsperada, Func<Guid, string?> nombre)
    {
        if (Estado != EstadoPostulacion.EnEvaluacion)
            throw new ExcepcionDeDominio("Esta postulación ya no está en evaluación.", "ESTADO_ASIGNACION_INVALIDO");
        ExigirSinConflicto(coordinador, decision: true);
        if (coordinador == Guid.Empty || fecha == default || comite.ProgramaId != ProgramaId)
            throw new ExcepcionDeDominio("Comité o responsable inválido.", "COMITE_INVALIDO");
        var ids = usuarios.ToHashSet();
        if (ids.Count != usuarios.Count || ids.Contains(Guid.Empty))
            throw new ExcepcionDeDominio("Selecciona evaluadores distintos.", "EVALUADOR_DUPLICADO");
        if (ids.Count < 2 && !(ids.Count == 1 && excepcion))
            throw new ExcepcionDeDominio("Cada postulación necesita al menos dos evaluadores. Asigna otro o autoriza una excepción.", "MINIMO_EVALUADORES");
        if (excepcion && ids.Count != 1)
            throw new ExcepcionDeDominio("La excepción solo corresponde a un evaluador.", "EXCEPCION_INVALIDA");
        foreach (var id in ids)
        {
            var miembro = comite.Miembros.SingleOrDefault(m => m.UsuarioId == id);
            if (miembro is null)
                throw new ExcepcionDeDominio($"{nombre(id) ?? "El evaluador"} no es miembro del comité de este programa.", "FUERA_COMITE");
            if (TieneConflicto(id))
                throw new ExcepcionDeDominio($"{miembro.Nombre} declaró un conflicto de interés con esta postulante y no puede evaluarla.", "EVALUADOR_CON_CONFLICTO");
            if (nombre(id) is null)
                throw new ExcepcionDeDominio("Solo se pueden agregar usuarios con rol de evaluador.", "ROL_EVALUADOR_REQUERIDO");
        }

        var actuales = _evaluadoresAsignados.Where(a => a.RetiradaEnUtc == null)
            .Select(a => a.EvaluadorUsuarioId).ToHashSet();
        if (actuales.SetEquals(ids) && excepcion == ExcepcionAutorizadaPor.HasValue) return false;
        if (Version != versionEsperada)
            throw new ExcepcionDeDominio("La asignación cambió. Actualiza la lista.", "ASIGNACION_DESACTUALIZADA");
        if (!actuales.IsSubsetOf(ids))
            throw new ExcepcionDeDominio("Conserva las asignaciones vigentes.", "ASIGNACION_VIGENTE");
        var vacantes = new Queue<Guid>(_evaluadoresAsignados.Where(a => a.RetiradaEnUtc.HasValue &&
            !_evaluadoresAsignados.Any(r => r.ReemplazaId == a.Id)).OrderBy(a => a.RetiradaEnUtc).ThenBy(a => a.Id).Select(a => a.Id));
        foreach (var id in usuarios.Where(id => !actuales.Contains(id)))
            _evaluadoresAsignados.Add(new AsignacionEvaluador(Id, id, fecha, coordinador,
                vacantes.TryDequeue(out var anterior) ? anterior : null));
        ExcepcionAutorizadaPor = excepcion ? coordinador : null;
        ExcepcionAutorizadaEnUtc = excepcion ? fecha.ToUniversalTime() : null;
        IncrementarVersion();
        return true;
    }
}
