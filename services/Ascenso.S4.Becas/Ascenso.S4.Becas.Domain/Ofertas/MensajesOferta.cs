using System.Globalization;

namespace Ascenso.S4.Becas.Domain.Ofertas;

/// <summary>
/// Mensajes literales de negocio para aceptación y rechazo de ofertas (HU-16.1, HU-16.2).
/// </summary>
public static class MensajesOferta
{
    public const string OfertaNoDisponible = "Esta oferta ya no está disponible.";
    public const string OfertaYaAceptada = "Esta oferta ya fue aceptada.";
    public const string OfertaYaRechazada = "Esta oferta ya fue rechazada.";
    public const string AccesoDenegado = "Solo el titular de la oferta puede responderla.";
    public const string DobleBeneficioProgramaCompleto = "Ya tienes una beca activa de otro programa marcado como completo.";
    public const string DobleBeneficioTopeMatricula = "La suma de tus becas en este periodo superaría el costo de matrícula vigente.";

    public static string OfertaExpiradaAceptar(DateOnly fechaLimite) =>
        $"Esta oferta expiró el {fechaLimite.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}. No se puede aceptar.";

    public static string OfertaExpiradaRechazar(DateOnly fechaLimite) =>
        $"Esta oferta expiró el {fechaLimite.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}.";
}
