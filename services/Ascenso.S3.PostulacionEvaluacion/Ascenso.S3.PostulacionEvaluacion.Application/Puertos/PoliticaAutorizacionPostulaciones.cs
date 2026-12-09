using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S3.PostulacionEvaluacion.Application.Puertos;

/// <summary>
/// Política de autorización para perfil de postulantes, postulaciones, datos socioeconómicos y retiros (HU-01.1, HU-05.1).
/// </summary>
public static class PoliticaAutorizacionPostulaciones
{
    public const string RolPostulante = "POSTULANTE";
    public const string RolEvaluador = "EVALUADOR";
    public const string RolAdminFinanciero = "ADMIN_FINANCIERO";

    public static bool TieneRol(ActorActual? actor, string rol)
        => actor is not null
           && actor.UsuarioId != Guid.Empty
           && string.Equals((actor.Rol ?? string.Empty).Trim(), rol, StringComparison.OrdinalIgnoreCase);

    public static bool EsPostulante(ActorActual? actor) => TieneRol(actor, RolPostulante);

    public static bool EsEvaluador(ActorActual? actor) => TieneRol(actor, RolEvaluador);

    public static bool EsAdminFinanciero(ActorActual? actor) => TieneRol(actor, RolAdminFinanciero);

    public static void ExigirPostulante(ActorActual? actor, string codigoError, string mensaje)
    {
        PoliticaAutorizacionCiclos.ValidarAutenticado(actor);

        if (!EsPostulante(actor))
        {
            throw new ExcepcionDeDominio(mensaje, codigoError);
        }
    }

    public static bool PuedeVerDatosSocioeconomicos(ActorActual actor, Postulacion postulacion)
    {
        if (EsPostulante(actor))
        {
            return postulacion.PostulanteId == actor.UsuarioId;
        }

        if (EsEvaluador(actor))
        {
            return postulacion.TieneEvaluadorAsignado(actor.UsuarioId);
        }

        if (PoliticaAutorizacionCiclos.EsCoordinador(actor))
        {
            return PoliticaAutorizacionCiclos.EsCoordinadorDePrograma(actor, postulacion.ProgramaId);
        }

        return false;
    }
}
