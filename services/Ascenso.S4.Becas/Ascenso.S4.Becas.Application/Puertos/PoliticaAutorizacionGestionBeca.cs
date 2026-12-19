using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Application.Puertos;

/// <summary>
/// Autorización de la gestión del ciclo de vida de una beca (HU-21.1 FA-7, HU-21.2 FA-4, HU-37.1):
/// solo el coordinador asignado al programa de la beca suspende, reanuda o consulta sus acciones.
/// El becario dueño de la beca puede ver su suspensión vigente (HU-21.1 Escenarios 1 y 6).
/// </summary>
public static class PoliticaAutorizacionGestionBeca
{
    public const string RolCoordinador = "COORDINADOR";
    public const string RolBecario = "BECARIO";
    public const string MensajeAccesoDenegado = "Solo el coordinador del programa de esta beca puede gestionarla.";
    public const string MensajeConsultaDenegada = "No tienes permiso para consultar esta beca.";

    public static void ValidarAutenticado(ActorActual? actor)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }
    }

    public static bool EsCoordinadorDePrograma(ActorActual? actor, Guid programaId) =>
        actor is not null &&
        actor.UsuarioId != Guid.Empty &&
        TieneRol(actor, RolCoordinador) &&
        programaId != Guid.Empty &&
        actor.ProgramasAsignados is { Count: > 0 } asignados &&
        asignados.Contains(programaId);

    public static bool EsBecarioDueno(ActorActual? actor, string? cedulaBecario) =>
        actor is not null &&
        actor.UsuarioId != Guid.Empty &&
        TieneRol(actor, RolBecario) &&
        !string.IsNullOrWhiteSpace(actor.Cedula) &&
        !string.IsNullOrWhiteSpace(cedulaBecario) &&
        string.Equals(actor.Cedula.Trim(), cedulaBecario.Trim(), StringComparison.OrdinalIgnoreCase);

    public static void ExigirCoordinadorDePrograma(ActorActual? actor, Guid programaId)
    {
        ValidarAutenticado(actor);

        if (!EsCoordinadorDePrograma(actor, programaId))
        {
            throw new ExcepcionDeDominio(MensajeAccesoDenegado, "ACCESO_DENEGADO_BECA");
        }
    }

    public static void ExigirCoordinadorOBecarioDueno(ActorActual? actor, Guid programaId, string? cedulaBecario)
    {
        ValidarAutenticado(actor);

        if (!EsCoordinadorDePrograma(actor, programaId) && !EsBecarioDueno(actor, cedulaBecario))
        {
            throw new ExcepcionDeDominio(MensajeConsultaDenegada, "ACCESO_DENEGADO_BECA");
        }
    }

    /// <summary>
    /// Solo el becario titular solicita la pausa de su beca (HU-27.1). A otro becario se le responde como si la beca
    /// no existiera, para no revelar datos ajenos; otro rol recibe acceso denegado.
    /// </summary>
    public static void ExigirBecarioDueno(ActorActual? actor, string? cedulaBecario)
    {
        ValidarAutenticado(actor);

        if (EsBecarioDueno(actor, cedulaBecario))
        {
            return;
        }

        if (TieneRol(actor!, RolBecario))
        {
            throw new ExcepcionDeDominio("La beca no existe.", "BECA_NO_ENCONTRADA");
        }

        throw new ExcepcionDeDominio(MensajeSoloTitularSolicitaPausa, "ACCESO_DENEGADO_BECA");
    }

    /// <summary>Programas que coordina el actor, para los listados de pausas (HU-27.1 paso 6, HU-27.2 FA-3/FA-4).</summary>
    public static IReadOnlyCollection<Guid> ExigirProgramasCoordinados(ActorActual? actor)
    {
        ValidarAutenticado(actor);

        if (!TieneRol(actor!, RolCoordinador) || actor!.ProgramasAsignados is not { Count: > 0 } asignados)
        {
            throw new ExcepcionDeDominio(MensajeAccesoDenegado, "ACCESO_DENEGADO_BECA");
        }

        return asignados;
    }

    public const string MensajeSoloTitularSolicitaPausa = "Solo el becario titular puede solicitar la pausa de su beca.";

    private static bool TieneRol(ActorActual actor, string rol) =>
        string.Equals((actor.Rol ?? string.Empty).Trim(), rol, StringComparison.OrdinalIgnoreCase);
}
