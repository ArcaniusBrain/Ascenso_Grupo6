using System.Globalization;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Mensajes visibles de las transiciones de la beca. Los marcados como literales de la HU se copian tal cual;
/// los demás son propuestos y se confirman en la revisión del cambio suspender-beca (design.md, Open Questions).
/// </summary>
public static class MensajesBeca
{
    // Literales de HU-21.1.
    public const string MotivoSuspensionObligatorio = "Debes indicar el motivo de la suspensión.";
    public const string FechaRevisionOIndefinida = "Indica una fecha de revisión o marca la suspensión como indefinida.";
    public const string DesembolsosEnPausa = "La beca está suspendida. Sus desembolsos están en pausa.";

    // Literal de HU-21.2.
    public const string JustificacionReanudacionObligatoria = "Debes justificar la reanudación.";

    // Literales de HU-22.1.
    public const string MotivoRevocacionObligatorio = "Debes documentar el motivo de la revocación.";
    public const string ActivaSoloPorIncumplimientoGrave =
        "Una beca activa solo se revoca directamente por incumplimiento grave. Suspéndela primero.";
    public const string CodigoRevocacionNoValido = "El código no es válido. Solicita uno nuevo.";

    // Propuestos para RF-22 (revocar-beca, design.md Open Questions).
    public const string BecaNoRevocable = "Esta beca no se puede revocar en su estado actual.";
    public const string BecaEstadoFinalNoCambia = "Una beca revocada o concluida no cambia de estado.";
    public const string DesembolsosBecaRevocada = "La beca está revocada. No recibe más desembolsos.";
    public const string VerificacionCodigoNoDisponible = "No se pudo verificar el código. Intenta de nuevo en unos minutos.";
    public const string RevocacionFallidaTrasCodigo =
        "No se pudo completar la revocación. Solicita un código nuevo e inténtalo otra vez.";

    // Propuestos (la HU describe la conducta, pero no fija el texto).
    public const string AccionRequeridaObligatoria = "Indica lo que el becario debe resolver para reanudar.";
    public const string BecaYaSuspendida = "La beca ya está suspendida. Puedes reanudarla o revocarla.";
    public const string SoloBecaActivaSeSuspende = "Solo se puede suspender una beca activa.";
    public const string BecaEnPausa = "Esta beca está en pausa. Usa la reactivación tras pausa.";
    public const string BecaConcluidaNoSeReactiva = "Una beca concluida no se reactiva.";
    public const string BecaRevocadaNoSeReactiva = "Una beca revocada no se reactiva.";
    public const string BecaYaNoSuspendida = "La beca ya no está suspendida.";
    public const string BecaNoSuspendida = "La beca no está suspendida.";

    // RF-25 / HU-25.2: consecuencia por incumplimiento de permanencia. El primero es literal de la HU (FA-1, E3);
    // los demás son técnicos porque la HU describe la conducta, pero no fija el texto (design.md §2).
    public const string SiguientePasoObligatorio = "Indica el siguiente paso para el becario.";
    public const string ConsecuenciaNoContemplada = "La política vigente del programa no contempla esta consecuencia.";
    public const string ConsecuenciaYaAplicada = "Ya se aplicó una consecuencia por esta evaluación de permanencia.";
    public const string CasoNoCorresponde = "La evaluación de permanencia no corresponde a esta beca.";
    public const string BecaEstadoFinalSinConsecuencias = "Una beca revocada o concluida no admite consecuencias.";

    // RF-17 / HU-17.2: compromiso del becario.
    public const string ProgramaNoExigeCompromiso = "Este programa no exige firmar un compromiso para activar la beca.";
    public const string CompromisoYaFirmado = "El compromiso de esta beca ya fue firmado.";
    public static string CompromisoBecaNoOtorgada(EstadoBeca estado)
        => $"Solo se puede firmar el compromiso cuando la beca está en estado otorgada (estado actual: {estado}).";
    public const string SoloTitularFirmaCompromiso = "Solo el becario titular puede firmar el compromiso de su beca.";
    public const string CompromisoPendienteDesembolso = "No se pueden ejecutar desembolsos mientras la firma del compromiso siga pendiente.";
    public const string CompromisoCondicionesNoDefinidas = "El programa exige compromiso, pero aún no tiene condiciones configuradas.";

    // RF-19 / HU-19.1: calendario de desembolsos.
    public const string BecaAunNoActiva = "La beca de este becario aún no está Activa.";
    public const string ProgramaSinMontoNiModalidad = "El programa no tiene monto ni modalidad de pago definidos.";
    public const string DesembolsosBecaConcluida = "La beca está concluida. No recibe más desembolsos.";
    public const string DesembolsosBecaInactiva = "La beca está inactiva y no recibe dinero en ese periodo.";
    public const string MontoDesembolsoPositivo = "El monto de cada desembolso debe ser mayor que cero.";
    public const string DesembolsosVacios = "Debes indicar al menos un desembolso para el periodo.";
    public const string ConflictoConcurrenciaCalendario =
        "El calendario de desembolsos fue modificado por otro usuario. Recarga los datos antes de reintentar.";
    public const string AccesoDenegadoCalendario =
        "No tienes permiso para acceder o modificar este calendario de desembolsos.";

    public static string TramoPeriodoNoEncontrado(string periodo)
        => $"La beca no tiene un monto aprobado para el periodo {periodo}.";

    public static string MonedaDesembolsoIncompatible(string esperada, string recibida)
        => $"La moneda del desembolso ({recibida}) debe coincidir con la moneda aprobada ({esperada}).";

    public static string TotalProgramadoSuperaAprobado(string periodo, decimal totalProgramado, decimal montoAprobado)
        => $"El total programado para {periodo} ({FormatearMonto(totalProgramado)}) supera lo aprobado en la oferta ({FormatearMonto(montoAprobado)}).";

    // RF-20 / HU-20.1, HU-20.2, HU-20.3: pagos, incidencias y datos de pago.
    public const string MetodoDesembolsoObligatorio = "Indica el método del desembolso.";
    public const string CompromisoNoFirmadoDesembolso = "El becario no ha firmado el compromiso que exige el programa.";
    public const string DestinatarioNoCoincideModalidad =
        "El destinatario del pago debe coincidir con el definido en el calendario de la beca.";
    public const string CodigoConfirmacionDesembolsoNoValido = "El código no es válido. No se confirmó el desembolso.";
    public const string ExcedePresupuestoPrograma = "El desembolso excede el presupuesto aprobado del programa.";
    public const string BecaRevocadaNoConfirmaDesembolso = "La beca fue revocada. No se puede confirmar el desembolso.";
    public const string DesembolsoYaConfirmado = "Este desembolso ya fue confirmado.";
    public const string ConfirmacionFallidaTrasCodigo =
        "No se pudo confirmar el desembolso. Solicita un código nuevo e inténtalo otra vez.";
    public const string TipoIncidenciaObligatorio = "Indica si el desembolso fue fallido o devuelto.";
    public const string DesembolsoYaMarcadoIncidencia = "Este desembolso ya está marcado como fallido o devuelto.";
    public const string DescripcionResolucionObligatoria = "Describe cómo se resolvió el desembolso.";
    public const string CodigoDatosPagoNoValido = "El código no es válido. No se modificaron los datos de pago.";
    public const string BecaRevocadaNoModificaDatosPago = "La beca está revocada y no recibirá más desembolsos.";
    public const string BecaConcluidaNoModificaDatosPago = "La beca está concluida y no recibirá más desembolsos.";
    public const string AccesoDenegadoDatosPago = "No tienes permiso para acceder o modificar estos datos de pago.";
    public const string SoloTitularModificaDatosPago =
        "Solo el becario titular puede registrar o modificar sus datos de pago.";

    // RF-26 / HU-26.1: ventana y solicitud de renovación (literales de la HU).
    public const string CierreVentanaAnteriorApertura = "La fecha de cierre debe ser posterior a la de apertura.";
    public const string SoloBecaActivaSolicitaRenovacion = "Solo puedes solicitar la renovación con una beca activa.";
    public const string ProgramaSinPresupuestoParaRenovar = "El programa no tiene presupuesto disponible para renovar.";

    public static string VentanaRenovacionNoAbierta(string periodo)
        => $"La ventana de renovación para {periodo} no está abierta.";

    // RF-26: propuestos (la HU describe la conducta, pero no fija el texto; design.md de solicitar-renovacion-beca).
    public const string VentanaRenovacionYaDefinida = "Ya existe una ventana de renovación para este programa y periodo.";
    public const string VentanaDeOtroPrograma = "La ventana de renovación no corresponde al programa de la beca.";
    public const string SinVentanaRenovacionDefinida = "Aún no hay una ventana de renovación definida para tu programa.";
    public const string BecaSinTramo = "La beca no tiene un monto aprobado del que partir para la renovación.";

    // RF-26 / HU-26.2: literal de FA-1 y textos propuestos (la HU no los fija).
    public const string SinCumplimientoFavorable = "El becario no tiene una evaluación de cumplimiento favorable.";
    public const string SolicitudRenovacionYaResuelta = "La solicitud de renovación ya fue resuelta.";
    public const string SolicitudRenovacionNoEncontrada = "La solicitud de renovación no existe.";
    public const string BecaNoActivaParaRenovar = "La beca ya no está activa; no se puede renovar.";

    // RF-26 / HU-26.2: cierre de la ventana y excepción (literales de la HU y textos propuestos).
    public const string NoSolicitoRenovacion = "No solicitó la renovación dentro de la ventana";

    /// <summary>Justificación del registro automático cuando la beca Renovada vuelve a Activa (HU-38.2).</summary>
    public static string InicioPeriodoRenovado(string periodo) =>
        $"Inicio del periodo {periodo}: la beca renovada vuelve a estar activa.";
    public const string JustificaLaExcepcion = "Justifica la excepción.";
    public const string TodasSolicitaronRenovacion = "Todas las becas activas del programa solicitaron la renovación.";
    public const string ExcepcionSoloBecaActivaSinSolicitud =
        "Solo una beca activa sin solicitud de renovación admite la excepción.";

    public static string RenovacionRechazadaPara(string periodo)
        => $"Renovación rechazada para {periodo}";

    public static string ExcepcionRenovacionDuplicada(string periodo)
        => $"La beca ya tiene una solicitud o una excepción de renovación para {periodo}.";

    public static string SolicitudRenovacionDuplicada(string periodo)
        => $"Ya solicitaste la renovación para {periodo}.";

    public static string PagoSuperaAprobado(string periodo, decimal montoAprobado)
        => $"Este desembolso supera lo aprobado en la oferta para {periodo} ({FormatearMonto(montoAprobado)}).";

    public static string FormatearMonto(decimal monto)
        => monto.ToString("#,##0.##", CultureInfo.GetCultureInfo("es-ES"));
}
