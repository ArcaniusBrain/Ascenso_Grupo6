using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;

/// <summary>Resultado confirmado de aceptar o rechazar una oferta (<c>OperacionConfirmada</c> en contracts/openapi.yaml).</summary>
public sealed record ResultadoOperacionOferta(
    Guid Id,
    string Estado,
    Guid CorrelationId,
    int Version,
    Guid? BecaId = null,
    string? EstadoBeca = null,
    string? SiguientePaso = null);

/// <summary>Respuesta de emisión de oferta (<c>OfertaEmitidaRespuesta</c> en contracts/openapi.yaml).</summary>
public sealed record ResultadoEmisionOferta(
    Guid OfertaId,
    Guid ReservaId,
    string Estado);

/// <summary>Condiciones de permanencia expuestas en el detalle de la oferta.</summary>
public sealed record CondicionesOfertaDto(
    decimal PromedioMinimo,
    int HorasServicio,
    string ReportesExigidos);

/// <summary>Detalle completo de una oferta para consulta del titular o coordinador (HU-15.1 Escenarios 5 y 6).</summary>
public sealed record DetalleOfertaDto(
    Guid OfertaId,
    Guid PostulacionId,
    Guid PostulanteId,
    Guid ProgramaId,
    string? NombrePrograma,
    Guid UniversidadId,
    Guid CicloId,
    Guid ReservaId,
    string CodigoPeriodo,
    decimal MontoPorPeriodo,
    decimal MontoTotal,
    string Moneda,
    int DuracionPeriodos,
    bool ExigeCompromiso,
    CondicionesOfertaDto Condiciones,
    DateOnly FechaLimite,
    string? CartaReferencia,
    string Estado,
    bool EstaExpirada,
    bool PuedeResponder,
    string? MensajeEstado,
    int Version);

/// <summary>
/// Oferta del titular en «Mis ofertas» (<c>GET /api/v1/ofertas/mias</c>, HU-15.1 flujo paso 8). El estado es el visible:
/// <c>Expirada</c> si venció a las 23:59 (UTC-4) aunque la tarea de expiración aún no la haya procesado.
/// </summary>
public sealed record OfertaPropiaDto(
    Guid OfertaId,
    Guid ProgramaId,
    string? NombrePrograma,
    string CodigoPeriodo,
    DateOnly FechaLimite,
    string Estado,
    bool PuedeResponder);

/// <summary>Última oferta de una postulación seleccionada (la pendiente o, si no hay, la de fecha límite más reciente).</summary>
public sealed record OfertaDePostulacionDto(
    Guid OfertaId,
    string Estado,
    DateOnly FechaLimite);

/// <summary>
/// Postulación seleccionada de un programa con la situación de su oferta (<c>GET /api/v1/ofertas/candidatas</c>,
/// HU-15.1 flujo paso 1, HU-15.2). Nombre y cédula son null mientras la persona no esté proyectada en S4 (H9).
/// </summary>
public sealed record PostulacionCandidataDto(
    Guid PostulacionId,
    Guid PostulanteId,
    string? NombrePostulante,
    string? Cedula,
    Guid CicloId,
    string CodigoPeriodo,
    string EstadoPostulacion,
    string OrigenSeleccion,
    OfertaDePostulacionDto? Oferta,
    bool PuedeGenerarOferta);

/// <summary>Resumen de ejecución de la tarea de expiración automática de ofertas (HU-15.2).</summary>
public sealed record ResultadoExpiracionOfertas(
    int Expiradas,
    int OmitidasPorConcurrencia,
    int LiberacionesFallidasS2);

/// <summary>Estado autoritativo de vínculo en S4 para conciliación segura S2 -> S4 (ADR-26).</summary>
public sealed record EstadoVinculoReservaDto(
    Guid ReservaId,
    bool ExisteVinculo,
    string TipoVinculo,
    Guid? RecursoId,
    DateTimeOffset ConsultadoEnUtc);

internal static class OfertasComun
{
    public const string ServicioOrigen = "S4";
    public const string MensajeOfertaNoEncontrada = "La oferta no existe.";
    public const string MensajePostulacionNoEncontrada = "La postulación seleccionada no está registrada en becas.";

    /// <summary>Texto de interfaz (no viene de las HU): un rol distinto de postulante o becario pide «Mis ofertas».</summary>
    public const string MensajeAccesoDenegadoListado = "No tienes permiso para consultar estas ofertas.";

    public static async Task<Oferta> CargarOfertaAsync(IOfertaRepository repositorio, Guid ofertaId, CancellationToken ct) =>
        await repositorio.ObtenerPorIdAsync(ofertaId, ct)
        ?? throw new ExcepcionDeDominio(MensajeOfertaNoEncontrada, "OFERTA_NO_ENCONTRADA");

    /// <summary>
    /// Solo el titular de la oferta puede aceptarla o rechazarla; ningún otro postulante, coordinador o administrador
    /// puede responder en su nombre (RF-37, HU-16.1 FA-3/FA-4, HU-16.2 FA-3).
    /// </summary>
    public static void ExigirTitular(ActorActual? actor, Guid postulanteId)
    {
        ValidarAutenticado(actor);

        var esRolTitular = TieneRol(actor!, "POSTULANTE") || TieneRol(actor!, "BECARIO");
        if (!esRolTitular || actor!.UsuarioId != postulanteId)
        {
            throw new ExcepcionDeDominio(MensajesOferta.AccesoDenegado, "ACCESO_DENEGADO_OFERTA");
        }
    }

    /// <summary>
    /// Solo un coordinador responsable del programa puede generar ofertas en él (RF-37, HU-15.1 FA-5 y FA-6).
    /// </summary>
    public static void ExigirCoordinadorDePrograma(ActorActual? actor, Guid programaId)
    {
        ValidarAutenticado(actor);

        if (!TieneRol(actor!, "COORDINADOR"))
        {
            throw new ExcepcionDeDominio(MensajesOferta.ProgramaNoAsignado, "ACCESO_DENEGADO_OFERTA");
        }

        if (programaId == Guid.Empty
            || actor!.ProgramasAsignados is not { Count: > 0 } asignados
            || !asignados.Contains(programaId))
        {
            throw new ExcepcionDeDominio(MensajesOferta.ProgramaNoAsignado, "PROGRAMA_NO_ASIGNADO");
        }
    }

    /// <summary>Permite consultar el detalle únicamente al postulante titular o al coordinador del programa.</summary>
    public static bool PuedeConsultarOferta(ActorActual? actor, Guid postulanteId, Guid programaId)
    {
        ValidarAutenticado(actor);

        if ((TieneRol(actor!, "POSTULANTE") || TieneRol(actor!, "BECARIO")) && actor!.UsuarioId == postulanteId)
        {
            return true;
        }

        return TieneRol(actor!, "COORDINADOR")
            && programaId != Guid.Empty
            && actor!.ProgramasAsignados is { Count: > 0 } asignados
            && asignados.Contains(programaId);
    }

    public static void ValidarAutenticado(ActorActual? actor)
    {
        if (actor is null || actor.UsuarioId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }
    }

    /// <summary>
    /// Estado visible de una oferta: <c>Expirada</c> si sigue pendiente pero ya venció a las 23:59 (UTC-4) del día
    /// límite (la tarea de expiración puede no haberla procesado todavía).
    /// </summary>
    public static string EstadoVisible(Oferta oferta, DateTimeOffset ahoraUtc) =>
        oferta.Estado == EstadoOferta.Pendiente && oferta.EstaExpirada(ahoraUtc)
            ? nameof(EstadoOferta.Expirada)
            : oferta.Estado.ToString();

    public static bool EsTitularDe(ActorActual actor, Guid postulanteId) =>
        actor.UsuarioId == postulanteId && (TieneRol(actor, "POSTULANTE") || TieneRol(actor, "BECARIO"));

    public static bool TieneRol(ActorActual actor, string rol) =>
        string.Equals((actor.Rol ?? string.Empty).Trim(), rol, StringComparison.OrdinalIgnoreCase);

    public static Guid ResolverCorrelationId(Guid? correlationId) =>
        correlationId is { } valor && valor != Guid.Empty ? valor : Guid.NewGuid();
}
