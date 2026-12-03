using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.S4.Becas.Domain.Ofertas;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Application.Ofertas;

/// <summary>Resultado confirmado de aceptar o rechazar una oferta (<c>OperacionConfirmada</c> en contracts/openapi.yaml).</summary>
public sealed record ResultadoOperacionOferta(
    Guid Id,
    string Estado,
    Guid CorrelationId,
    int Version,
    Guid? BecaId = null,
    string? EstadoBeca = null,
    string? SiguientePaso = null);

internal static class OfertasComun
{
    public const string ServicioOrigen = "S4";
    public const string MensajeOfertaNoEncontrada = "La oferta no existe.";

    public static async Task<Oferta> CargarOfertaAsync(IOfertaRepository repositorio, Guid ofertaId, CancellationToken ct) =>
        await repositorio.ObtenerPorIdAsync(ofertaId, ct)
        ?? throw new ExcepcionDeDominio(MensajeOfertaNoEncontrada, "OFERTA_NO_ENCONTRADA");

    /// <summary>
    /// Solo el titular de la oferta puede aceptarla o rechazarla; ningún otro postulante, coordinador o administrador
    /// puede responder en su nombre (RF-37, HU-16.1 FA-3/FA-4, HU-16.2 FA-3).
    /// </summary>
    public static void ExigirTitular(ActorActual? actor, Guid postulanteId)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        var rolNormalizado = (actor.Rol ?? string.Empty).Trim();
        var esRolTitular = string.Equals(rolNormalizado, "POSTULANTE", StringComparison.OrdinalIgnoreCase)
            || string.Equals(rolNormalizado, "BECARIO", StringComparison.OrdinalIgnoreCase);

        if (!esRolTitular || actor.UsuarioId != postulanteId)
        {
            throw new ExcepcionDeDominio(MensajesOferta.AccesoDenegado, "ACCESO_DENEGADO_OFERTA");
        }
    }

    public static Guid ResolverCorrelationId(Guid? correlationId) =>
        correlationId is { } valor && valor != Guid.Empty ? valor : Guid.NewGuid();
}
