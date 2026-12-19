using Ascenso.S4.Becas.Domain.Eventos;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Pausa de la beca (RF-27: HU-27.1, HU-27.2; DDD_v3.3 §11b, §15.2, §15.12, §16.2). Vive en un archivo propio del
/// agregado para no mezclarse con los demás RF de <see cref="Beca"/>. La pausa aprobada es una
/// <see cref="Suspension"/> de tipo <see cref="TipoSuspension.Pausa"/> con el motivo "Pausa" y la fecha de vencimiento
/// como fecha de revisión (supuesto S5). No agrega transiciones a <see cref="TransicionesBeca"/>.
/// </summary>
public sealed partial class Beca
{
    /// <summary>Motivo de la suspensión cuando es una pausa (HU-27.1: "Suspendida con el motivo 'Pausa'").</summary>
    public const string MotivoSuspensionPausa = "Pausa";

    /// <summary>Motivo de <c>BecaInactivada</c> cuando la pausa vence sin reactivarse (HU-27.2, C3).</summary>
    public const string MotivoInactivacionPausaVencida = "PAUSA_VENCIDA";

    private readonly List<SolicitudPausa> _solicitudesPausa = [];

    /// <summary>Solicitudes de pausa de la beca, pendientes y resueltas (HU-27.1).</summary>
    public IReadOnlyCollection<SolicitudPausa> SolicitudesPausa => _solicitudesPausa.AsReadOnly();

    /// <summary>La beca está Suspendida por una pausa vigente (HU-27.2: único caso del flujo de reactivación).</summary>
    public bool EnPausa => Estado == EstadoBeca.Suspendida && SuspensionVigente?.Tipo == TipoSuspension.Pausa;

    /// <summary>
    /// El becario solicita una pausa (HU-27.1 pasos 1–5). Valida, en este orden: motivo (FA-5), beca Activa (FA-2),
    /// duración positiva (D-3), duración máxima conocida (D-5) y no mayor que la del programa (FA-1; con 0 el programa
    /// no permite pausas, C17 y D-4). La beca sigue Activa hasta que se apruebe.
    /// </summary>
    public SolicitudPausa SolicitarPausa(
        MotivoPausa? motivo,
        int duracionMeses,
        string? explicacion,
        int? duracionMaxPausaMeses,
        Guid solicitanteUsuarioId,
        DateTimeOffset ahoraUtc,
        Guid? solicitudId = null)
    {
        if (motivo is null || !Enum.IsDefined(motivo.Value))
        {
            throw new ExcepcionDeDominio(MensajesPausa.MotivoObligatorio, "MOTIVO_PAUSA_OBLIGATORIO");
        }

        if (Estado != EstadoBeca.Activa)
        {
            throw new ExcepcionDeDominio(MensajesPausa.SoloBecaActiva, "PAUSA_BECA_NO_ACTIVA");
        }

        if (duracionMeses < 1)
        {
            throw new ExcepcionDeDominio(MensajesPausa.DuracionMinima, "DURACION_PAUSA_INVALIDA");
        }

        if (duracionMaxPausaMeses is not { } maxima)
        {
            throw new ExcepcionDeDominio(MensajesPausa.DuracionMaximaNoDisponible, "PAUSA_SIN_DURACION_MAXIMA");
        }

        if (duracionMeses > maxima)
        {
            throw new ExcepcionDeDominio(MensajesPausa.SuperaDuracionMaxima(maxima), "PAUSA_SUPERA_DURACION_MAXIMA");
        }

        var solicitud = new SolicitudPausa(
            solicitudId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            motivo.Value,
            duracionMeses,
            explicacion,
            solicitanteUsuarioId,
            ahoraUtc);

        _solicitudesPausa.Add(solicitud);
        IncrementarVersion();
        Registrar(new PausaSolicitada(Id, solicitud.Id, solicitud.Motivo.ToString(), solicitud.DuracionMeses, ahoraUtc));

        return solicitud;
    }

    /// <summary>
    /// Fecha de vencimiento de una pausa aprobada hoy (UTC-4) con la duración solicitada (decisión D-1): el día de la
    /// aprobación más la duración en meses. Ejemplo HU-27.2 E7: 3 meses aprobados el 01/12/2026 vencen el 01/03/2027.
    /// </summary>
    public static DateOnly CalcularVencimientoPausa(DateTimeOffset aprobacionUtc, int duracionMeses) =>
        DiaCaracas(aprobacionUtc).AddMonths(duracionMeses);

    /// <summary>
    /// Aprueba una solicitud pendiente (HU-27.1 pasos 7–8): exige justificación (FA-4) y beca Activa (FA-6). La beca
    /// pasa a Suspendida con el motivo "Pausa" y sus desembolsos programados dentro de la pausa quedan aplazados.
    /// </summary>
    public Suspension AprobarPausa(Guid solicitudId, string? justificacion, Guid autorId, DateTimeOffset ahoraUtc)
    {
        var solicitud = ObtenerSolicitudPausaPendiente(solicitudId);
        var texto = ExigirJustificacionPausa(justificacion);

        // FA-6 / Escenario 11: la transición a Suspendida solo parte de Activa; la beca conserva su estado.
        if (Estado != EstadoBeca.Activa)
        {
            throw new ExcepcionDeDominio(MensajesPausa.BecaYaNoActiva, "PAUSA_BECA_YA_NO_ACTIVA");
        }

        var inicio = DiaCaracas(ahoraUtc);
        var vencimiento = CalcularVencimientoPausa(ahoraUtc, solicitud.DuracionMeses);

        var pausa = new Suspension(
            Guid.NewGuid(),
            TipoSuspension.Pausa,
            new Justificacion(MotivoSuspensionPausa),
            accionRequerida: null,
            vencimiento,
            ahoraUtc);

        CambiarEstado(EstadoBeca.Suspendida);
        _suspensiones.Add(pausa);

        // HU-27.1 paso 8: se detienen los desembolsos programados dentro de la pausa (misma regla que HU-21.1).
        foreach (var desembolso in _desembolsos)
        {
            if (desembolso.Estado == EstadoDesembolso.Programado &&
                desembolso.FechaPrevista >= inicio &&
                desembolso.FechaPrevista <= vencimiento)
            {
                desembolso.Aplazar();
            }
        }

        solicitud.Aprobar(texto, autorId, pausa.Id, ahoraUtc);
        IncrementarVersion();

        Registrar(new BecaSuspendida(Id, pausa.Id, pausa.Motivo.Texto, pausa.AccionRequerida, pausa.FechaRevision, ahoraUtc));

        return pausa;
    }

    /// <summary>Rechaza una solicitud pendiente con justificación (HU-27.1 FA-3, FA-4). La beca no cambia de estado.</summary>
    public SolicitudPausa RechazarPausa(Guid solicitudId, string? justificacion, Guid autorId, DateTimeOffset ahoraUtc)
    {
        var solicitud = ObtenerSolicitudPausaPendiente(solicitudId);
        var texto = ExigirJustificacionPausa(justificacion);

        solicitud.Rechazar(texto, autorId, ahoraUtc);
        IncrementarVersion();
        Registrar(new PausaRechazada(Id, solicitud.Id, ahoraUtc));

        return solicitud;
    }

    /// <summary>
    /// Reactivación tras verificar de nuevo el estatus académico (HU-27.2). Exige una pausa vigente, el resultado de la
    /// verificación (FA-1) y la justificación (D-7). Con un resultado favorable cierra la pausa, la beca vuelve a Activa
    /// y solo los desembolsos con fecha desde la reactivación vuelven a poder registrarse; los que vencieron durante la
    /// pausa siguen aplazados (Anexo B #12). Con un resultado no favorable la beca no cambia (FA-2).
    /// </summary>
    public ResultadoReactivacionTrasPausa ReactivarTrasPausa(
        ResultadoVerificacionAcademica? resultado,
        string? justificacion,
        DateTimeOffset ahoraUtc)
    {
        if (!EnPausa)
        {
            throw new ExcepcionDeDominio(MensajesPausa.BecaNoEnPausa, "PAUSA_NO_VIGENTE");
        }

        if (resultado is null || !Enum.IsDefined(resultado.Value))
        {
            throw new ExcepcionDeDominio(MensajesPausa.VerificacionObligatoria, "VERIFICACION_ACADEMICA_OBLIGATORIA");
        }

        ExigirJustificacionPausa(justificacion);
        var pausa = SuspensionVigente!;

        if (resultado == ResultadoVerificacionAcademica.NoFavorable)
        {
            return new ResultadoReactivacionTrasPausa(false, resultado.Value, pausa);
        }

        pausa.Cerrar(ahoraUtc);
        CambiarEstado(EstadoBeca.Activa);

        var desde = DiaCaracas(ahoraUtc);
        foreach (var desembolso in _desembolsos)
        {
            desembolso.ReprogramarSiVenceDesde(desde);
        }

        IncrementarVersion();
        Registrar(new BecaReactivadaTrasPausa(Id, pausa.Id, ahoraUtc));

        return new ResultadoReactivacionTrasPausa(true, resultado.Value, pausa);
    }

    /// <summary>
    /// La pausa vencida: terminó en UTC-4 el día de vencimiento completo, hasta las 23:59 (R20). Ese día todavía
    /// admite la reactivación (HU-27.2 E7).
    /// </summary>
    public bool PausaVencida(DateTimeOffset ahoraUtc) =>
        EnPausa &&
        SuspensionVigente!.FechaRevision is { } vencimiento &&
        ahoraUtc >= RelojSistemaCaracas.InicioDeDiaCaracas(vencimiento.AddDays(1));

    /// <summary>
    /// Corresponde avisar al coordinador (HU-27.2 E8): la pausa sigue vigente, ya comenzó en UTC-4 el día de
    /// vencimiento, todavía no venció y el aviso no se envió.
    /// </summary>
    public bool RequiereAvisoVencimientoPausa(DateTimeOffset ahoraUtc) =>
        EnPausa &&
        SuspensionVigente is { AvisoRevisionEnviadoUtc: null } vigente &&
        vigente.RevisionAlcanzada(ahoraUtc) &&
        !PausaVencida(ahoraUtc);

    /// <summary>Marca, una sola vez, el aviso del vencimiento de la pausa (HU-27.2 E8). No cambia el estado.</summary>
    public Suspension MarcarAvisoVencimientoPausaEnviado(DateTimeOffset ahoraUtc)
    {
        if (!RequiereAvisoVencimientoPausa(ahoraUtc))
        {
            throw new ExcepcionDeDominio("La pausa no requiere aviso de vencimiento.", "AVISO_VENCIMIENTO_PAUSA_NO_APLICA");
        }

        var pausa = SuspensionVigente!;
        pausa.MarcarAvisoRevisionEnviado(ahoraUtc);
        IncrementarVersion();

        Registrar(new RevisionSuspensionAlcanzada(Id, pausa.Id, pausa.FechaRevision!.Value, ahoraUtc));

        return pausa;
    }

    /// <summary>
    /// Pausa vencida sin reactivar (HU-27.2 E7, FA-5; C3, R18b): cierra la pausa y deja la beca Inactiva, sin ingresos
    /// en el periodo siguiente. No toca los desembolsos: una beca Inactiva ya no puede pagarlos y puede volver a Activa
    /// (HU-26.2). Conserva su cupo y su presupuesto (R27).
    /// </summary>
    public Suspension VencerPausa(DateTimeOffset ahoraUtc)
    {
        if (!PausaVencida(ahoraUtc))
        {
            throw new ExcepcionDeDominio("La pausa todavía no venció.", "PAUSA_NO_VENCIDA");
        }

        var pausa = SuspensionVigente!;
        pausa.Cerrar(ahoraUtc);
        CambiarEstado(EstadoBeca.Inactiva);
        IncrementarVersion();

        // Mismo evento de dominio que la inactivación por no renovar (RF-26), sin periodo de ventana: la pausa vencida no
        // nace del cierre de una ventana de renovación, y su RegistroDecision tampoco lleva "codigoPeriodo".
        Registrar(new BecaInactivada(Id, CodigoPeriodo: string.Empty, MotivoInactivacionPausaVencida, ahoraUtc));

        return pausa;
    }

    /// <summary>Disponibilidad de la reactivación tras pausa para <see cref="AccionesDisponibles"/>.</summary>
    private (string Codigo, string Mensaje)? EvaluarReactivacionTrasPausa() =>
        EnPausa ? null : ("PAUSA_NO_VIGENTE", MensajesPausa.BecaNoEnPausa);

    private SolicitudPausa ObtenerSolicitudPausaPendiente(Guid solicitudId)
    {
        var solicitud = _solicitudesPausa.FirstOrDefault(s => s.Id == solicitudId)
            ?? throw new ExcepcionDeDominio(MensajesPausa.SolicitudNoEncontrada, "SOLICITUD_PAUSA_NO_ENCONTRADA");

        if (!solicitud.EstaPendiente)
        {
            throw new ExcepcionDeDominio(MensajesPausa.SolicitudYaResuelta, "SOLICITUD_PAUSA_YA_RESUELTA");
        }

        return solicitud;
    }

    private static Justificacion ExigirJustificacionPausa(string? justificacion)
    {
        if (string.IsNullOrWhiteSpace(justificacion))
        {
            throw new ExcepcionDeDominio(MensajesPausa.JustificacionObligatoria, "JUSTIFICACION_PAUSA_OBLIGATORIA");
        }

        return new Justificacion(justificacion);
    }

    private static DateOnly DiaCaracas(DateTimeOffset momentoUtc) =>
        DateOnly.FromDateTime(RelojSistemaCaracas.ConvertirACaracas(momentoUtc).DateTime);
}
