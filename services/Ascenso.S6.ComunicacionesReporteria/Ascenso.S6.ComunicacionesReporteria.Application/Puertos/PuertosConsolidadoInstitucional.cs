using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

/// <summary>Estado de una solicitud del reporte consolidado institucional (HU-34.1 FA-2).</summary>
public enum EstadoSolicitudInstitucional
{
    PREPARANDO = 1,
    LISTO = 2,
    FALLIDO = 3
}

/// <summary>Cifras ya calculadas de una solicitud, con el instante de cálculo (consistencia eventual, v1.3 §7.2).</summary>
public sealed record CifrasConsolidado(
    int TotalPostulantes,
    int BecariosActivos,
    IReadOnlyList<MontoPorMoneda>? PresupuestoGestionado,
    IReadOnlyList<MontoPorMoneda>? PresupuestoDesembolsado,
    string? MensajeSinDatos,
    string? MotivoSinDesgloseMonetario,
    DateTimeOffset ActualizadoEnUtc);

/// <summary>
/// Solicitud del reporte consolidado institucional guardada en el lado de lectura (colección
/// <c>consolidado_institucional</c>). No es un agregado transaccional: consultar no es una decisión (design D8).
/// </summary>
public sealed record SolicitudReporteInstitucional(
    Guid Id,
    TipoDesglose TipoDesglose,
    string? ValorDesglose,
    Guid SolicitadoPorUsuarioId,
    EstadoSolicitudInstitucional Estado,
    string? MensajeEstado,
    DateTimeOffset SolicitadoEnUtc,
    DateTimeOffset? CompletadoEnUtc,
    CifrasConsolidado? Cifras);

/// <summary>
/// Lectura de los hechos proyectados por S6 para el consolidado (DDD §18.2). Nunca consulta el schema de otro
/// servicio ni decide reglas de cupo, presupuesto o doble beneficio.
/// </summary>
public interface IProyeccionConsolidadoInstitucional
{
    Task<bool> ExistePeriodoAsync(string codigoPeriodo, CancellationToken ct = default);

    Task<DatosConsolidado> CargarHechosAsync(CriterioDesglose criterio, CancellationToken ct = default);
}

/// <summary>Interfaz de consulta del modelo de lectura <c>consolidado_institucional</c> (DDD §18.2).</summary>
public interface IConsultaInstitucional
{
    Task<SolicitudReporteInstitucional?> ObtenerAsync(Guid solicitudId, CancellationToken ct = default);
}

/// <summary>Escritura de las solicitudes del consolidado en el lado de lectura.</summary>
public interface IRepositorioSolicitudesInstitucionales : IConsultaInstitucional
{
    Task GuardarAsync(SolicitudReporteInstitucional solicitud, CancellationToken ct = default);

    Task<IReadOnlyList<Guid>> ListarPreparandoAsync(CancellationToken ct = default);
}

/// <summary>Cola en segundo plano del consolidado (HU-34.1 E3, E10).</summary>
public interface IColaReportesInstitucionales
{
    ValueTask EncolarAsync(Guid solicitudId, CancellationToken ct = default);
}

/// <summary>Autorización del reporte consolidado: solo Dirección (RF-34, RF-37, HU-37.1).</summary>
public static class PoliticaAutorizacionInstitucional
{
    public const string MensajeAccesoDenegado = "Solo Dirección puede abrir el reporte consolidado institucional.";

    public static void ExigirDireccion(ActorSolicitudComunicaciones actor)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        if (!string.Equals((actor.Rol ?? string.Empty).Trim(), "DIRECCION", StringComparison.OrdinalIgnoreCase))
        {
            throw new ExcepcionDeDominio(MensajeAccesoDenegado, "ACCESO_DENEGADO_REPORTES");
        }
    }
}
