using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S5.SeguimientoAcademico.Application.Puertos;

/// <summary>
/// Autorización de S5 (HU-24.1 E4, HU-24.2 E3, HU-37.1; design.md §6). Una beca ajena se trata como inexistente
/// para no revelar que existe. El enlace sin universidad en su identidad queda bloqueado (fail closed).
/// </summary>
public static class PoliticaAutorizacionSeguimiento
{
    public const string RolCoordinador = "COORDINADOR";
    public const string RolBecario = "BECARIO";
    public const string RolEnlaceUniversidad = "ENLACE_UNIVERSIDAD";

    public const string MensajeProgramaNoAsignado = "Solo el coordinador del programa puede gestionar sus reportes académicos.";
    public const string MensajeEnlaceSinUniversidad = "Tu cuenta de enlace no tiene una universidad aliada asignada.";
    public const string MensajeRolNoPermitido = "Tu rol no permite esta operación.";

    public static void ValidarAutenticado(ActorActual? actor)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty || string.IsNullOrWhiteSpace(actor.Rol))
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }
    }

    public static bool TieneRol(ActorActual? actor, string rol) =>
        actor is not null && string.Equals(actor.Rol?.Trim(), rol, StringComparison.OrdinalIgnoreCase);

    public static bool EsCoordinadorDePrograma(ActorActual? actor, Guid programaId) =>
        TieneRol(actor, RolCoordinador) &&
        programaId != Guid.Empty &&
        actor!.ProgramasAsignados is { Count: > 0 } asignados &&
        asignados.Contains(programaId);

    public static bool EsBecarioDueno(ActorActual? actor, ReferenciaBeca beca) =>
        TieneRol(actor, RolBecario) && actor!.UsuarioId == beca.PropietarioUsuarioId;

    public static bool EsEnlaceDeLaUniversidad(ActorActual? actor, ReferenciaBeca beca) =>
        TieneRol(actor, RolEnlaceUniversidad) &&
        actor!.UniversidadId is { } universidad && universidad != Guid.Empty &&
        beca.UniversidadId == universidad;

    public static void ExigirCoordinadorDePrograma(ActorActual? actor, Guid programaId)
    {
        ValidarAutenticado(actor);
        if (!EsCoordinadorDePrograma(actor, programaId))
        {
            throw new ExcepcionDeDominio(MensajeProgramaNoAsignado, "PROGRAMA_NO_ASIGNADO");
        }
    }

    public static void ExigirRol(ActorActual? actor, string rol)
    {
        ValidarAutenticado(actor);
        if (!TieneRol(actor, rol))
        {
            throw new ExcepcionDeDominio(MensajeRolNoPermitido, "ROL_NO_PERMITIDO");
        }
    }

    /// <summary>Universidad del enlace autenticado; sin ella se bloquea (fail closed).</summary>
    public static Guid ExigirUniversidadDelEnlace(ActorActual? actor)
    {
        ExigirRol(actor, RolEnlaceUniversidad);
        if (actor!.UniversidadId is not { } universidad || universidad == Guid.Empty)
        {
            throw new ExcepcionDeDominio(MensajeEnlaceSinUniversidad, "ENLACE_SIN_UNIVERSIDAD");
        }

        return universidad;
    }

    /// <summary>
    /// Decide el origen del reporte según el rol (design.md §12): el becario dueño entrega como BECARIO y el enlace
    /// de la universidad de la beca, como ENLACE_UNIVERSIDAD. Cualquier otro caso ve la beca como inexistente.
    /// </summary>
    public static OrigenReporte ResolverOrigenRegistro(ActorActual? actor, ReferenciaBeca beca)
    {
        ValidarAutenticado(actor);

        if (TieneRol(actor, RolEnlaceUniversidad))
        {
            ExigirUniversidadDelEnlace(actor);
        }

        if (EsBecarioDueno(actor, beca))
        {
            return OrigenReporte.BECARIO;
        }

        if (EsEnlaceDeLaUniversidad(actor, beca))
        {
            return OrigenReporte.ENLACE_UNIVERSIDAD;
        }

        throw BecaNoEncontrada();
    }

    /// <summary>Consulta de reportes de una beca: becario dueño, enlace de su universidad o coordinador del programa.</summary>
    public static void ExigirLecturaDeBeca(ActorActual? actor, ReferenciaBeca beca)
    {
        ValidarAutenticado(actor);
        if (!EsBecarioDueno(actor, beca) && !EsEnlaceDeLaUniversidad(actor, beca) && !EsCoordinadorDePrograma(actor, beca.ProgramaId))
        {
            throw BecaNoEncontrada();
        }
    }

    public static ExcepcionDeDominio BecaNoEncontrada() =>
        new(MensajesSeguimiento.BecaNoEncontrada, "BECA_NO_ENCONTRADA");
}
