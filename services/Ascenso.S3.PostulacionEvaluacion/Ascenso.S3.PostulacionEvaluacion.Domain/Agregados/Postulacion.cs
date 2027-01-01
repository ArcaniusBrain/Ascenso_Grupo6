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
public sealed partial class Postulacion : RaizDeAgregado<Guid>
{
    public const string MensajeBloqueoRetiroEnEvaluacion =
        "Tu postulación ya está en evaluación. No se puede retirar.";

    public const string MensajeMotivoRechazoObligatorio =
        "Indica el motivo del rechazo.";

    public const string MensajeJustificacionAnulacionObligatoria =
        "Indica la justificación para anular este resultado.";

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
    public MotivoNoElegibilidad? MotivoNoElegibilidad { get; private set; }
    public DateTimeOffset? VerificadaEnUtc { get; private set; }
    public ViaDatosAcademicos? ViaPromedioVerificado { get; private set; }
    public string? OrigenPromedioVerificado { get; private set; }

    public IReadOnlyCollection<DocumentoCargado> Documentos => _documentos.AsReadOnly();
    public IReadOnlyCollection<AsignacionEvaluador> EvaluadoresAsignados => _evaluadoresAsignados.AsReadOnly();

    public bool TieneDocumentosObligatoriosCompletos =>
        _documentos.Where(d => d.Obligatorio).All(d => d.EstaCargadoOValidado);

    public IReadOnlyList<DocumentoCargado> ObtenerDocumentosObligatoriosPendientes()
        => _documentos.Where(d => d.Obligatorio && !d.EstaCargadoOValidado).ToList();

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

    /// <summary>
    /// Registra la carga o resubida de un documento de soporte con ReferenciaArchivo privada (HU-03.1, HU-03.2, ADR-06, ADR-17, ADR-25).
    /// Si todos los documentos obligatorios quedan cargados, transiciona automáticamente de Recibida a EnVerificacion.
    /// </summary>
    public DocumentoCargado CargarDocumento(
        Guid documentoId,
        ReferenciaArchivo referencia,
        string nombreArchivoOriginal,
        string? tipoMime,
        long tamanoBytes,
        DateOnly hoyNegocioUtc4,
        DateTimeOffset ahoraUtc)
    {
        if (Estado != EstadoPostulacion.Recibida)
        {
            throw new ExcepcionDeDominio(
                $"No se pueden cargar documentos cuando la postulación está en estado {Estado}.",
                "ESTADO_NO_PERMITE_CARGA_DOCUMENTO");
        }

        var documento = ObtenerDocumento(documentoId);
        var huboCambio = documento.RegistrarCarga(
            referencia,
            nombreArchivoOriginal,
            tipoMime,
            tamanoBytes,
            hoyNegocioUtc4,
            ahoraUtc);

        if (!huboCambio)
        {
            return documento;
        }

        if (TieneDocumentosObligatoriosCompletos)
        {
            ExigirTransicionPermitida(EstadoPostulacion.EnVerificacion);
            Estado = EstadoPostulacion.EnVerificacion;
            Registrar(new DocumentosCompletadosDominio(
                Id,
                PostulanteId,
                CicloId,
                ProgramaId,
                ahoraUtc));
        }

        IncrementarVersion();
        return documento;
    }

    /// <summary>
    /// Rechaza un documento cargado en estado Recibida exigiendo motivo obligatorio y fecha límite de resubida en UTC-4 (HU-03.2, R20, ADR-25).
    /// </summary>
    public DocumentoCargado RechazarDocumento(
        Guid documentoId,
        string? motivo,
        FechaLimite fechaLimiteResubida,
        Guid coordinadorId,
        DateTimeOffset ahoraUtc)
    {
        if (Estado != EstadoPostulacion.Recibida)
        {
            throw new ExcepcionDeDominio(
                $"Solo se pueden rechazar documentos cuando la postulación está en estado Recibida (estado actual: {Estado}).",
                "ESTADO_NO_PERMITE_RECHAZO_DOCUMENTO");
        }

        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ExcepcionDeDominio(
                MensajeMotivoRechazoObligatorio,
                "MOTIVO_RECHAZO_OBLIGATORIO");
        }

        return RechazarDocumento(
            documentoId,
            new Justificacion(motivo),
            fechaLimiteResubida,
            coordinadorId,
            ahoraUtc);
    }

    /// <summary>
    /// Rechaza un documento cargado en estado Recibida exigiendo motivo obligatorio y fecha límite de resubida en UTC-4 (HU-03.2, R20, ADR-25).
    /// </summary>
    public DocumentoCargado RechazarDocumento(
        Guid documentoId,
        Justificacion? motivo,
        FechaLimite fechaLimiteResubida,
        Guid coordinadorId,
        DateTimeOffset ahoraUtc)
    {
        if (Estado != EstadoPostulacion.Recibida)
        {
            throw new ExcepcionDeDominio(
                $"Solo se pueden rechazar documentos cuando la postulación está en estado Recibida (estado actual: {Estado}).",
                "ESTADO_NO_PERMITE_RECHAZO_DOCUMENTO");
        }

        if (motivo is null)
        {
            throw new ExcepcionDeDominio(
                MensajeMotivoRechazoObligatorio,
                "MOTIVO_RECHAZO_OBLIGATORIO");
        }

        if (fechaLimiteResubida is null)
        {
            throw new ExcepcionDeDominio(
                "La fecha límite de resubida es obligatoria.",
                "FECHA_LIMITE_RESUBIDA_OBLIGATORIA");
        }

        var documento = ObtenerDocumento(documentoId);
        documento.RegistrarRechazo(motivo, fechaLimiteResubida, coordinadorId, ahoraUtc);
        IncrementarVersion();
        return documento;
    }

    /// <summary>
    /// Si la postulación permanece en Recibida y no tiene documentos obligatorios pendientes, la transiciona a EnVerificacion.
    /// Si falta al menos un documento obligatorio, mantiene Recibida y lanza excepción de dominio (HU-04.1).
    /// </summary>
    public void IniciarVerificacionSiCompleta(DateTimeOffset ahoraUtc)
    {
        if (Estado == EstadoPostulacion.EnVerificacion)
        {
            return;
        }

        if (Estado != EstadoPostulacion.Recibida)
        {
            ExigirTransicionPermitida(EstadoPostulacion.EnVerificacion);
        }

        if (!TieneDocumentosObligatoriosCompletos)
        {
            throw new ExcepcionDeDominio(
                "La postulación está incompleta. Faltan documentos obligatorios por cargar.",
                "POSTULACION_INCOMPLETA");
        }

        ExigirTransicionPermitida(EstadoPostulacion.EnVerificacion);
        Estado = EstadoPostulacion.EnVerificacion;
        IncrementarVersion();

        Registrar(new DocumentosCompletadosDominio(
            Id,
            PostulanteId,
            CicloId,
            ProgramaId,
            ahoraUtc));
    }

    /// <summary>
    /// Registra el resultado de la verificación automática de elegibilidad sobre una postulación en EnVerificacion (HU-04.1, C5, R35).
    /// Si el promedio requerido aún está pendiente, mantiene EnVerificacion sin inventar transición a NoElegible (Anexo B HU-04.1 #3).
    /// </summary>
    public void RegistrarVerificacion(
        ResultadoVerificacionElegibilidad resultado,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(resultado);

        if (Estado != EstadoPostulacion.EnVerificacion)
        {
            throw new ExcepcionDeDominio(
                $"Solo se puede verificar la elegibilidad cuando la postulación está en estado EnVerificacion (estado actual: {Estado}).",
                "TRANSICION_POSTULACION_INVALIDA");
        }

        if (resultado.PendientePromedio)
        {
            return;
        }

        if (resultado.EsElegible)
        {
            ExigirTransicionPermitida(EstadoPostulacion.EnEvaluacion);
            Estado = EstadoPostulacion.EnEvaluacion;
            MotivoNoElegibilidad = null;
            VerificadaEnUtc = ahoraUtc;
            ViaPromedioVerificado = resultado.ViaEntradaPromedio;
            OrigenPromedioVerificado = resultado.OrigenPromedio;
            IncrementarVersion();

            Registrar(new PostulacionVerificadaDominio(Id, true, ahoraUtc));
            return;
        }

        var motivo = resultado.MotivoNoElegibilidad
            ?? throw new ExcepcionDeDominio(
                "El motivo de no elegibilidad es obligatorio cuando la postulación no es elegible.",
                "MOTIVO_NO_ELEGIBILIDAD_OBLIGATORIO");

        ExigirTransicionPermitida(EstadoPostulacion.NoElegible);
        Estado = EstadoPostulacion.NoElegible;
        MotivoNoElegibilidad = motivo;
        VerificadaEnUtc = ahoraUtc;
        ViaPromedioVerificado = resultado.ViaEntradaPromedio;
        OrigenPromedioVerificado = resultado.OrigenPromedio;
        IncrementarVersion();

        Registrar(new PostulacionVerificadaDominio(Id, false, ahoraUtc));
    }

    /// <summary>
    /// Anula un resultado NoElegible con justificación obligatoria, transicionando la postulación a EnEvaluacion (HU-04.2, ADR-25).
    /// Impide la anulación desde cualquier otro estado y bloquea la doble anulación.
    /// </summary>
    public void AnularNoElegible(
        Guid coordinadorId,
        string? justificacion,
        DateTimeOffset ahoraUtc)
    {
        if (coordinadorId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador del coordinador es obligatorio para anular un resultado NoElegible.",
                "COORDINADOR_INVALIDO");
        }

        if (Estado != EstadoPostulacion.NoElegible)
        {
            throw new ExcepcionDeDominio(
                $"Solo se puede anular un resultado cuando la postulación está en estado NoElegible (estado actual: {Estado}).",
                "ANULACION_NO_ELEGIBLE_NO_PERMITIDA");
        }

        if (string.IsNullOrWhiteSpace(justificacion))
        {
            throw new ExcepcionDeDominio(
                MensajeJustificacionAnulacionObligatoria,
                "JUSTIFICACION_ANULACION_OBLIGATORIA");
        }

        AnularNoElegible(coordinadorId, new Justificacion(justificacion), ahoraUtc);
    }

    /// <summary>
    /// Anula un resultado NoElegible con justificación obligatoria, transicionando la postulación a EnEvaluacion (HU-04.2, ADR-25).
    /// Impide la anulación desde cualquier otro estado y bloquea la doble anulación.
    /// </summary>
    public void AnularNoElegible(
        Guid coordinadorId,
        Justificacion? justificacion,
        DateTimeOffset ahoraUtc)
    {
        ExigirSinConflicto(coordinadorId, decision: true);
        if (coordinadorId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "El identificador del coordinador es obligatorio para anular un resultado NoElegible.",
                "COORDINADOR_INVALIDO");
        }

        if (Estado != EstadoPostulacion.NoElegible)
        {
            throw new ExcepcionDeDominio(
                $"Solo se puede anular un resultado cuando la postulación está en estado NoElegible (estado actual: {Estado}).",
                "ANULACION_NO_ELEGIBLE_NO_PERMITIDA");
        }

        if (justificacion is null)
        {
            throw new ExcepcionDeDominio(
                MensajeJustificacionAnulacionObligatoria,
                "JUSTIFICACION_ANULACION_OBLIGATORIA");
        }

        ExigirTransicionPermitida(EstadoPostulacion.EnEvaluacion);
        Estado = EstadoPostulacion.EnEvaluacion;
        MotivoNoElegibilidad = null;
        IncrementarVersion();
    }

    private DocumentoCargado ObtenerDocumento(Guid documentoId)
    {
        var documento = _documentos.FirstOrDefault(d => d.Id == documentoId);
        if (documento is null)
        {
            throw new ExcepcionDeDominio(
                "El documento indicado no pertenece a esta postulación.",
                "DOCUMENTO_NO_ENCONTRADO");
        }

        return documento;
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

        ExigirSinConflicto(evaluadorUsuarioId);
        if (_evaluadoresAsignados.Any(a => a.EvaluadorUsuarioId == evaluadorUsuarioId))
        {
            return;
        }

        _evaluadoresAsignados.Add(new AsignacionEvaluador(Id, evaluadorUsuarioId));
        IncrementarVersion();
    }

    public bool TieneEvaluadorAsignado(Guid evaluadorUsuarioId)
        => evaluadorUsuarioId != Guid.Empty &&
           !TieneConflicto(evaluadorUsuarioId) &&
           _evaluadoresAsignados.Any(a => a.EvaluadorUsuarioId == evaluadorUsuarioId && a.RetiradaEnUtc == null);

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
