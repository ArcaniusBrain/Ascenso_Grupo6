using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;

/// <summary>Ventana de renovación de un programa y periodo (RF-26, HU-26.1).</summary>
public sealed record VentanaRenovacionDto(
    Guid VentanaId,
    Guid ProgramaId,
    string CodigoPeriodo,
    DateOnly Apertura,
    DateOnly Cierre,
    string EstadoVentana,
    DateTimeOffset DefinidaUtc);

/// <summary>Solicitud de renovación de una beca (RF-26, HU-26.1).</summary>
public sealed record SolicitudRenovacionDto(
    Guid SolicitudId,
    Guid BecaId,
    string Estado,
    string CodigoPeriodo,
    decimal MontoComprometido,
    string Moneda,
    bool ExcedeDuracionOriginal,
    DateTimeOffset SolicitadaUtc);

/// <summary>
/// Renovación de una beca vista por su becario o su coordinador (HU-26.1 E3, E9): ventana vigente del programa de la
/// beca y la solicitud de la beca para ese periodo, o el mensaje de ventana inexistente.
/// </summary>
public sealed record RenovacionBecaDto(
    Guid BecaId,
    string EstadoBeca,
    VentanaRenovacionDto? Ventana,
    SolicitudRenovacionDto? Solicitud,
    string? Mensaje);

/// <summary>Una ventana ya definida para el programa y el periodo (HU-26.1 FA-2, E10); lleva la existente.</summary>
public sealed class ExcepcionVentanaYaDefinida(VentanaRenovacionDto existente)
    : ExcepcionDeDominio(MensajesBeca.VentanaRenovacionYaDefinida, "VENTANA_YA_DEFINIDA")
{
    public VentanaRenovacionDto Existente { get; } = existente;
}

internal static class RenovacionesComun
{
    public const string ServicioOrigen = "S4";
    public const string RolBecario = "BECARIO";

    public static string EstadoVentana(VentanaRenovacion ventana, DateTimeOffset ahoraUtc) =>
        ventana.EstaAbierta(ahoraUtc) ? "ABIERTA" : ventana.EstaCerrada(ahoraUtc) ? "CERRADA" : "PROXIMA";

    public static VentanaRenovacionDto ADto(VentanaRenovacion ventana, DateTimeOffset ahoraUtc) =>
        new(
            ventana.Id,
            ventana.ProgramaId,
            ventana.Periodo.Valor,
            ventana.Fechas.Apertura,
            ventana.Fechas.Cierre,
            EstadoVentana(ventana, ahoraUtc),
            ventana.DefinidaUtc);

    public static SolicitudRenovacionDto ADto(Guid becaId, SolicitudRenovacion solicitud) =>
        new(
            solicitud.Id,
            becaId,
            solicitud.Estado.ToString().ToUpperInvariant(),
            solicitud.Periodo.Valor,
            solicitud.MontoComprometido.Cantidad,
            solicitud.MontoComprometido.Moneda,
            solicitud.ExcedeDuracionOriginal,
            solicitud.SolicitadaUtc);

    /// <summary>
    /// Coordinador con el programa asignado (RF-37). Se usa para la ventana, que es configuración del programa.
    /// </summary>
    public static void ExigirCoordinadorDelPrograma(ActorActual? actor, Guid programaId)
    {
        PoliticaAutorizacionGestionBeca.ValidarAutenticado(actor);

        if (!PoliticaAutorizacionGestionBeca.EsCoordinadorDePrograma(actor, programaId))
        {
            throw new ExcepcionDeDominio(MensajesOferta.ProgramaNoAsignado, "PROGRAMA_NO_ASIGNADO");
        }
    }

    /// <summary>
    /// Sobre una beca ajena, el becario o el coordinador de otro programa reciben 404: la beca se trata como
    /// inexistente (design.md §5 de solicitar-renovacion-beca).
    /// </summary>
    public static ExcepcionDeDominio BecaNoEncontrada() =>
        new("La beca no existe.", "BECA_NO_ENCONTRADA");
}
