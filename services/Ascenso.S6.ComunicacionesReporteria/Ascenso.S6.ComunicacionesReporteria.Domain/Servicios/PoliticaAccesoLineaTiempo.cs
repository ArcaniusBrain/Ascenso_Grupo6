using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;

public enum TipoAlcanceLineaTiempo
{
    /// <summary>El becario ve solo sus propias becas.</summary>
    BECAS_PROPIAS = 1,

    /// <summary>El coordinador ve solo las becas de los programas que tiene asignados.</summary>
    PROGRAMAS_ASIGNADOS = 2
}

/// <summary>
/// Alcance de datos autorizado para consultar la línea de tiempo. Se traduce a un filtro de la consulta,
/// nunca a un filtro posterior en memoria (ADR-11; Anexo A HU-28.1 «autorización»).
/// </summary>
public sealed record AlcanceLineaTiempo(
    TipoAlcanceLineaTiempo Tipo,
    Guid UsuarioId,
    IReadOnlySet<Guid> ProgramasAsignados)
{
    public AudienciaLineaTiempo Audiencia =>
        Tipo == TipoAlcanceLineaTiempo.BECAS_PROPIAS ? AudienciaLineaTiempo.BECARIO : AudienciaLineaTiempo.INTERNA;
}

/// <summary>
/// Política de acceso a la línea de tiempo de una beca (HU-28.1; decisión 6 de consultar-linea-tiempo-beca).
/// BECARIO: sus becas. COORDINADOR: becas de sus programas. Cualquier otro rol queda denegado
/// de forma provisional (Anexo B HU-28.1 #2, aceptado provisionalmente por el usuario el 17-dic-2026).
/// </summary>
public static class PoliticaAccesoLineaTiempo
{
    public const string CodigoAccesoDenegado = "ACCESO_DENEGADO_LINEA_TIEMPO";
    public const string CodigoNoEncontrada = "LINEA_TIEMPO_NO_ENCONTRADA";
    public const string MensajeNoEncontrada = "La beca no existe o no tienes acceso a su línea de tiempo.";
    public const string MensajeEventoNoEncontrado = "El evento no existe o no tienes acceso a él.";
    public const string MensajeAccesoDenegado = "No tienes permiso para consultar la línea de tiempo de becas.";

    public static AlcanceLineaTiempo ResolverAlcance(
        Guid usuarioId,
        string? rol,
        IReadOnlyCollection<Guid>? programasAsignados)
    {
        if (usuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        var rolNormalizado = (rol ?? string.Empty).Trim();

        if (string.Equals(rolNormalizado, "BECARIO", StringComparison.OrdinalIgnoreCase))
        {
            return new AlcanceLineaTiempo(TipoAlcanceLineaTiempo.BECAS_PROPIAS, usuarioId, new HashSet<Guid>());
        }

        if (string.Equals(rolNormalizado, "COORDINADOR", StringComparison.OrdinalIgnoreCase))
        {
            var programas = (programasAsignados ?? Array.Empty<Guid>())
                .Where(p => p != Guid.Empty)
                .ToHashSet();
            return new AlcanceLineaTiempo(TipoAlcanceLineaTiempo.PROGRAMAS_ASIGNADOS, usuarioId, programas);
        }

        throw new ExcepcionDeDominio(MensajeAccesoDenegado, CodigoAccesoDenegado);
    }

    /// <summary>
    /// Regla de visibilidad de una beca para un alcance. Una cabecera incompleta no es visible (fail closed).
    /// Los adaptadores de consulta aplican esta misma regla como filtro de datos.
    /// </summary>
    public static bool PuedeVer(AlcanceLineaTiempo alcance, CabeceraLineaTiempoBeca cabecera)
    {
        ArgumentNullException.ThrowIfNull(alcance);
        ArgumentNullException.ThrowIfNull(cabecera);

        return alcance.Tipo switch
        {
            TipoAlcanceLineaTiempo.BECAS_PROPIAS =>
                cabecera.PropietarioUsuarioId is { } titular && titular == alcance.UsuarioId,
            TipoAlcanceLineaTiempo.PROGRAMAS_ASIGNADOS =>
                cabecera.ProgramaId is { } programa && alcance.ProgramasAsignados.Contains(programa),
            _ => false
        };
    }
}
