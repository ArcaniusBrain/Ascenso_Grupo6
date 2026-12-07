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

    // RF-17 / HU-17.2: compromiso del becario.
    public const string ProgramaNoExigeCompromiso = "Este programa no exige firmar un compromiso para activar la beca.";
    public const string CompromisoYaFirmado = "El compromiso de esta beca ya fue firmado.";
    public static string CompromisoBecaNoOtorgada(EstadoBeca estado)
        => $"Solo se puede firmar el compromiso cuando la beca está en estado otorgada (estado actual: {estado}).";
    public const string SoloTitularFirmaCompromiso = "Solo el becario titular puede firmar el compromiso de su beca.";
    public const string CompromisoPendienteDesembolso = "No se pueden ejecutar desembolsos mientras la firma del compromiso siga pendiente.";
    public const string CompromisoCondicionesNoDefinidas = "El programa exige compromiso, pero aún no tiene condiciones configuradas.";
}
