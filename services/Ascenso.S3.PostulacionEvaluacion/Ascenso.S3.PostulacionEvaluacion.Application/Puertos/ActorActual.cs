using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Contexto del actor autenticado resuelto en el borde HTTP de S3 (claims JWT o cabeceras X-Actor-*).
/// </summary>
public sealed record ActorActual(
    Guid UsuarioId,
    string Rol,
    IReadOnlyCollection<Guid>? ProgramasAsignados = null);

/// <summary>
/// Política de autorización de ciclos de postulación (HU-02.1 Escenarios 9 y 11, HU-02.2 Escenario 7, HU-37.1).
/// Solo un usuario con rol COORDINADOR asignado explícitamente al programa puede crear, configurar,
/// publicar o consultar borradores de ciclos de ese programa.
/// </summary>
public static class PoliticaAutorizacionCiclos
{
    public const string RolCoordinador = "COORDINADOR";

    public static void ValidarAutenticado(ActorActual? actor)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio(
                "Se requiere un usuario autenticado.",
                "NO_AUTENTICADO");
        }
    }

    public static bool EsCoordinador(ActorActual? actor)
        => actor is not null
           && actor.UsuarioId != Guid.Empty
           && string.Equals((actor.Rol ?? string.Empty).Trim(), RolCoordinador, StringComparison.OrdinalIgnoreCase);

    public static bool EsCoordinadorDePrograma(ActorActual? actor, Guid programaId)
        => EsCoordinador(actor)
           && programaId != Guid.Empty
           && actor!.ProgramasAsignados is { Count: > 0 } asignados
           && asignados.Contains(programaId);

    public static void ExigirCoordinador(ActorActual? actor)
    {
        ValidarAutenticado(actor);

        if (!EsCoordinador(actor))
        {
            throw new ExcepcionDeDominio(
                "Solo un coordinador asignado al programa puede configurar o publicar ciclos de postulación.",
                "ACCESO_DENEGADO_CICLOS");
        }
    }

    public static void ExigirCoordinadorDePrograma(ActorActual? actor, Guid programaId)
    {
        ExigirCoordinador(actor);

        if (!EsCoordinadorDePrograma(actor, programaId))
        {
            throw new ExcepcionDeDominio(
                "No tienes permisos para gestionar ciclos del programa indicado.",
                "ACCESO_DENEGADO_CICLOS");
        }
    }
}
