namespace Ascenso.S4.Becas.Domain.Becas;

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

    // Propuestos (la HU describe la conducta, pero no fija el texto).
    public const string AccionRequeridaObligatoria = "Indica lo que el becario debe resolver para reanudar.";
    public const string BecaYaSuspendida = "La beca ya está suspendida. Puedes reanudarla o revocarla.";
    public const string SoloBecaActivaSeSuspende = "Solo se puede suspender una beca activa.";
    public const string BecaEnPausa = "Esta beca está en pausa. Usa la reactivación tras pausa.";
    public const string BecaConcluidaNoSeReactiva = "Una beca concluida no se reactiva.";
    public const string BecaRevocadaNoSeReactiva = "Una beca revocada no se reactiva.";
    public const string BecaYaNoSuspendida = "La beca ya no está suspendida.";
    public const string BecaNoSuspendida = "La beca no está suspendida.";
}
