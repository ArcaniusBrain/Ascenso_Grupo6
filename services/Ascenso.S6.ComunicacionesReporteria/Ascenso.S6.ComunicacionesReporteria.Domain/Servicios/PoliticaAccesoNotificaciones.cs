using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;

/// <summary>
/// Política de autorización para configuración de notificaciones, envíos masivos
/// y recordatorios por programa (HU-29.1 FA-4, HU-30.1 FA-3).
/// </summary>
public static class PoliticaAccesoNotificaciones
{
    public const string CodigoAccesoDenegado = "ACCESO_DENEGADO_NOTIFICACIONES";
    public const string MensajeAccesoDenegado = "No tienes permiso para gestionar este programa.";

    public static void ExigirCoordinadorDePrograma(
        Guid usuarioId,
        string? rol,
        IReadOnlyCollection<Guid>? programasAsignados,
        Guid programaId)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        if (programaId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el programa a gestionar.", "PROGRAMA_INVALIDO");
        }

        var rolNormalizado = (rol ?? string.Empty).Trim();
        var esCoordinador = string.Equals(rolNormalizado, "COORDINADOR", StringComparison.OrdinalIgnoreCase);
        var tienePrograma = programasAsignados is not null && programasAsignados.Contains(programaId);

        if (!esCoordinador || !tienePrograma)
        {
            throw new ExcepcionDeDominio(MensajeAccesoDenegado, CodigoAccesoDenegado);
        }
    }
}
