using Ascenso.S4.Becas.Application.Puertos;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Compromiso;

/// <summary>Estado y condiciones del compromiso de una beca (HU-17.2).</summary>
public sealed record EstadoCompromisoBecaDto(
    Guid BecaId,
    Guid PostulanteId,
    Guid ProgramaId,
    string EstadoBeca,
    string EstadoCompromiso,
    bool ExigeCompromiso,
    bool Pendiente,
    bool Firmado,
    string? Condiciones,
    DateTimeOffset? FirmadoEnUtc,
    bool PuedeFirmar,
    int Version);

/// <summary>Confirmación tras firmar electrónicamente el compromiso y activar la beca (HU-17.2).</summary>
public sealed record CompromisoFirmadoDto(
    Guid BecaId,
    string EstadoBeca,
    string Condiciones,
    DateTimeOffset FirmadoEnUtc,
    Guid CorrelationId,
    int Version);

internal static class CompromisoAutorizacion
{
    public static bool EsTitularBecario(ActorActual? actor, Guid postulanteId)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty || postulanteId == Guid.Empty)
        {
            return false;
        }

        var rol = (actor.Rol ?? string.Empty).Trim();
        var esRolTitular = string.Equals(rol, PoliticaAutorizacionGestionBeca.RolBecario, StringComparison.OrdinalIgnoreCase)
            || string.Equals(rol, "POSTULANTE", StringComparison.OrdinalIgnoreCase);

        return esRolTitular && actor.UsuarioId == postulanteId;
    }
}
