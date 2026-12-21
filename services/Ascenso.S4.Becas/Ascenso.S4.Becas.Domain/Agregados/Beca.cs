using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Agregado Beca (DDD_v3.3 §11b, §15.2, ADR-16, ADR-25).
/// Esqueleto compartido de RF-18 más el ciclo de vida de la suspensión (RF-21: HU-21.1, HU-21.2, HU-21.3).
/// Las demás transiciones se incorporan en sus RF sin acoplar RF-18. RF-25 (HU-25.2, DDD-18) agrega la entidad interna
/// <see cref="ConsecuenciaPermanencia"/>, que reutiliza la suspensión y la revocación.
/// </summary>
public sealed partial class Beca : RaizDeAgregado<Guid>
{
    private readonly List<TramoBeca> _tramos = [];
    private readonly List<Suspension> _suspensiones = [];
    private readonly List<Desembolso> _desembolsos = [];
    private readonly List<ConsecuenciaPermanencia> _consecuenciasPermanencia = [];
    private readonly List<SolicitudRenovacion> _solicitudesRenovacion = [];
    private readonly List<ExcepcionRenovacion> _excepcionesRenovacion = [];

    public Guid PostulanteId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public Guid OfertaId { get; private set; }

    /// <summary>
    /// Universidad aliada de la beca (solo el ID), copiada de la oferta al crearse. La consume S5 para autorizar
    /// al enlace de universidad (HU-24.2). Es nula en becas anteriores sin oferta con universidad registrada.
    /// </summary>
    public Guid? UniversidadId { get; private set; }

    public EstadoBeca Estado { get; private set; }
    public Alcance Alcance { get; private set; }
    public ModalidadPago Modalidad { get; private set; }
    public bool ExigeCompromiso { get; private set; }
    public Compromiso? Compromiso { get; private set; }
    public bool CompromisoPendiente => ExigeCompromiso && Compromiso is null && Estado == EstadoBeca.Otorgada;
    public IReadOnlyCollection<TramoBeca> Tramos => _tramos.AsReadOnly();

    /// <summary>Historial de suspensiones y pausas de la beca, incluidas las cerradas (RF-21, RF-28).</summary>
    public IReadOnlyCollection<Suspension> Suspensiones => _suspensiones.AsReadOnly();

    /// <summary>Calendario de desembolsos programados y ejecutados de la beca (RF-19, RF-20).</summary>
    public IReadOnlyCollection<Desembolso> Desembolsos => _desembolsos.AsReadOnly();

    /// <summary>Consecuencias aplicadas por incumplimiento de permanencia (RF-25, HU-25.2, DDD-18).</summary>
    public IReadOnlyCollection<ConsecuenciaPermanencia> ConsecuenciasPermanencia => _consecuenciasPermanencia.AsReadOnly();

    /// <summary>Solicitudes de renovación de la beca, una por periodo (RF-26, DDD_v3.3 §11b, §15.11).</summary>
    public IReadOnlyCollection<SolicitudRenovacion> SolicitudesRenovacion => _solicitudesRenovacion.AsReadOnly();

    /// <summary>Excepciones del programa registradas para no renovar sin inactivar (RF-26, HU-26.2 E5).</summary>
    public IReadOnlyCollection<ExcepcionRenovacion> ExcepcionesRenovacion => _excepcionesRenovacion.AsReadOnly();

    /// <summary>Suspensión o pausa vigente (sin fin registrado), si la hay.</summary>
    public Suspension? SuspensionVigente => _suspensiones.SingleOrDefault(s => s.EstaVigente);

    /// <summary>Indica si los desembolsos de la beca están en pausa por una suspensión (HU-21.1, R12).</summary>
    public bool DesembolsosEnPausa => Estado == EstadoBeca.Suspendida;

    /// <summary>
    /// Lo ya desembolsado de la beca a partir de los pagos confirmados vigentes (RF-20 / RF-22).
    /// Los pagos marcados como Fallido o Devuelto quedan excluidos hasta resolverse.
    /// </summary>
    public decimal TotalDesembolsado => _desembolsos
        .SelectMany(d => d.Pagos)
        .Where(p => p.Estado == EstadoPago.Confirmado)
        .Sum(p => p.Monto.Cantidad);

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
        IEnumerable<Suspension>? suspensiones = null,
        Guid? universidadId = null,
        bool exigeCompromiso = false,
        Compromiso? compromiso = null,
        IEnumerable<Desembolso>? desembolsos = null,
        IEnumerable<ConsecuenciaPermanencia>? consecuencias = null,
        IEnumerable<SolicitudRenovacion>? solicitudesRenovacion = null,
        IEnumerable<ExcepcionRenovacion>? excepcionesRenovacion = null)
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
        UniversidadId = universidadId == Guid.Empty ? null : universidadId;
        Estado = estado;
        Alcance = alcance;
        Modalidad = modalidad;

        if (compromiso is not null && !exigeCompromiso)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ProgramaNoExigeCompromiso, "PROGRAMA_NO_EXIGE_COMPROMISO");
        }

        ExigeCompromiso = exigeCompromiso;
        Compromiso = compromiso;

        if (tramos is not null)
        {
            _tramos.AddRange(tramos);
        }

        if (suspensiones is not null)
        {
            _suspensiones.AddRange(suspensiones);
        }

        if (desembolsos is not null)
        {
            _desembolsos.AddRange(desembolsos);
        }

        if (consecuencias is not null)
        {
            _consecuenciasPermanencia.AddRange(consecuencias);
        }

        if (solicitudesRenovacion is not null)
        {
            _solicitudesRenovacion.AddRange(solicitudesRenovacion);
        }

        if (excepcionesRenovacion is not null)
        {
            _excepcionesRenovacion.AddRange(excepcionesRenovacion);
        }

        if (_suspensiones.Count(s => s.EstaVigente) > 1)
        {
            throw new ExcepcionDeDominio("Una beca no puede tener más de una suspensión vigente.", "SUSPENSION_VIGENTE_DUPLICADA");
        }
    }

    /// <summary>
    /// Firma electrónicamente el compromiso del becario y activa la beca (Otorgada → Activa, S7, S10, HU-17.2).
    /// </summary>
    public void FirmarCompromiso(string condiciones, DateTimeOffset ahoraUtc)
    {
        if (!ExigeCompromiso)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ProgramaNoExigeCompromiso, "PROGRAMA_NO_EXIGE_COMPROMISO");
        }

        if (Compromiso is not null)
        {
            throw new ExcepcionDeDominio(MensajesBeca.CompromisoYaFirmado, "COMPROMISO_YA_FIRMADO");
        }

        if (Estado != EstadoBeca.Otorgada)
        {
            throw new ExcepcionDeDominio(MensajesBeca.CompromisoBecaNoOtorgada(Estado), "COMPROMISO_BECA_NO_OTORGADA");
        }

        var nuevoCompromiso = new Compromiso(condiciones, ahoraUtc);
        Compromiso = nuevoCompromiso;

        Registrar(new CompromisoFirmado(Id, ahoraUtc));
        Activar(ahoraUtc);
    }

    /// <summary>
    /// Activa una beca desde el estado Otorgada (S10, HU-16.1, HU-17.2).
    /// Camino único de transición Otorgada → Activa para programas sin compromiso o tras su firma.
    /// </summary>
    public void Activar(DateTimeOffset ahoraUtc)
    {
        CambiarEstado(EstadoBeca.Activa);

        foreach (var desembolso in _desembolsos)
        {
            desembolso.ReprogramarTrasReanudacion();
        }

        IncrementarVersion();

        var codigoPeriodo = _tramos.FirstOrDefault()?.Periodo.Valor ?? string.Empty;
        Registrar(new BecaActivada(Id, PostulanteId, ProgramaId, codigoPeriodo, ahoraUtc));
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
        var suspension = EjecutarSuspension(motivo, accionRequerida, fechaRevision, indefinida, ahoraUtc, suspensionId);
        IncrementarVersion();
        return suspension;
    }

    /// <summary>Reglas de la suspensión sin cambiar la beca (HU-21.1): estado, motivo, acción requerida y revisión.</summary>
    private void ValidarSuspension(string? motivo, string? accionRequerida, DateOnly? fechaRevision, bool indefinida)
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
    }

    /// <summary>
    /// Suspende sin incrementar <see cref="RaizDeAgregado{TId}.Version"/>: lo hace quien la invoca, una sola vez por
    /// operación (DDD-07), tanto <see cref="Suspender"/> como <see cref="AplicarConsecuenciaPermanencia"/>.
    /// </summary>
    private Suspension EjecutarSuspension(
        string? motivo,
        string? accionRequerida,
        DateOnly? fechaRevision,
        bool indefinida,
        DateTimeOffset ahoraUtc,
        Guid? suspensionId)
    {
        ValidarSuspension(motivo, accionRequerida, fechaRevision, indefinida);

        var suspension = new Suspension(
            suspensionId ?? Guid.NewGuid(),
            TipoSuspension.Suspension,
            new Justificacion(motivo!),
            accionRequerida,
            indefinida ? null : fechaRevision,
            ahoraUtc);

        CambiarEstado(EstadoBeca.Suspendida);
        _suspensiones.Add(suspension);

        var fechaInicioCaracas = DateOnly.FromDateTime(RelojSistemaCaracas.ConvertirACaracas(ahoraUtc).DateTime);
        foreach (var desembolso in _desembolsos)
        {
            if (desembolso.Estado == EstadoDesembolso.Programado &&
                desembolso.FechaPrevista >= fechaInicioCaracas &&
                (indefinida || desembolso.FechaPrevista <= fechaRevision!.Value))
            {
                desembolso.Aplazar();
            }
        }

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

        foreach (var desembolso in _desembolsos)
        {
            desembolso.ReprogramarTrasReanudacion();
        }

        IncrementarVersion();

        Registrar(new BecaReanudada(Id, suspension?.Id ?? Guid.Empty, ahoraUtc));

        return suspension;
    }

    /// <summary>
    /// Valida, sin cambiar el estado, que la revocación procede (HU-22.1). Se usa antes de consumir el código de un solo
    /// uso, para no gastarlo cuando la revocación no procede, y de nuevo al revocar.
    /// </summary>
    public void ValidarRevocacion(string? motivo, bool incumplimientoGrave)
    {
        if (EvaluarRevocacionPorEstado() is { } impedimento)
        {
            throw new ExcepcionDeDominio(impedimento.Mensaje, impedimento.Codigo);
        }

        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ExcepcionDeDominio(MensajesBeca.MotivoRevocacionObligatorio, "MOTIVO_REVOCACION_OBLIGATORIO");
        }

        // Activa → Revocada solo por incumplimiento grave (R19); Suspendida e Inactiva no lo exigen (R29).
        if (Estado == EstadoBeca.Activa && !incumplimientoGrave)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ActivaSoloPorIncumplimientoGrave, "REVOCACION_REQUIERE_INCUMPLIMIENTO_GRAVE");
        }
    }

    /// <summary>
    /// Revoca la beca de forma definitiva (HU-22.1). Cierra la suspensión o pausa vigente sin tocar su motivo y deja
    /// registrado el monto no desembolsado que el programa recupera (HU-22.2).
    /// </summary>
    public Dinero Revocar(string? motivo, bool incumplimientoGrave, DateTimeOffset ahoraUtc)
    {
        var noDesembolsado = EjecutarRevocacion(motivo, incumplimientoGrave, ahoraUtc);
        IncrementarVersion();
        return noDesembolsado;
    }

    /// <summary>
    /// Revoca sin incrementar <see cref="RaizDeAgregado{TId}.Version"/>: lo hace quien la invoca, una sola vez por
    /// operación (DDD-07), tanto <see cref="Revocar"/> como <see cref="AplicarConsecuenciaPermanencia"/>.
    /// </summary>
    private Dinero EjecutarRevocacion(string? motivo, bool incumplimientoGrave, DateTimeOffset ahoraUtc)
    {
        ValidarRevocacion(motivo, incumplimientoGrave);

        var noDesembolsado = MontoNoDesembolsado();
        SuspensionVigente?.Cerrar(ahoraUtc);

        foreach (var desembolso in _desembolsos)
        {
            desembolso.Cancelar();
        }

        CambiarEstado(EstadoBeca.Revocada);

        Registrar(new BecaRevocada(
            Id,
            motivo!.Trim(),
            incumplimientoGrave,
            noDesembolsado.Cantidad,
            noDesembolsado.Moneda,
            ahoraUtc));

        return noDesembolsado;
    }

    /// <summary>Indica si ya se aplicó una consecuencia por esa evaluación de cumplimiento (design.md §3).</summary>
    public bool TieneConsecuenciaPara(Guid evaluacionCumplimientoId) =>
        _consecuenciasPermanencia.Any(c => c.EvaluacionCumplimientoId == evaluacionCumplimientoId);

    /// <summary>
    /// Consecuencias de la política vigente que el estado actual de la beca admite, de menor a mayor gravedad
    /// (HU-25.2 FA-3, E8; R41 = orden de gravedad). El llamado de atención exige que la beca no esté en un estado
    /// final; la suspensión, que esté <see cref="EstadoBeca.Activa"/> (HU-21.1); la revocación sigue HU-22.1.
    /// </summary>
    public IReadOnlyList<Consecuencia> ConsecuenciasAdmitidas(IReadOnlyCollection<Consecuencia>? contempladas) =>
        (contempladas ?? [])
            .Distinct()
            .Where(tipo => EvaluarConsecuenciaPorEstado(tipo) is null)
            .OrderBy(tipo => tipo)
            .ToList()
            .AsReadOnly();

    /// <summary>
    /// Valida, sin cambiar la beca, que la consecuencia procede (HU-25.2). Se usa antes de consumir el código de un
    /// solo uso de la revocación, para no gastarlo cuando la consecuencia no procede, y de nuevo al aplicarla.
    /// Orden (design.md §2): caso de la beca, siguiente paso, contemplada por la política vigente, sin consecuencia
    /// previa para la evaluación y, por último, las reglas del tipo (HU-21.1 para suspender, HU-22.1 para revocar).
    /// </summary>
    public void ValidarConsecuenciaPermanencia(
        CasoIncumplimiento caso,
        Consecuencia tipo,
        string? siguientePaso,
        string? justificacion,
        IReadOnlyCollection<Consecuencia>? contempladas,
        DateOnly? fechaRevision,
        bool indefinida)
    {
        ArgumentNullException.ThrowIfNull(caso);

        if (caso.BecaId != Id)
        {
            throw new ExcepcionDeDominio(MensajesBeca.CasoNoCorresponde, "CASO_NO_CORRESPONDE");
        }

        if (string.IsNullOrWhiteSpace(siguientePaso))
        {
            throw new ExcepcionDeDominio(MensajesBeca.SiguientePasoObligatorio, "SIGUIENTE_PASO_OBLIGATORIO");
        }

        if (!Enum.IsDefined(tipo) || contempladas is null || !contempladas.Contains(tipo))
        {
            throw new ExcepcionDeDominio(MensajesBeca.ConsecuenciaNoContemplada, "CONSECUENCIA_NO_CONTEMPLADA");
        }

        if (TieneConsecuenciaPara(caso.EvaluacionCumplimientoId))
        {
            throw new ExcepcionDeDominio(MensajesBeca.ConsecuenciaYaAplicada, "CONSECUENCIA_YA_APLICADA");
        }

        switch (tipo)
        {
            case Consecuencia.SUSPENSION:
                ValidarSuspension(justificacion, siguientePaso, fechaRevision, indefinida);
                break;
            case Consecuencia.REVOCACION:
                // R19: incumplir una condición de permanencia es incumplimiento grave (HU-25.2 E11).
                ValidarRevocacion(justificacion, incumplimientoGrave: true);
                break;
            default:
                if (EvaluarConsecuenciaPorEstado(tipo) is { } impedimento)
                {
                    throw new ExcepcionDeDominio(impedimento.Mensaje, impedimento.Codigo);
                }

                break;
        }

        // El motivo queda registrado con la consecuencia (RF-35); valida también el del llamado de atención.
        _ = new Justificacion(justificacion ?? string.Empty);
    }

    /// <summary>
    /// Aplica la consecuencia por incumplimiento de permanencia (HU-25.2, DDD-18) en una sola operación del agregado:
    /// el llamado de atención no cambia el estado (E1); la suspensión reutiliza <see cref="Suspender"/> con la
    /// justificación como motivo y el siguiente paso como acción requerida (E2, E10); la revocación reutiliza
    /// <see cref="Revocar"/> como incumplimiento grave (R19, E11). <see cref="RaizDeAgregado{TId}.Version"/> sube una
    /// sola vez (DDD-07).
    /// </summary>
    public ResultadoConsecuenciaPermanencia AplicarConsecuenciaPermanencia(
        CasoIncumplimiento caso,
        Consecuencia tipo,
        string? siguientePaso,
        string? justificacion,
        IReadOnlyCollection<Consecuencia>? contempladas,
        DateOnly? fechaRevision,
        bool indefinida,
        Guid autorId,
        DateTimeOffset ahoraUtc,
        Guid? consecuenciaId = null)
    {
        ValidarConsecuenciaPermanencia(caso, tipo, siguientePaso, justificacion, contempladas, fechaRevision, indefinida);

        var consecuencia = new ConsecuenciaPermanencia(
            consecuenciaId ?? Guid.NewGuid(),
            caso,
            tipo,
            siguientePaso!,
            new Justificacion(justificacion!),
            autorId,
            ahoraUtc);

        Suspension? suspension = null;
        Dinero? noDesembolsado = null;

        switch (tipo)
        {
            case Consecuencia.SUSPENSION:
                suspension = EjecutarSuspension(
                    consecuencia.Justificacion.Texto,
                    consecuencia.SiguientePaso,
                    fechaRevision,
                    indefinida,
                    ahoraUtc,
                    suspensionId: null);
                break;
            case Consecuencia.REVOCACION:
                noDesembolsado = EjecutarRevocacion(consecuencia.Justificacion.Texto, incumplimientoGrave: true, ahoraUtc);
                break;
        }

        _consecuenciasPermanencia.Add(consecuencia);
        IncrementarVersion();

        Registrar(new ConsecuenciaPermanenciaAplicada(
            Id,
            consecuencia.Id,
            consecuencia.EvaluacionCumplimientoId,
            consecuencia.Tipo.ToString(),
            ahoraUtc));

        return new ResultadoConsecuenciaPermanencia(consecuencia, suspension, noDesembolsado);
    }

    /// <summary>
    /// Valida, sin cambiar el estado, que la beca puede solicitar la renovación con esa ventana (HU-26.1). Se usa antes
    /// de reservar en S2, para no reservar algo que el dominio va a rechazar, y de nuevo al solicitar.
    /// </summary>
    public void ValidarSolicitudRenovacion(VentanaRenovacion ventana, DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(ventana);

        // HU-26.1 FA-5: solo la ventana del programa de la propia beca.
        if (ventana.ProgramaId != ProgramaId)
        {
            throw new ExcepcionDeDominio(MensajesBeca.VentanaDeOtroPrograma, "VENTANA_DE_OTRO_PROGRAMA");
        }

        // HU-26.1 FA-4 / E6: se evalúa antes que la ventana, porque E6 ocurre con la ventana abierta.
        if (Estado != EstadoBeca.Activa)
        {
            throw new ExcepcionDeDominio(MensajesBeca.SoloBecaActivaSolicitaRenovacion, "BECA_NO_ACTIVA");
        }

        // HU-26.1 FA-3 / E5, E8, E11 (UTC-4, cierre incluido hasta las 23:59).
        if (!ventana.EstaAbierta(ahoraUtc))
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.VentanaRenovacionNoAbierta(ventana.Periodo.Valor),
                "VENTANA_NO_ABIERTA");
        }

        // Una sola solicitud por beca y periodo, en cualquier estado (pregunta 5, aceptada provisionalmente).
        if (_solicitudesRenovacion.Any(s => s.Periodo == ventana.Periodo))
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.SolicitudRenovacionDuplicada(ventana.Periodo.Valor),
                "SOLICITUD_RENOVACION_DUPLICADA");
        }
    }

    /// <summary>
    /// Monto de la renovación: el aprobado en el tramo más reciente de la beca (decisión del usuario del 17-dic-2026,
    /// R31, C1). Se fija al enviar la solicitud y el coordinador no lo cambia al aprobar.
    /// </summary>
    public Dinero MontoRenovacion()
    {
        var ultimo = _tramos
            .OrderByDescending(t => t.Periodo.Valor, StringComparer.Ordinal)
            .FirstOrDefault()
            ?? throw new ExcepcionDeDominio(MensajesBeca.BecaSinTramo, "BECA_SIN_TRAMO");

        return ultimo.MontoAprobado;
    }

    /// <summary>
    /// Calcula lo que compromete la renovación (decisión del usuario del 17-dic-2026, R31 + R32): los periodos ya
    /// otorgados son los tramos de la beca; si ya alcanzan la duración original de la oferta, el periodo renovado la
    /// excede y debe reservarse en S2. Dentro de esa duración la oferta ya reservó el presupuesto.
    /// </summary>
    public CompromisoRenovacion CalcularCompromisoRenovacion(int duracionOriginalPeriodos)
    {
        if (duracionOriginalPeriodos <= 0)
        {
            throw new ExcepcionDeDominio(
                "La duración original de la beca debe ser mayor que cero.",
                "DURACION_ORIGINAL_INVALIDA");
        }

        return new CompromisoRenovacion(MontoRenovacion(), _tramos.Count >= duracionOriginalPeriodos);
    }

    /// <summary>
    /// Registra la solicitud de renovación como pendiente con el monto fijado al enviarla (HU-26.1, R31). La reserva
    /// de S2 se exige si y solo si la renovación excede la duración original de la beca.
    /// </summary>
    public SolicitudRenovacion SolicitarRenovacion(
        Guid solicitudId,
        VentanaRenovacion ventana,
        CompromisoRenovacion compromiso,
        Guid? reservaId,
        Guid operationId,
        Guid solicitadaPor,
        DateTimeOffset ahoraUtc)
    {
        ValidarSolicitudRenovacion(ventana, ahoraUtc);

        var solicitud = new SolicitudRenovacion(
            solicitudId,
            ventana.Periodo,
            ventana.Id,
            compromiso,
            reservaId,
            operationId,
            solicitadaPor,
            ahoraUtc);

        _solicitudesRenovacion.Add(solicitud);
        IncrementarVersion();

        Registrar(new RenovacionSolicitada(
            Id,
            solicitud.Id,
            solicitud.Periodo.Valor,
            solicitud.MontoComprometido.Cantidad,
            solicitud.MontoComprometido.Moneda,
            solicitud.ExcedeDuracionOriginal,
            solicitud.ReservaId,
            ahoraUtc));

        return solicitud;
    }

    /// <summary>
    /// Código de <c>Motivo</c> en <c>BecaInactivada.v1</c> cuando la beca queda Inactiva por no renovarse (RF-26).
    /// Vocabulario de códigos acordado con el equipo, igual que <c>PAUSA_VENCIDA</c> (RF-27). El texto legible va en la
    /// justificación del <c>RegistroDecision</c>.
    /// </summary>
    public const string MotivoInactivacionNoRenovada = "NO_RENOVADA";

    /// <summary>
    /// Pasa la beca a Inactiva al cerrar la ventana de renovación del periodo (R38; DDD-08: único disparador). Aplica a
    /// una beca Activa sin solicitud ni excepción para el periodo, o con la solicitud rechazada. Devuelve <c>null</c> sin
    /// cambiar nada si no corresponde (idempotente): beca no Activa, solicitud Pendiente o Aprobada, excepción
    /// registrada, o beca que ya tiene un tramo para ese periodo (por ejemplo, otorgada para él).
    /// No libera presupuesto ni cupo (R27).
    /// </summary>
    public InactivacionPorNoRenovacion? InactivarPorNoRenovacion(CodigoPeriodo periodo, DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(periodo);

        if (Estado != EstadoBeca.Activa ||
            _tramos.Any(t => t.Periodo == periodo) ||
            _excepcionesRenovacion.Any(e => e.Periodo == periodo))
        {
            return null;
        }

        var solicitud = _solicitudesRenovacion.FirstOrDefault(s => s.Periodo == periodo);
        if (solicitud is not null && solicitud.Estado != EstadoSolicitudRenovacion.Rechazada)
        {
            // Pendiente: no se interrumpe hasta que el coordinador la resuelva. Aprobada: la beca ya no está Activa.
            return null;
        }

        var resultado = solicitud is null
            ? new InactivacionPorNoRenovacion(MotivoInactivacionRenovacion.SinSolicitud, MensajesBeca.NoSolicitoRenovacion)
            : new InactivacionPorNoRenovacion(
                MotivoInactivacionRenovacion.RenovacionRechazada,
                MensajesBeca.RenovacionRechazadaPara(periodo.Valor));

        CambiarEstado(EstadoBeca.Inactiva);
        IncrementarVersion();
        Registrar(new BecaInactivada(Id, periodo.Valor, resultado.Justificacion, ahoraUtc));

        return resultado;
    }

    /// <summary>
    /// Pasa a Activa una beca Renovada cuando se marca como actual el periodo renovado (HU-38.2, HU-26.2; DDD §15.2
    /// <c>Renovada --> Activa : IniciarNuevoPeriodo()</c>, DDD-08). Devuelve <c>false</c> sin cambiar nada si no
    /// corresponde (idempotente): la beca no está Renovada (Suspendida, ya Activa, con solicitud pendiente…) o no tiene
    /// el tramo de renovación de ese periodo (está Renovada para otro). La inactivación de las renovaciones rechazadas no
    /// ocurre aquí: la dispara el cierre de la ventana (R38, DDD-22).
    /// </summary>
    public bool IniciarNuevoPeriodo(CodigoPeriodo periodo, DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(periodo);

        if (Estado != EstadoBeca.Renovada ||
            !_tramos.Any(t => t.Periodo == periodo && t.Origen == OrigenTramo.Renovacion))
        {
            return false;
        }

        CambiarEstado(EstadoBeca.Activa);
        IncrementarVersion();
        Registrar(new BecaActivada(Id, PostulanteId, ProgramaId, periodo.Valor, ahoraUtc));

        return true;
    }

    /// <summary>
    /// Registra que aplica la excepción del programa a una beca Activa sin solicitud de renovación para el periodo
    /// (HU-26.2 E5, E12). La justificación es obligatoria ("Justifica la excepción."). La beca sigue Activa.
    /// </summary>
    public ExcepcionRenovacion RegistrarExcepcionRenovacion(
        CodigoPeriodo periodo,
        string? justificacion,
        Guid autor,
        DateTimeOffset ahoraUtc)
    {
        ArgumentNullException.ThrowIfNull(periodo);

        // Literal de HU-26.2 FA-4, validado antes de Justificacion, cuyo mensaje genérico no es el de la HU.
        if (string.IsNullOrWhiteSpace(justificacion))
        {
            throw new ExcepcionDeDominio(MensajesBeca.JustificaLaExcepcion, "JUSTIFICACION_EXCEPCION_OBLIGATORIA");
        }

        if (Estado != EstadoBeca.Activa)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ExcepcionSoloBecaActivaSinSolicitud, "EXCEPCION_RENOVACION_NO_APLICA");
        }

        if (_solicitudesRenovacion.Any(s => s.Periodo == periodo) || _excepcionesRenovacion.Any(e => e.Periodo == periodo))
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.ExcepcionRenovacionDuplicada(periodo.Valor),
                "EXCEPCION_RENOVACION_NO_APLICA");
        }

        var excepcion = new ExcepcionRenovacion(Guid.NewGuid(), periodo, new Justificacion(justificacion), autor, ahoraUtc);
        _excepcionesRenovacion.Add(excepcion);
        IncrementarVersion();

        return excepcion;
    }

    /// <summary>
    /// Aprueba una solicitud de renovación pendiente (HU-26.2 E1, E2, E7, E8; DDD_v3.3 §15.2, §15.11): exige la beca
    /// Activa y una última evaluación de cumplimiento "Cumple". Agrega el tramo del periodo renovado con el monto
    /// fijado al solicitar (R31; el coordinador no lo cambia) y pasa la beca a Renovada.
    /// </summary>
    public SolicitudRenovacion AprobarRenovacion(
        Guid solicitudId,
        ResultadoCumplimiento? ultimaEvaluacion,
        string? justificacion,
        Guid autor,
        Guid operationId,
        DateTimeOffset ahoraUtc)
    {
        var solicitud = ObtenerSolicitudPendiente(solicitudId);

        // HU-26.2 FA-6 / E8: la transición a Renovada solo parte de Activa (se evalúa antes que la evaluación).
        if (Estado != EstadoBeca.Activa)
        {
            throw new ExcepcionDeDominio(MensajesBeca.BecaNoActivaParaRenovar, "BECA_NO_ACTIVA_PARA_RENOVAR");
        }

        // HU-26.2 FA-1 / E2: "No cumple" o sin evaluación.
        if (ultimaEvaluacion != ResultadoCumplimiento.Cumple)
        {
            throw new ExcepcionDeDominio(MensajesBeca.SinCumplimientoFavorable, "SIN_CUMPLIMIENTO_FAVORABLE");
        }

        var motivo = new Justificacion(justificacion ?? string.Empty);

        solicitud.Aprobar(motivo, autor, operationId, ahoraUtc);
        _tramos.Add(new TramoBeca(Guid.NewGuid(), solicitud.Periodo, solicitud.MontoComprometido, OrigenTramo.Renovacion));
        CambiarEstado(EstadoBeca.Renovada);
        IncrementarVersion();

        Registrar(new RenovacionAprobada(
            Id,
            solicitud.Id,
            solicitud.Periodo.Valor,
            solicitud.MontoComprometido.Cantidad,
            solicitud.MontoComprometido.Moneda,
            solicitud.ReservaId,
            ahoraUtc));
        Registrar(new BecaRenovada(Id, solicitud.Periodo.Valor, ahoraUtc));

        return solicitud;
    }

    /// <summary>
    /// Rechaza una solicitud de renovación pendiente con justificación (HU-26.2 FA-3, E13). La beca no cambia de
    /// estado en ningún caso: si ya está Suspendida o Revocada, rechazar es la forma de liberar la reserva.
    /// </summary>
    public SolicitudRenovacion RechazarRenovacion(
        Guid solicitudId,
        string? justificacion,
        Guid autor,
        Guid operationId,
        DateTimeOffset ahoraUtc)
    {
        var solicitud = ObtenerSolicitudPendiente(solicitudId);
        var motivo = new Justificacion(justificacion ?? string.Empty);

        solicitud.Rechazar(motivo, autor, operationId, ahoraUtc);
        IncrementarVersion();

        Registrar(new RenovacionRechazada(
            Id,
            solicitud.Id,
            solicitud.Periodo.Valor,
            solicitud.MontoComprometido.Cantidad,
            solicitud.MontoComprometido.Moneda,
            solicitud.ReservaId,
            ahoraUtc));

        return solicitud;
    }

    private SolicitudRenovacion ObtenerSolicitudPendiente(Guid solicitudId)
    {
        var solicitud = _solicitudesRenovacion.SingleOrDefault(s => s.Id == solicitudId)
            ?? throw new ExcepcionDeDominio(MensajesBeca.SolicitudRenovacionNoEncontrada, "SOLICITUD_RENOVACION_NO_ENCONTRADA");

        if (!solicitud.EstaPendiente)
        {
            throw new ExcepcionDeDominio(MensajesBeca.SolicitudRenovacionYaResuelta, "SOLICITUD_YA_RESUELTA");
        }

        return solicitud;
    }

    /// <summary>
    /// Parte aún no desembolsada de lo aprobado en la beca: suma de los tramos aprobados menos lo desembolsado, nunca
    /// negativa (HU-22.2; decisión del usuario frente a R32, design.md §1). Sin tramos vale 0 USD.
    /// </summary>
    public Dinero MontoNoDesembolsado()
    {
        if (_tramos.Count == 0)
        {
            return Dinero.Cero();
        }

        var aprobado = _tramos.Select(t => t.MontoAprobado).Aggregate((total, monto) => total.Sumar(monto));
        return new Dinero(Math.Max(0m, aprobado.Cantidad - TotalDesembolsado), aprobado.Moneda);
    }

    /// <summary>
    /// Define o actualiza los desembolsos programados para un periodo sin superar lo aprobado en el tramo (RF-19, HU-19.1).
    /// Conserva desembolsos en estados no programados (Pagado, ConIncidencia, Cancelado, Aplazado) y los programados con
    /// un pago registrado pendiente de confirmar, para proteger RF-20.
    /// </summary>
    public void ProgramarDesembolsos(
        CodigoPeriodo periodo,
        IReadOnlyCollection<EntradaDesembolsoProgramado> entradas,
        bool programaTieneMontoYModalidad,
        DateTimeOffset ahoraUtc,
        ModalidadPago? modalidadVigente = null)
    {
        if (!programaTieneMontoYModalidad)
        {
            throw new ExcepcionDeDominio(MensajesBeca.ProgramaSinMontoNiModalidad, "PROGRAMA_SIN_MONTO_NI_MODALIDAD");
        }

        ExigirActivaParaCalendario();

        ArgumentNullException.ThrowIfNull(periodo);

        var tramo = _tramos.FirstOrDefault(t => t.Periodo == periodo)
            ?? throw new ExcepcionDeDominio(MensajesBeca.TramoPeriodoNoEncontrado(periodo.Valor), "TRAMO_PERIODO_NO_ENCONTRADO");

        if (entradas is null || entradas.Count == 0)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsosVacios, "DESEMBOLSOS_VACIOS");
        }

        foreach (var entrada in entradas)
        {
            ArgumentNullException.ThrowIfNull(entrada);
            ArgumentNullException.ThrowIfNull(entrada.Monto);

            if (entrada.Monto.Cantidad <= 0m)
            {
                throw new ExcepcionDeDominio(MensajesBeca.MontoDesembolsoPositivo, "DESEMBOLSO_MONTO_INVALIDO");
            }

            if (!string.Equals(entrada.Monto.Moneda, tramo.MontoAprobado.Moneda, StringComparison.OrdinalIgnoreCase))
            {
                throw new ExcepcionDeDominio(
                    MensajesBeca.MonedaDesembolsoIncompatible(tramo.MontoAprobado.Moneda, entrada.Monto.Moneda),
                    "MONEDA_DESEMBOLSO_INCOMPATIBLE");
            }
        }

        // Se conserva todo lo ya ejecutado o en curso: los desembolsos no programados (salvo cancelados) y el
        // desembolso Programado que ya tiene un pago Registrado pendiente de confirmar (HU-20.1 paso 2, D8).
        var totalConservado = _desembolsos
            .Where(d => d.Periodo == periodo &&
                        d.Estado != EstadoDesembolso.Cancelado &&
                        (d.Estado != EstadoDesembolso.Programado || TienePagoRegistrado(d)))
            .Sum(d => d.Monto.Cantidad);

        var totalNuevo = entradas.Sum(e => e.Monto.Cantidad);
        var totalPeriodo = totalConservado + totalNuevo;

        if (totalPeriodo > tramo.MontoAprobado.Cantidad)
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.TotalProgramadoSuperaAprobado(periodo.Valor, totalPeriodo, tramo.MontoAprobado.Cantidad),
                "CALENDARIO_SUPERA_APROBADO");
        }

        var modalidadEfectiva = modalidadVigente ?? Modalidad;
        var destinatario = modalidadEfectiva == ModalidadPago.DirectoUniversidad
            ? DestinatarioDesembolso.Universidad
            : DestinatarioDesembolso.Becario;

        var nuevos = entradas
            .Select(e => new Desembolso(
                Guid.NewGuid(),
                periodo,
                e.FechaPrevista,
                e.Monto,
                destinatario,
                EstadoDesembolso.Programado))
            .ToList();

        _desembolsos.RemoveAll(d => d.Periodo == periodo &&
                                    d.Estado == EstadoDesembolso.Programado &&
                                    !TienePagoRegistrado(d));
        _desembolsos.AddRange(nuevos);

        IncrementarVersion();
        Registrar(new CalendarioDesembolsosProgramado(
            Id,
            periodo.Valor,
            totalPeriodo,
            tramo.MontoAprobado.Moneda,
            nuevos.Count,
            ahoraUtc));
    }

    private static bool TienePagoRegistrado(Desembolso desembolso) =>
        desembolso.Pagos.Any(p => p.Estado == EstadoPago.Registrado);

    private void ExigirActivaParaCalendario()
    {
        switch (Estado)
        {
            case EstadoBeca.Activa:
                return;
            case EstadoBeca.Suspendida:
                throw new ExcepcionDeDominio(MensajesBeca.DesembolsosEnPausa, "BECA_SUSPENDIDA");
            case EstadoBeca.Revocada:
                throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaRevocada, "BECA_REVOCADA");
            case EstadoBeca.Concluida:
                throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaConcluida, "BECA_CONCLUIDA");
            case EstadoBeca.Inactiva:
                throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaInactiva, "BECA_INACTIVA");
            default:
                throw new ExcepcionDeDominio(MensajesBeca.BecaAunNoActiva, "BECA_NO_ACTIVA");
        }
    }

    /// <summary>
    /// Regla única que deben consumir los desembolsos (RF-19/RF-20): una beca suspendida tiene sus desembolsos en pausa
    /// (HU-21.1), una revocada/concluida/inactiva no recibe desembolsos y no inician pagos sin compromiso firmado.
    /// </summary>
    public void ExigirDesembolsosPermitidos()
    {
        ExigirDesembolsosNoPausados();

        if (Estado == EstadoBeca.Revocada)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaRevocada, "BECA_REVOCADA");
        }

        if (Estado == EstadoBeca.Concluida)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaConcluida, "BECA_CONCLUIDA");
        }

        if (Estado == EstadoBeca.Inactiva)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaInactiva, "BECA_INACTIVA");
        }

        if (CompromisoPendiente)
        {
            throw new ExcepcionDeDominio(MensajesBeca.CompromisoPendienteDesembolso, "COMPROMISO_PENDIENTE");
        }
    }

    /// <summary>
    /// Registra un desembolso efectivamente realizado, dejándolo en estado Registrado pendiente de confirmación OTP (RF-20, HU-20.1).
    /// </summary>
    public Pago RegistrarPago(
        Guid desembolsoId,
        DateOnly fecha,
        Dinero monto,
        string? metodo,
        DestinatarioDesembolso destinatario,
        Guid actorUsuarioId,
        string? actorNombre,
        DateTimeOffset ahoraUtc,
        Guid? pagoId = null)
    {
        ExigirEstadoParaEjecutarPago(confirmacion: false);
        ArgumentNullException.ThrowIfNull(monto);

        if (string.IsNullOrWhiteSpace(metodo))
        {
            throw new ExcepcionDeDominio(MensajesBeca.MetodoDesembolsoObligatorio, "METODO_DESEMBOLSO_OBLIGATORIO");
        }

        if (monto.Cantidad <= 0m)
        {
            throw new ExcepcionDeDominio(MensajesBeca.MontoDesembolsoPositivo, "DESEMBOLSO_MONTO_INVALIDO");
        }

        var desembolso = ObtenerDesembolsoObligatorio(desembolsoId);
        var tramo = ObtenerTramoObligatorio(desembolso.Periodo);

        if (!string.Equals(monto.Moneda, tramo.MontoAprobado.Moneda, StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.MonedaDesembolsoIncompatible(tramo.MontoAprobado.Moneda, monto.Moneda),
                "MONEDA_DESEMBOLSO_INCOMPATIBLE");
        }

        if (destinatario != desembolso.Destinatario)
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.DestinatarioNoCoincideModalidad,
                "DESTINATARIO_NO_COINCIDE_MODALIDAD");
        }

        if (desembolso.Estado == EstadoDesembolso.Pagado)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsoYaConfirmado, "DESEMBOLSO_YA_CONFIRMADO");
        }

        if (desembolso.Estado != EstadoDesembolso.Programado)
        {
            throw new ExcepcionDeDominio(
                "El desembolso no está disponible en estado Programado para registrar un pago.",
                "DESEMBOLSO_ESTADO_INVALIDO");
        }

        if (desembolso.Pagos.Any(p => p.Estado == EstadoPago.Registrado))
        {
            throw new ExcepcionDeDominio(
                "Este desembolso ya tiene un pago registrado pendiente de confirmación.",
                "PAGO_PENDIENTE_EXISTENTE");
        }

        var acumuladoPeriodo = _desembolsos
            .Where(d => d.Periodo == desembolso.Periodo)
            .SelectMany(d => d.Pagos)
            .Where(p => p.Estado is EstadoPago.Confirmado or EstadoPago.Registrado)
            .Sum(p => p.Monto.Cantidad);

        if (acumuladoPeriodo + monto.Cantidad > tramo.MontoAprobado.Cantidad)
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.PagoSuperaAprobado(desembolso.Periodo.Valor, tramo.MontoAprobado.Cantidad),
                "PAGO_SUPERA_APROBADO");
        }

        var pago = new Pago(
            pagoId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            fecha,
            monto,
            metodo,
            destinatario,
            actorUsuarioId,
            actorNombre,
            ahoraUtc);

        desembolso.AgregarPagoRegistrado(pago);
        IncrementarVersion();
        Registrar(new PagoRegistrado(
            Id,
            desembolso.Id,
            pago.Id,
            pago.Monto.Cantidad,
            pago.Monto.Moneda,
            pago.Fecha,
            ahoraUtc));

        return pago;
    }

    /// <summary>
    /// Valida antes de consumir el OTP en S1 que el desembolso y su pago pendiente pueden confirmarse (HU-20.1).
    /// </summary>
    public (Desembolso Desembolso, Pago Pago) ValidarConfirmacionPago(Guid desembolsoId, Guid? pagoId = null)
    {
        ExigirEstadoParaEjecutarPago(confirmacion: true);

        var desembolso = ObtenerDesembolsoObligatorio(desembolsoId);
        var pagoPorId = pagoId is { } id && id != Guid.Empty
            ? desembolso.Pagos.FirstOrDefault(p => p.Id == id)
            : null;

        if (desembolso.Estado == EstadoDesembolso.Pagado || pagoPorId?.Estado == EstadoPago.Confirmado)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsoYaConfirmado, "DESEMBOLSO_YA_CONFIRMADO");
        }

        var pagoPendiente = pagoPorId is { Estado: EstadoPago.Registrado }
            ? pagoPorId
            : (pagoId is { } idBuscado && idBuscado != Guid.Empty
                ? null
                : desembolso.ObtenerPagoPendiente());

        if (pagoPendiente is null)
        {
            throw new ExcepcionDeDominio(
                "No existe un pago registrado pendiente de confirmación para este desembolso.",
                "PAGO_NO_ENCONTRADO");
        }

        var tramo = ObtenerTramoObligatorio(desembolso.Periodo);
        var confirmadosPeriodo = SumarPagosConfirmadosPeriodo(desembolso.Periodo);
        if (confirmadosPeriodo + pagoPendiente.Monto.Cantidad > tramo.MontoAprobado.Cantidad)
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.PagoSuperaAprobado(desembolso.Periodo.Valor, tramo.MontoAprobado.Cantidad),
                "PAGO_SUPERA_APROBADO");
        }

        return (desembolso, pagoPendiente);
    }

    /// <summary>
    /// Confirma un pago registrado tras validar el OTP, marcando el desembolso como Pagado (HU-20.1).
    /// </summary>
    public Pago ConfirmarPago(
        Guid desembolsoId,
        Guid? pagoId,
        Guid actorUsuarioId,
        string? actorNombre,
        DateTimeOffset ahoraUtc)
    {
        var (desembolso, pago) = ValidarConfirmacionPago(desembolsoId, pagoId);
        desembolso.ConfirmarPago(pago, actorUsuarioId, actorNombre, ahoraUtc);
        IncrementarVersion();
        Registrar(new PagoConfirmado(
            Id,
            desembolso.Id,
            pago.Id,
            pago.Monto.Cantidad,
            pago.Monto.Moneda,
            pago.Destinatario.ToString(),
            pago.Fecha,
            ahoraUtc));

        return pago;
    }

    /// <summary>
    /// Marca un desembolso confirmado como Fallido o Devuelto conservando autor y fecha originales sin permitir doble marca (HU-20.2).
    /// </summary>
    public Pago MarcarIncidenciaDesembolso(
        Guid desembolsoId,
        TipoIncidenciaPago? tipoIncidencia,
        Guid actorUsuarioId,
        string? actorNombre,
        DateTimeOffset ahoraUtc)
    {
        if (!tipoIncidencia.HasValue)
        {
            throw new ExcepcionDeDominio(MensajesBeca.TipoIncidenciaObligatorio, "TIPO_INCIDENCIA_OBLIGATORIO");
        }

        var desembolso = ObtenerDesembolsoObligatorio(desembolsoId);
        var pagoMarcado = desembolso.MarcarIncidencia(tipoIncidencia.Value, actorUsuarioId, actorNombre, ahoraUtc);
        IncrementarVersion();

        if (tipoIncidencia.Value == TipoIncidenciaPago.Fallido)
        {
            Registrar(new PagoFallido(Id, desembolso.Id, pagoMarcado.Id, actorUsuarioId, ahoraUtc));
        }
        else
        {
            Registrar(new PagoDevuelto(Id, desembolso.Id, pagoMarcado.Id, actorUsuarioId, ahoraUtc));
        }

        return pagoMarcado;
    }

    /// <summary>
    /// Valida antes de consumir el OTP en S1 que el desembolso con incidencia puede resolverse mediante un nuevo pago (HU-20.2).
    /// </summary>
    public (Desembolso Desembolso, Pago PagoConIncidencia) ValidarResolucionDesembolso(
        Guid desembolsoId,
        Dinero montoNuevoPago,
        string? metodoNuevoPago,
        DestinatarioDesembolso destinatario,
        string? descripcionResolucion)
    {
        if (string.IsNullOrWhiteSpace(descripcionResolucion))
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.DescripcionResolucionObligatoria,
                "DESCRIPCION_RESOLUCION_OBLIGATORIA");
        }

        if (string.IsNullOrWhiteSpace(metodoNuevoPago))
        {
            throw new ExcepcionDeDominio(MensajesBeca.MetodoDesembolsoObligatorio, "METODO_DESEMBOLSO_OBLIGATORIO");
        }

        ArgumentNullException.ThrowIfNull(montoNuevoPago);
        if (montoNuevoPago.Cantidad <= 0m)
        {
            throw new ExcepcionDeDominio(MensajesBeca.MontoDesembolsoPositivo, "DESEMBOLSO_MONTO_INVALIDO");
        }

        ExigirEstadoParaEjecutarPago(confirmacion: true);

        var desembolso = ObtenerDesembolsoObligatorio(desembolsoId);
        if (desembolso.Estado != EstadoDesembolso.ConIncidencia)
        {
            throw new ExcepcionDeDominio(
                "El desembolso no tiene una incidencia abierta para resolver.",
                "DESEMBOLSO_SIN_INCIDENCIA");
        }

        var pagoAnterior = desembolso.ObtenerUltimoPagoConIncidencia()
            ?? throw new ExcepcionDeDominio(
                "El desembolso no registra un pago fallido o devuelto previo.",
                "DESEMBOLSO_SIN_INCIDENCIA");

        var tramo = ObtenerTramoObligatorio(desembolso.Periodo);
        if (!string.Equals(montoNuevoPago.Moneda, tramo.MontoAprobado.Moneda, StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.MonedaDesembolsoIncompatible(tramo.MontoAprobado.Moneda, montoNuevoPago.Moneda),
                "MONEDA_DESEMBOLSO_INCOMPATIBLE");
        }

        if (destinatario != desembolso.Destinatario)
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.DestinatarioNoCoincideModalidad,
                "DESTINATARIO_NO_COINCIDE_MODALIDAD");
        }

        var confirmadosPeriodo = SumarPagosConfirmadosPeriodo(desembolso.Periodo);
        if (confirmadosPeriodo + montoNuevoPago.Cantidad > tramo.MontoAprobado.Cantidad)
        {
            throw new ExcepcionDeDominio(
                MensajesBeca.PagoSuperaAprobado(desembolso.Periodo.Valor, tramo.MontoAprobado.Cantidad),
                "PAGO_SUPERA_APROBADO");
        }

        return (desembolso, pagoAnterior);
    }

    /// <summary>
    /// Resuelve un desembolso fallido o devuelto creando un nuevo pago confirmado sin sobrescribir la marca original (HU-20.2).
    /// </summary>
    public Pago ResolverDesembolso(
        Guid desembolsoId,
        DateOnly fechaNuevoPago,
        Dinero montoNuevoPago,
        string? metodoNuevoPago,
        DestinatarioDesembolso destinatario,
        string? descripcionResolucion,
        Guid actorUsuarioId,
        string? actorNombre,
        DateTimeOffset ahoraUtc,
        Guid? nuevoPagoId = null)
    {
        var (desembolso, pagoAnterior) = ValidarResolucionDesembolso(
            desembolsoId,
            montoNuevoPago,
            metodoNuevoPago,
            destinatario,
            descripcionResolucion);

        var nuevoPago = Pago.CrearResuelto(
            nuevoPagoId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            fechaNuevoPago,
            montoNuevoPago,
            metodoNuevoPago,
            destinatario,
            actorUsuarioId,
            actorNombre,
            ahoraUtc,
            descripcionResolucion,
            pagoAnterior.Id);

        desembolso.ResolverConNuevoPago(nuevoPago);
        IncrementarVersion();
        Registrar(new PagoConfirmado(
            Id,
            desembolso.Id,
            nuevoPago.Id,
            nuevoPago.Monto.Cantidad,
            nuevoPago.Monto.Moneda,
            nuevoPago.Destinatario.ToString(),
            nuevoPago.Fecha,
            ahoraUtc));

        return nuevoPago;
    }

    private void ExigirEstadoParaEjecutarPago(bool confirmacion)
    {
        if (Estado == EstadoBeca.Revocada)
        {
            throw new ExcepcionDeDominio(
                confirmacion ? MensajesBeca.BecaRevocadaNoConfirmaDesembolso : MensajesBeca.DesembolsosBecaRevocada,
                "BECA_REVOCADA");
        }

        if (Estado == EstadoBeca.Suspendida)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsosEnPausa, "BECA_SUSPENDIDA");
        }

        if (Estado == EstadoBeca.Concluida)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaConcluida, "BECA_CONCLUIDA");
        }

        if (Estado == EstadoBeca.Inactiva)
        {
            throw new ExcepcionDeDominio(MensajesBeca.DesembolsosBecaInactiva, "BECA_INACTIVA");
        }

        if (CompromisoPendiente)
        {
            throw new ExcepcionDeDominio(MensajesBeca.CompromisoNoFirmadoDesembolso, "COMPROMISO_PENDIENTE");
        }

        if (Estado != EstadoBeca.Activa)
        {
            throw new ExcepcionDeDominio(MensajesBeca.BecaAunNoActiva, "BECA_NO_ACTIVA");
        }
    }

    private Desembolso ObtenerDesembolsoObligatorio(Guid desembolsoId) =>
        _desembolsos.FirstOrDefault(d => d.Id == desembolsoId)
        ?? throw new ExcepcionDeDominio("El desembolso indicado no pertenece a esta beca.", "DESEMBOLSO_NO_ENCONTRADO");

    private TramoBeca ObtenerTramoObligatorio(CodigoPeriodo periodo) =>
        _tramos.FirstOrDefault(t => t.Periodo == periodo)
        ?? throw new ExcepcionDeDominio(MensajesBeca.TramoPeriodoNoEncontrado(periodo.Valor), "TRAMO_PERIODO_NO_ENCONTRADO");

    private decimal SumarPagosConfirmadosPeriodo(CodigoPeriodo periodo) =>
        _desembolsos
            .Where(d => d.Periodo == periodo)
            .SelectMany(d => d.Pagos)
            .Where(p => p.Estado == EstadoPago.Confirmado)
            .Sum(p => p.Monto.Cantidad);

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

    /// <summary>
    /// Acciones de suspensión, reanudación, revocación y reactivación tras pausa con su disponibilidad (HU-21.1, HU-21.2,
    /// HU-22.1, HU-27.2). La exigencia
    /// de motivo e incumplimiento grave para revocar se valida al confirmar, no al listar.
    /// </summary>
    public IReadOnlyList<AccionBecaDisponible> AccionesDisponibles()
    {
        var suspension = EvaluarSuspension();
        var reanudacion = EvaluarReanudacion();
        var revocacion = EvaluarRevocacionPorEstado();
        var reactivacion = EvaluarReactivacionTrasPausa();

        return
        [
            new AccionBecaDisponible(AccionBeca.Suspender, suspension is null, suspension?.Mensaje),
            new AccionBecaDisponible(AccionBeca.Reanudar, reanudacion is null, reanudacion?.Mensaje),
            new AccionBecaDisponible(AccionBeca.Revocar, revocacion is null, revocacion?.Mensaje),
            new AccionBecaDisponible(AccionBeca.ReactivarTrasPausa, reactivacion is null, reactivacion?.Mensaje)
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

    /// <summary>Impedimento por estado para cada consecuencia (HU-25.2 FA-6, E10): reutiliza HU-21.1 y HU-22.1.</summary>
    private (string Codigo, string Mensaje)? EvaluarConsecuenciaPorEstado(Consecuencia tipo) => tipo switch
    {
        Consecuencia.SUSPENSION => EvaluarSuspension(),
        Consecuencia.REVOCACION => EvaluarRevocacionPorEstado(),
        _ => TransicionesBeca.EsFinal(Estado)
            ? ("BECA_EN_ESTADO_FINAL", MensajesBeca.BecaEstadoFinalSinConsecuencias)
            : null
    };

    /// <summary>Estados desde los que se revoca: Activa, Suspendida e Inactiva (DDD §15.2; R29, R33).</summary>
    private (string Codigo, string Mensaje)? EvaluarRevocacionPorEstado() => Estado switch
    {
        EstadoBeca.Activa or EstadoBeca.Suspendida or EstadoBeca.Inactiva => null,
        EstadoBeca.Revocada or EstadoBeca.Concluida => ("BECA_ESTADO_FINAL", MensajesBeca.BecaEstadoFinalNoCambia),
        _ => ("BECA_NO_REVOCABLE", MensajesBeca.BecaNoRevocable)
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
