using System.Globalization;

namespace Ascenso.S4.Becas.Domain.Agregados;

/// <summary>
/// Mensajes literales de negocio para emisión, consulta, aceptación, rechazo y expiración de ofertas (HU-15.1, HU-15.2, HU-16.1, HU-16.2).
/// </summary>
public static class MensajesOferta
{
    public const string OfertaNoDisponible = "Esta oferta ya no está disponible.";
    public const string OfertaYaAceptada = "Esta oferta ya fue aceptada.";
    public const string OfertaYaRechazada = "Esta oferta ya fue rechazada.";
    public const string AccesoDenegado = "Solo el titular de la oferta puede responderla.";
    public const string AccesoDenegadoConsulta = "No tienes permiso para consultar esta oferta.";
    public const string DobleBeneficioProgramaCompleto = "Ya tienes una beca activa de otro programa marcado como completo.";
    public const string DobleBeneficioTopeMatricula = "La suma de tus becas en este periodo superaría el costo de matrícula vigente.";

    // RF-15 (HU-15.1 y HU-15.2)
    public const string ProgramaSinCondiciones = "El programa no tiene condiciones de permanencia definidas.";
    public const string CartaNoGuardada = "No se pudo guardar la carta de otorgamiento. Intenta de nuevo.";
    public const string ProgramaNoAsignado = "No tienes permiso para gestionar este programa.";
    public const string OfertaDuplicadaPendiente = "Esta postulación ya tiene una oferta pendiente.";
    public const string MotivoOfertaExpirada = "oferta expirada";

    public static string PostulacionNoAdmitida(string estadoActual) =>
        $"La postulación no admite oferta porque su estado actual es {estadoActual}.";

    public static string OfertaExpiradaAceptar(DateOnly fechaLimite) =>
        $"Esta oferta expiró el {fechaLimite.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}. No se puede aceptar.";

    public static string OfertaExpiradaRechazar(DateOnly fechaLimite) =>
        $"Esta oferta expiró el {fechaLimite.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.";

    public static string OfertaExpiradaConsulta(DateOnly fechaLimite) =>
        $"Esta oferta expiró el {fechaLimite.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.";
}
