using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S2.CatalogoFondos.Application.Puertos;

/// <summary>
/// Política de autorización para programas de becas (HU-11.1 E7, HU-11.2, C17).
/// Dirección actúa globalmente; Coordinador crea y gestiona sus programas asignados.
/// </summary>
public static class PoliticaAutorizacionProgramas
{
    public static void ExigirCreacion(ActorSolicitudCatalogo actor)
    {
        ValidarAutenticado(actor);

        var rol = (actor.Rol ?? string.Empty).Trim();
        if (!string.Equals(rol, "DIRECCION", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(rol, "COORDINADOR", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(
                "No tienes permiso para crear o configurar programas de becas.",
                "ACCESO_DENEGADO_PROGRAMAS");
        }
    }

    public static void ExigirGestionPrograma(ActorSolicitudCatalogo actor, Guid programaId)
    {
        ExigirCreacion(actor);

        if (string.Equals(actor.Rol.Trim(), "DIRECCION", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Si el token/cabecera especifica los programas asignados del coordinador, restringir a su alcance (C17).
        if (actor.ProgramasAsignados is { Count: > 0 } asignados && !asignados.Contains(programaId))
        {
            throw new ExcepcionDeDominio(
                "Solo puedes configurar los programas de becas que coordinas.",
                "ACCESO_DENEGADO_PROGRAMAS");
        }
    }

    /// <summary>
    /// Autorización para configurar el compromiso de un programa (RF-17, HU-17.1 FA-3 y FA-4).
    /// Niega el acceso a roles sin permiso (p. ej. FINANZAS, EVALUADOR, BECARIO) y responde el mensaje literal
    /// de HU-17.1 Escenario 6 cuando un coordinador intenta gestionar un programa que no coordina.
    /// </summary>
    public static void ExigirGestionCompromiso(ActorSolicitudCatalogo actor, Guid programaId)
    {
        ValidarAutenticado(actor);

        var rol = (actor.Rol ?? string.Empty).Trim();
        if (string.Equals(rol, "DIRECCION", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!string.Equals(rol, "COORDINADOR", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(
                "No tienes permiso para configurar el compromiso de este programa.",
                "ACCESO_DENEGADO_PROGRAMAS");
        }

        if (actor.ProgramasAsignados is not null && !actor.ProgramasAsignados.Contains(programaId))
        {
            throw new ExcepcionDeDominio(
                "No tienes permiso para gestionar este programa.",
                "ACCESO_DENEGADO_PROGRAMAS");
        }
    }

    /// <summary>
    /// Autorización para ver y definir la política de consecuencias (RF-25, HU-25.1 FA-4, E7; C17). Aplica a la
    /// lectura y a la escritura. Dirección tiene alcance global; el coordinador, solo sus programas asignados
    /// (fail closed: sin lista de programas no accede).
    /// </summary>
    public static void ExigirGestionPoliticaConsecuencias(ActorSolicitudCatalogo actor, Guid programaId)
    {
        ValidarAutenticado(actor);

        var rol = (actor.Rol ?? string.Empty).Trim();
        if (string.Equals(rol, "DIRECCION", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!string.Equals(rol, "COORDINADOR", StringComparison.OrdinalIgnoreCase)
            || actor.ProgramasAsignados is null
            || !actor.ProgramasAsignados.Contains(programaId))
        {
            throw new ExcepcionDeDominio(
                "No tienes permiso para gestionar este programa.",
                "ACCESO_DENEGADO_PROGRAMAS");
        }
    }

    /// <summary>
    /// Autorización para configurar la rúbrica de evaluación de un programa (RF-07, HU-07.1 E5 y E7; C17).
    /// Dirección tiene alcance global; el coordinador, solo sus programas asignados. Otros roles reciben
    /// el mensaje literal de HU-07.1 E5.
    /// </summary>
    public static void ExigirGestionRubrica(ActorSolicitudCatalogo actor, Guid programaId)
    {
        ValidarAutenticado(actor);

        var rol = (actor.Rol ?? string.Empty).Trim();
        if (string.Equals(rol, "DIRECCION", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!string.Equals(rol, "COORDINADOR", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(
                "Tu rol no permite modificar rúbricas de evaluación.",
                "ACCESO_DENEGADO_RUBRICA");
        }

        if (actor.ProgramasAsignados is null || !actor.ProgramasAsignados.Contains(programaId))
        {
            throw new ExcepcionDeDominio(
                "No tienes permiso para gestionar este programa.",
                "ACCESO_DENEGADO_PROGRAMAS");
        }
    }

    public static void ExigirLectura(ActorSolicitudCatalogo actor) => ValidarAutenticado(actor);

    private static void ValidarAutenticado(ActorSolicitudCatalogo actor)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "Se requiere un usuario autenticado.",
                "NO_AUTENTICADO");
        }
    }
}

public sealed record DonanteRegistradoInfo(Guid Id, string Nombre);

public sealed record AportesDonanteEnPrograma(
    Guid DonanteId,
    string NombreDonante,
    decimal TotalAportado,
    string Moneda,
    int CantidadAportes);

/// <summary>
/// Puerto de Application para consultar donantes registrados y la suma de sus aportes al programa (HU-11.2, S8).
/// Se conectará directamente con el agregado Donante/Aporte en RF-13 dentro del mismo schema s2_catalogo_fondos.
/// </summary>
public interface IConsultorDonantesYAportes
{
    Task<bool> ExistenDonantesRegistradosAsync(CancellationToken ct = default);
    Task<DonanteRegistradoInfo?> ObtenerDonanteAsync(Guid donanteId, CancellationToken ct = default);
    Task<IReadOnlyDictionary<Guid, AportesDonanteEnPrograma>> ObtenerAportesPorProgramaAsync(
        Guid programaId,
        CancellationToken ct = default);
}
