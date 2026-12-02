using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Becas;

/// <summary>
/// Agregado Beca (DDD_v3.3 §11b, §15.2, ADR-16, ADR-25).
/// Esqueleto compartido de RF-18 más el ciclo de vida de la suspensión (RF-21: HU-21.1, HU-21.2, HU-21.3).
/// Las demás transiciones se incorporan en sus RF sin acoplar RF-18.
/// </summary>
public sealed class Beca : RaizDeAgregado<Guid>
{
    private readonly List<TramoBeca> _tramos = [];
    private readonly List<Suspension> _suspensiones = [];

    public Guid PostulanteId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public Guid OfertaId { get; private set; }
    public EstadoBeca Estado { get; private set; }
    public Alcance Alcance { get; private set; }
    public ModalidadPago Modalidad { get; private set; }
    public IReadOnlyCollection<TramoBeca> Tramos => _tramos.AsReadOnly();

    /// <summary>Historial de suspensiones y pausas de la beca, incluidas las cerradas (RF-21, RF-28).</summary>
    public IReadOnlyCollection<Suspension> Suspensiones => _suspensiones.AsReadOnly();

    /// <summary>Suspensión o pausa vigente (sin fin registrado), si la hay.</summary>
    public Suspension? SuspensionVigente => _suspensiones.SingleOrDefault(s => s.EstaVigente);

    /// <summary>Indica si los desembolsos de la beca están en pausa por una suspensión (HU-21.1, R12).</summary>
    public bool DesembolsosEnPausa => Estado == EstadoBeca.Suspendida;

    private Beca()
    {
    }

    public Beca(
        Guid id,
        Guid postulanteId,
        Guid programaId,
        Guid ofertaId,
        EstadoBeca estado,
        Alcance alcance,
        ModalidadPago modalidad,
        IEnumerable<TramoBeca>? tramos = null,
        IEnumerable<Suspension>? suspensiones = null)
        : base(id)
    {
        if (id == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la beca es obligatorio.", "BECA_ID_INVALIDO");
        }

        if (postulanteId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del postulante es obligatorio.", "POSTULANTE_ID_INVALIDO");
        }

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador del programa es obligatorio.", "PROGRAMA_ID_INVALIDO");
        }

        if (ofertaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("El identificador de la oferta es obligatorio.", "OFERTA_ID_INVALIDO");
        }

        PostulanteId = postulanteId;
        ProgramaId = programaId;
        OfertaId = ofertaId;
        Estado = estado;
        Alcance = alcance;
        Modalidad = modalidad;

        if (tramos is not null)
        {
            _tramos.AddRange(tramos);
        }

        if (suspensiones is not null)
        {
            _suspensiones.AddRange(suspensiones);
        }

        if (_suspensiones.Count(s => s.EstaVigente) > 1)
        {
            throw new ExcepcionDeDominio("Una beca no puede tener más de una suspensión vigente.", "SUSPENSION_VIGENTE_DUPLICADA");
        }
    }

    /// <summary>
    /// Suspende una beca activa con motivo, acción requerida y fecha de revisión o marca de indefinida (HU-21.1).
    /// Los desembolsos quedan en pausa mientras dure la suspensión.
    /// </summary>
    public Suspension Suspender(
        string? motivo,
        string? accionRequerida,
        DateOnly? fechaRevision,
        bool indefinida,
        DateTimeOffset ahoraUtc,
        Guid? suspensionId = null)
    {
        if (EvaluarSuspension() is { } impedimento)
        {
            throw new ExcepcionDeDominio(impedimento.Mensaje, impedimento.Codigo);
        }

        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ExcepcionDeDominio(MensajesBeca.MotivoSuspensionObligatorio, "MOTIVO_SUSPENSION_OBLIGATORIO");
        }

        if (string.IsNullOrWhiteSpace(accionRequerida))
        {
            throw new ExcepcionDeDominio(MensajesBeca.AccionRequeridaObligatoria, "ACCION_REQUERIDA_OBLIGATORIA");
        }

        // Exactamente una de las dos: fecha de revisión o marca de indefinida (HU-21.1 FA-2).
        if (fechaRevision.HasValue == indefinida)
        {
            throw new ExcepcionDeDominio(MensajesBeca.FechaRevisionOIndefinida, "FECHA_REVISION_O_INDEFINIDA");
        }

        var suspension = new Suspension(
            suspensionId ?? Guid.NewGuid(),
            TipoSuspension.Suspension,
            new Justificacion(motivo),
            accionRequerida,
            indefinida ? null : fechaRevision,
            ahoraUtc);

        CambiarEstado(EstadoBeca.Suspendida);
        _suspensiones.Add(suspension);
        IncrementarVersion();

        Registrar(new BecaSuspendida(
            Id,
            suspension.Id,
            suspension.Motivo.Texto,
            suspension.AccionRequerida,
            suspension.FechaRevision,
            ahoraUtc));

        return suspension;
    }

    /// <summary>
    /// Reanuda una beca suspendida con una justificación (HU-21.2). Cierra la suspensión vigente sin
    /// sobrescribir su motivo ni su fecha de revisión, y los desembolsos dejan de estar en pausa.
    /// </summary>
    public Suspension? Reanudar(string? justificacion, DateTimeOffset ahoraUtc)
    {
        if (EvaluarReanudacion() is { } impedimento)
        {
            throw new ExcepcionDeDominio(impedimento.Mensaje, impedimento.Codigo);
        }

        if (string.IsNullOrWhiteSpace(justificacion))
        {
            throw new ExcepcionDeDominio(MensajesBeca.JustificacionReanudacionObligatoria, "JUSTIFICACION_REANUDACION_OBLIGATORIA");
        }

        var suspension = SuspensionVigente;
        suspension?.Cerrar(ahoraUtc);

        CambiarEstado(EstadoBeca.Activa);
        IncrementarVersion();

        Registrar(new BecaReanudada(Id, suspension?.Id ?? Guid.Empty, ahoraUtc));

        return suspension;
    }

    /// <summary>
    /// Regla que consumen los desembolsos (RF-19/RF-20): mientras la beca está suspendida no se registran ni
    /// confirman desembolsos (HU-21.1 Escenarios 3 y 7). Como el desembolso vive dentro de este agregado,
    /// una confirmación simultánea con la suspensión choca por <c>Version</c>.
    /// </summary>
    public void ExigirDesembolsosNoPausados()
    {
        if (DesembolsosEnPausa)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsosEnPausa, "BECA_SUSPENDIDA");
        }
    }

    /// <summary>Acciones de suspensión y reanudación con su disponibilidad (HU-21.1, HU-21.2).</summary>
    public IReadOnlyList<AccionBecaDisponible> AccionesDisponibles()
    {
        var suspension = EvaluarSuspension();
        var reanudacion = EvaluarReanudacion();

        return
        [
            new AccionBecaDisponible(AccionBeca.Suspender, suspension is null, suspension?.Mensaje),
            new AccionBecaDisponible(AccionBeca.Reanudar, reanudacion is null, reanudacion?.Mensaje)
        ];
    }

    /// <summary>
    /// Indica si corresponde avisar al coordinador porque llegó la fecha de revisión (HU-21.3): la beca sigue
    /// suspendida, la suspensión no es indefinida ni pausa, el día ya comenzó en UTC-4 y el aviso no se envió.
    /// </summary>
    public bool RequiereAvisoRevision(DateTimeOffset ahoraUtc) =>
        Estado == EstadoBeca.Suspendida &&
        SuspensionVigente is { Tipo: TipoSuspension.Suspension, AvisoRevisionEnviadoUtc: null } vigente &&
        vigente.RevisionAlcanzada(ahoraUtc);

    /// <summary>
    /// Marca como enviado el aviso de fecha de revisión, una sola vez por suspensión (HU-21.3).
    /// No cambia el estado de la beca.
    /// </summary>
    public Suspension MarcarAvisoRevisionEnviado(DateTimeOffset ahoraUtc)
    {
        if (!RequiereAvisoRevision(ahoraUtc))
        {
            throw new ExcepcionDeDominio(
                "La suspensión no requiere aviso de fecha de revisión.",
                "AVISO_REVISION_NO_APLICA");
        }

        var vigente = SuspensionVigente!;
        vigente.MarcarAvisoRevisionEnviado(ahoraUtc);
        IncrementarVersion();

        Registrar(new RevisionSuspensionAlcanzada(Id, vigente.Id, vigente.FechaRevision!.Value, ahoraUtc));

        return vigente;
    }

    private (string Codigo, string Mensaje)? EvaluarSuspension() => Estado switch
    {
        EstadoBeca.Activa => null,
        EstadoBeca.Suspendida => ("BECA_YA_SUSPENDIDA", MensajesBeca.BecaYaSuspendida),
        _ => ("BECA_NO_ACTIVA", MensajesBeca.SoloBecaActivaSeSuspende)
    };

    private (string Codigo, string Mensaje)? EvaluarReanudacion() => Estado switch
    {
        EstadoBeca.Concluida => ("BECA_ESTADO_FINAL", MensajesBeca.BecaConcluidaNoSeReactiva),
        EstadoBeca.Revocada => ("BECA_ESTADO_FINAL", MensajesBeca.BecaRevocadaNoSeReactiva),
        EstadoBeca.Activa => ("BECA_NO_SUSPENDIDA", MensajesBeca.BecaYaNoSuspendida),
        EstadoBeca.Suspendida when SuspensionVigente?.Tipo == TipoSuspension.Pausa
            => ("BECA_EN_PAUSA", MensajesBeca.BecaEnPausa),
        EstadoBeca.Suspendida => null,
        _ => ("BECA_NO_SUSPENDIDA", MensajesBeca.BecaNoSuspendida)
    };

    private void CambiarEstado(EstadoBeca destino)
    {
        if (!TransicionesBeca.Permite(Estado, destino))
        {
            throw new ExcepcionDeDominio(
                $"La beca no puede pasar de {Estado} a {destino}.",
                "TRANSICION_BECA_NO_PERMITIDA");
        }

        Estado = destino;
    }
}
