using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Autorización del calendario de desembolsos (HU-19.1 FA-7, FA-9, RF-37):
/// solo el rol FINANZAS define o edita (alcance global o acotado a <see cref="ActorActual.ProgramasAsignados"/> si se informan);
/// consultan FINANZAS, el becario titular (exclusivamente su calendario) y el coordinador asignado al programa.
/// </summary>
public static class PoliticaAutorizacionCalendarioDesembolsos
{
    public const string RolFinanzas = "FINANZAS";

    public static bool EsFinanzasAutorizado(ActorActual? actor, Guid programaId) =>
        actor is not null &&
        actor.UsuarioId != Guid.Empty &&
        TieneRol(actor, RolFinanzas) &&
        programaId != Guid.Empty &&
        (actor.ProgramasAsignados is null ||
         actor.ProgramasAsignados.Count == 0 ||
         actor.ProgramasAsignados.Contains(programaId));

    public static bool EsBecarioTitular(ActorActual? actor, Guid postulanteId, string? cedulaBecario) =>
        actor is not null &&
        actor.UsuarioId != Guid.Empty &&
        (TieneRol(actor, PoliticaAutorizacionGestionBeca.RolBecario) || TieneRol(actor, "POSTULANTE")) &&
        (actor.UsuarioId == postulanteId ||
         (!string.IsNullOrWhiteSpace(actor.Cedula) &&
          !string.IsNullOrWhiteSpace(cedulaBecario) &&
          string.Equals(actor.Cedula.Trim(), cedulaBecario.Trim(), StringComparison.OrdinalIgnoreCase)));

    public static void ExigirFinanzasParaEditar(ActorActual? actor, Guid programaId)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(actor);

        if (!EsFinanzasAutorizado(actor, programaId))
        {
            throw new ExcepcionDeDominio(MensajesBeca.AccesoDenegadoCalendario, "ACCESO_DENEGADO_CALENDARIO");
        }
    }

    public static void ExigirAutorizadoParaConsultar(
        ActorActual? actor,
        Guid programaId,
        Guid postulanteId,
        string? cedulaBecario)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(actor);

        if (!EsFinanzasAutorizado(actor, programaId) &&
            !EsBecarioTitular(actor, postulanteId, cedulaBecario) &&
            !PoliticaAutorizacionGestionBeca.EsCoordinadorDePrograma(actor, programaId))
        {
            throw new ExcepcionDeDominio(MensajesBeca.AccesoDenegadoCalendario, "ACCESO_DENEGADO_CALENDARIO");
        }
    }

    /// <summary>
    /// Alcance de Finanzas en las bandejas (mostrar-desembolsos-pagos D2): <c>null</c> es alcance global (sin programas
    /// asignados) y, si los hay, solo esos programas. Pedir un programa fuera del alcance, o no ser Finanzas, es 403.
    /// </summary>
    public static IReadOnlyCollection<Guid>? ExigirAlcanceFinanzas(ActorActual? actor, Guid? programaId)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(actor);

        if (!TieneRol(actor!, RolFinanzas))
        {
            throw new ExcepcionDeDominio(MensajesBeca.AccesoDenegadoCalendario, "ACCESO_DENEGADO_CALENDARIO");
        }

        var programas = actor!.ProgramasAsignados is { Count: > 0 } asignados ? asignados : null;

        if (programas is not null && programaId is { } id && id != Guid.Empty && !programas.Contains(id))
        {
            throw new ExcepcionDeDominio(MensajesBeca.AccesoDenegadoCalendario, "ACCESO_DENEGADO_CALENDARIO");
        }

        return programas;
    }

    private static bool TieneRol(ActorActual actor, string rol) =>
        string.Equals((actor.Rol ?? string.Empty).Trim(), rol, StringComparison.OrdinalIgnoreCase);
}
