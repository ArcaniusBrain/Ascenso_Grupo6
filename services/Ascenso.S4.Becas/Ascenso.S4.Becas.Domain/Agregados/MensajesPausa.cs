namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Mensajes literales de la pausa de la beca (RF-27: HU-27.1, HU-27.2) y los acordados por el usuario el 17-dic-2026
/// donde la HU no fija texto (design.md, decisiones D-3, D-5 y D-7). Clase propia para no chocar con
/// <see cref="MensajesBeca"/>, que comparten otros RF de S4.
/// </summary>
public static class MensajesPausa
{
    // HU-27.1
    public const string MotivoObligatorio = "Selecciona el motivo de la pausa.";
    public const string SoloBecaActiva = "Solo puedes pedir una pausa con una beca activa.";
    public const string JustificacionObligatoria = "Justifica la decisión sobre la pausa.";

    public static string SuperaDuracionMaxima(int maximaMeses) =>
        $"La pausa no puede superar la duración máxima del programa ({maximaMeses} meses).";

    // HU-27.2
    public const string VerificacionObligatoria = "Debes verificar el estatus académico antes de reactivar.";

    // Decisiones D-3, D-5 y D-7 (aceptadas el 17-dic-2026).
    public const string DuracionMinima = "La duración de la pausa debe ser de al menos 1 mes.";
    public const string DuracionMaximaNoDisponible =
        "No se pudo verificar la duración máxima de pausa del programa. Intenta más tarde.";
    public const string BecaYaNoActiva = "La beca ya no está activa. No se puede aplicar la pausa.";

    // Técnicos (no son escenarios de la HU).
    public const string SolicitudNoEncontrada = "La solicitud de pausa no existe.";
    public const string SolicitudYaResuelta = "La solicitud de pausa ya fue resuelta.";
    public const string BecaNoEnPausa = "La beca no está en pausa.";
    public const string DecisionInvalida = "Indica si apruebas o rechazas la solicitud de pausa.";
}
