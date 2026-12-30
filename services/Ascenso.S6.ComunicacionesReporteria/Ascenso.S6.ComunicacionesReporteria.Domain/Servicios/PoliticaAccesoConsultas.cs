using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;

/// <summary>
/// Política de autorización y elegibilidad para el módulo de consultas en S6
/// (RF-32 · HU-32.1 Escenarios 3 y 4; HU-32.2 Escenarios 5 y 6).
/// </summary>
public static class PoliticaAccesoConsultas
{
    public const string CodigoAccesoDenegado = "ACCESO_DENEGADO_CONSULTAS";
    public const string MensajeAccesoDenegadoPrograma = "No tienes permiso para gestionar este programa.";

    public const string CodigoSinPostulacionNiBeca = "SIN_POSTULACION_NI_BECA";
    public const string MensajeSinPostulacionNiBeca = "Para enviar una consulta necesitas tener una postulación o una beca.";

    public static bool EsCoordinador(string? rol) =>
        string.Equals((rol ?? string.Empty).Trim(), "COORDINADOR", StringComparison.OrdinalIgnoreCase);

    public static bool EsPostulanteOBecario(string? rol)
    {
        var rolNormalizado = (rol ?? string.Empty).Trim();
        return string.Equals(rolNormalizado, "POSTULANTE", StringComparison.OrdinalIgnoreCase)
               || string.Equals(rolNormalizado, "BECARIO", StringComparison.OrdinalIgnoreCase);
    }

    public static void ExigirAutenticado(Guid usuarioId)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }
    }

    public static void ExigirElegibilidadParaCrear(
        Guid usuarioId,
        string? rol,
        int cantidadReferenciasPropias)
    {
        ExigirAutenticado(usuarioId);

        if (!EsPostulanteOBecario(rol))
        {
            throw new ExcepcionDeDominio(
                "Solo un postulante o becario puede iniciar una consulta.",
                CodigoAccesoDenegado);
        }

        if (cantidadReferenciasPropias <= 0)
        {
            throw new ExcepcionDeDominio(MensajeSinPostulacionNiBeca, CodigoSinPostulacionNiBeca);
        }
    }

    public static void ExigirReferenciaPropia(Guid usuarioId, Guid titularReferenciaId)
    {
        ExigirAutenticado(usuarioId);

        if (titularReferenciaId != usuarioId)
        {
            throw new ExcepcionDeDominio(
                "No tienes permiso para asociar una postulación o beca que pertenece a otra persona.",
                CodigoAccesoDenegado);
        }
    }

    public static void ExigirTitularOCoordinadorDePrograma(
        Guid usuarioId,
        string? rol,
        IReadOnlyCollection<Guid>? programasAsignados,
        Consulta consulta)
    {
        ExigirAutenticado(usuarioId);

        if (EsCoordinador(rol))
        {
            var tienePrograma = programasAsignados is not null && programasAsignados.Contains(consulta.ProgramaId);
            if (!tienePrograma)
            {
                throw new ExcepcionDeDominio(MensajeAccesoDenegadoPrograma, CodigoAccesoDenegado);
            }

            return;
        }

        if (EsPostulanteOBecario(rol))
        {
            if (consulta.AutorUsuarioId != usuarioId)
            {
                throw new ExcepcionDeDominio(
                    "No tienes permiso para acceder a esta consulta.",
                    CodigoAccesoDenegado);
            }

            return;
        }

        throw new ExcepcionDeDominio(MensajeAccesoDenegadoPrograma, CodigoAccesoDenegado);
    }

    public static void ExigirCoordinadorDePrograma(
        Guid usuarioId,
        string? rol,
        IReadOnlyCollection<Guid>? programasAsignados,
        Guid programaId)
    {
        ExigirAutenticado(usuarioId);

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el programa a gestionar.", "PROGRAMA_INVALIDO");
        }

        var tienePrograma = programasAsignados is not null && programasAsignados.Contains(programaId);
        if (!EsCoordinador(rol) || !tienePrograma)
        {
            throw new ExcepcionDeDominio(MensajeAccesoDenegadoPrograma, CodigoAccesoDenegado);
        }
    }
}
