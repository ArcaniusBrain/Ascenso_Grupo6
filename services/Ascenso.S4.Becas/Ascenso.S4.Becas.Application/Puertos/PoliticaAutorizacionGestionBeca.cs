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
    public const string RolPostulante = "POSTULANTE";
    public const string RolDireccion = "DIRECCION";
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

    /// <summary>
    /// Titular de la beca por su cédula (design §14): se admite el rol BECARIO y también POSTULANTE, porque S1 todavía
    /// no cambia el rol de la persona al aceptar la oferta (acuerdo pendiente con S1).
    /// </summary>
    public static bool EsTitularPorCedula(ActorActual? actor, string? cedulaTitular) =>
        actor is not null &&
        actor.UsuarioId != Guid.Empty &&
        (TieneRol(actor, RolBecario) || TieneRol(actor, RolPostulante)) &&
        !string.IsNullOrWhiteSpace(actor.Cedula) &&
        !string.IsNullOrWhiteSpace(cedulaTitular) &&
        string.Equals(actor.Cedula.Trim(), cedulaTitular.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Resumen de la beca (HU-17.2, HU-18.1, HU-21.1; design §5): lo consultan su titular, el coordinador de su programa,
    /// Dirección y Finanzas (global o acotado a sus programas, como en el calendario). Para cualquier otra persona la
    /// beca se trata como inexistente, con el mismo mensaje, para no revelar que existe.
    /// </summary>
    public static void ExigirAccesoResumen(ActorActual? actor, Guid programaId, string? cedulaTitular)
    {
        ValidarAutenticado(actor);

        var autorizado =
            EsTitularPorCedula(actor, cedulaTitular) ||
            EsCoordinadorDePrograma(actor, programaId) ||
            TieneRol(actor!, RolDireccion) ||
            PoliticaAutorizacionCalendarioDesembolsos.EsFinanzasAutorizado(actor, programaId);

        if (!autorizado)
        {
            throw new ExcepcionDeDominio(MensajeBecaInexistente, "BECA_NO_ENCONTRADA");
        }
    }

    public const string MensajeBecaInexistente = "La beca no existe.";

    public const string MensajeSoloTitularSolicitaPausa = "Solo el becario titular puede solicitar la pausa de su beca.";

    private static bool TieneRol(ActorActual actor, string rol) =>
        string.Equals((actor.Rol ?? string.Empty).Trim(), rol, StringComparison.OrdinalIgnoreCase);
}
