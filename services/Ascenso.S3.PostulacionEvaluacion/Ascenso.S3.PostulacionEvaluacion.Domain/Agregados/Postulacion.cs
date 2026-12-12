using Ascenso.S3.PostulacionEvaluacion.Domain.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;

/// <summary>
/// Agregado raíz Postulacion (DDD v3.3 §9b, §15.1, §17, HU-01.1, HU-05.1, D-9, ADR-25).
/// Congela la CopiaPerfil al momento de postular, inicializa los documentos requeridos en estado Faltante,
/// valida todas las transiciones mediante TransicionesPostulacion e incrementa Version en cada mutación.
/// </summary>
public sealed class Postulacion : RaizDeAgregado<Guid>
{
    public const string MensajeBloqueoRetiroEnEvaluacion =
        "Tu postulación ya está en evaluación. No se puede retirar.";

    private readonly List<DocumentoCargado> _documentos = [];
    private readonly List<AsignacionEvaluador> _evaluadoresAsignados = [];

    public Guid PostulanteId { get; private set; }
    public Guid CicloId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public CodigoPeriodo CodigoPeriodo { get; private set; } = null!;
    public EstadoPostulacion Estado { get; private set; }
    public CopiaPerfil CopiaPerfil { get; private set; } = null!;
    public DateTimeOffset FechaPostulacionUtc { get; private set; }
    public DateTimeOffset? FechaRetiroUtc { get; private set; }
    public MotivoRetiro? MotivoRetiro { get; private set; }
    public string? JustificacionRetiro { get; private set; }
    public Guid? OfertaPendienteId { get; private set; }

    public IReadOnlyCollection<DocumentoCargado> Documentos => _documentos.AsReadOnly();
    public IReadOnlyCollection<AsignacionEvaluador> EvaluadoresAsignados => _evaluadoresAsignados.AsReadOnly();

    private Postulacion()
    {
    }

    private Postulacion(
        Guid id,
        Guid postulanteId,
        Guid cicloId,
        Guid programaId,
        CodigoPeriodo codigoPeriodo,
        CopiaPerfil copiaPerfil,
        DateTimeOffset fechaPostulacionUtc,
        IEnumerable<DocumentoRequerido> documentosRequeridos)
        : base(id)
    {
        PostulanteId = postulanteId;
        CicloId = cicloId;
        ProgramaId = programaId;
        CodigoPeriodo = codigoPeriodo;
        Estado = EstadoPostulacion.Recibida;
        CopiaPerfil = copiaPerfil;
        FechaPostulacionUtc = fechaPostulacionUtc;

        foreach (var doc in documentosRequeridos)
        {
            _documentos.Add(new DocumentoCargado(
                Guid.NewGuid(),
                id,
                doc.Nombre,
                doc.Obligatorio));
        }

        Registrar(new PostulacionRecibidaDominio(
            Id,
            PostulanteId,
            CicloId,
            ProgramaId,
            CodigoPeriodo.Valor,
            FechaPostulacionUtc));
    }

    /// <summary>
    /// Crea una nueva postulación en estado Recibida con CopiaPerfil congelada y documentos requeridos en estado Faltante (HU-01.1, DDD §17).
    /// </summary>
    public static Postulacion Crear(
        Postulante postulante,
        CicloPostulacion ciclo,
        DateTimeOffset ahoraUtc,
        Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(postulante);
        ArgumentNullException.ThrowIfNull(ciclo);

        var copiaPerfil = postulante.TomarCopia(ahoraUtc);

        var postulacionId = id is { } especificado && especificado != Guid.Empty
            ? especificado
            : Guid.NewGuid();

        return new Postulacion(
            postulacionId,
            postulante.Id,
            ciclo.Id,
            ciclo.ProgramaId,
            ciclo.CodigoPeriodo,
            copiaPerfil,
            ahoraUtc,
            ciclo.Documentos);
    }

    /// <summary>
    /// Retira voluntariamente la postulación únicamente si el actor es el titular y el estado es Recibida o EnVerificacion (HU-05.1).
    /// </summary>
    public void RetirarVoluntariamente(
        Guid actorUsuarioId,
        string? justificacion,
        DateTimeOffset ahoraUtc)
    {
        if (actorUsuarioId == Guid.Empty || actorUsuarioId != PostulanteId)
        {
            throw new ExcepcionDeDominio(
                "No tienes permiso para retirar esta postulación.",
                "ACCESO_DENEGADO_RETIRO");
        }

        if (Estado == EstadoPostulacion.EnEvaluacion)
        {
            throw new ExcepcionDeDominio(
                MensajeBloqueoRetiroEnEvaluacion,
                "RETIRO_NO_PERMITIDO");
        }

        if (!TransicionesPostulacion.PermiteRetiroVoluntario(Estado))
        {
            throw new ExcepcionDeDominio(
                $"No es posible retirar una postulación en estado {Estado}.",
                "RETIRO_NO_PERMITIDO");
        }

        Estado = EstadoPostulacion.Retirada;
        MotivoRetiro = Agregados.MotivoRetiro.Voluntario;
        FechaRetiroUtc = ahoraUtc;
        JustificacionRetiro = string.IsNullOrWhiteSpace(justificacion)
            ? null
            : justificacion.Trim();

        IncrementarVersion();

        Registrar(new PostulacionRetiradaDominio(
            Id,
            PostulanteId,
            CicloId,
            ProgramaId,
            Agregados.MotivoRetiro.Voluntario,
            JustificacionRetiro,
            ahoraUtc));
    }

    public void MarcarEnVerificacion()
    {
        TransicionarA(EstadoPostulacion.EnVerificacion);
    }

    public void MarcarEnEvaluacion()
    {
        TransicionarA(EstadoPostulacion.EnEvaluacion);
    }

    public void MarcarNoElegible()
    {
        TransicionarA(EstadoPostulacion.NoElegible);
    }

    public void MarcarRechazada()
    {
        TransicionarA(EstadoPostulacion.Rechazada);
    }

    public void AsignarEvaluador(Guid evaluadorUsuarioId)
    {
        if (evaluadorUsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador del evaluador es obligatorio.",
                "ASIGNACION_EVALUADOR_INVALIDA");
        }

        if (_evaluadoresAsignados.Any(a => a.EvaluadorUsuarioId == evaluadorUsuarioId))
        {
            return;
        }

        _evaluadoresAsignados.Add(new AsignacionEvaluador(Id, evaluadorUsuarioId));
        IncrementarVersion();
    }

    public bool TieneEvaluadorAsignado(Guid evaluadorUsuarioId)
        => evaluadorUsuarioId != Guid.Empty &&
           _evaluadoresAsignados.Any(a => a.EvaluadorUsuarioId == evaluadorUsuarioId);

    /// <summary>
    /// Registra la oferta emitida desde S4 mientras la postulación permanece en evaluación.
    /// </summary>
    public void RegistrarOfertaEmitida(Guid ofertaId)
    {
        if (ofertaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador de la oferta es obligatorio.",
                "OFERTA_ID_INVALIDO");
        }

        if (Estado != EstadoPostulacion.EnEvaluacion)
        {
            throw new ExcepcionDeDominio(
                $"No se puede registrar una oferta emitida cuando la postulación está en estado {Estado}.",
                "TRANSICION_POSTULACION_INVALIDA");
        }

        OfertaPendienteId = ofertaId;
        IncrementarVersion();
    }

    /// <summary>
    /// Transiciona la postulación a Otorgada cuando S4 notifica OfertaAceptadaV1 (DDD §15.1).
    /// </summary>
    public void RegistrarOfertaAceptada(Guid ofertaId)
    {
        if (ofertaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador de la oferta es obligatorio.",
                "OFERTA_ID_INVALIDO");
        }

        ExigirTransicionPermitida(EstadoPostulacion.Otorgada);

        OfertaPendienteId = ofertaId;
        Estado = EstadoPostulacion.Otorgada;
        IncrementarVersion();
    }

    /// <summary>
    /// Transiciona la postulación a Retirada cuando S4 notifica OfertaRechazadaV1 u OfertaExpiradaV1 (DDD §15.1, D-9).
    /// </summary>
    public void RegistrarOfertaCerrada(
        Guid ofertaId,
        MotivoRetiro motivo,
        DateTimeOffset ahoraUtc)
    {
        if (ofertaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador de la oferta es obligatorio.",
                "OFERTA_ID_INVALIDO");
        }

        if (motivo is not (Agregados.MotivoRetiro.OfertaRechazada or Agregados.MotivoRetiro.OfertaExpirada))
        {
            throw new ExcepcionDeDominio(
                "El cierre por oferta solo admite motivo OfertaRechazada u OfertaExpirada.",
                "MOTIVO_RETIRO_INVALIDO");
        }

        ExigirTransicionPermitida(EstadoPostulacion.Retirada);

        OfertaPendienteId = ofertaId;
        Estado = EstadoPostulacion.Retirada;
        MotivoRetiro = motivo;
        FechaRetiroUtc = ahoraUtc;
        IncrementarVersion();

        Registrar(new PostulacionRetiradaDominio(
            Id,
            PostulanteId,
            CicloId,
            ProgramaId,
            motivo,
            JustificacionRetiro,
            ahoraUtc));
    }

    private void TransicionarA(EstadoPostulacion destino)
    {
        ExigirTransicionPermitida(destino);
        Estado = destino;
        IncrementarVersion();
    }

    private void ExigirTransicionPermitida(EstadoPostulacion destino)
    {
        if (!TransicionesPostulacion.Permite(Estado, destino))
        {
            throw new ExcepcionDeDominio(
                $"No se permite la transición de postulación de {Estado} a {destino}.",
                "TRANSICION_POSTULACION_INVALIDA");
        }
    }
}
