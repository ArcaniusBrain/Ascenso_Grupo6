using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;

namespace Ascenso.S6.ComunicacionesReporteria.Application.Puertos;

/// <summary>Página de resultados de una consulta de solo lectura de la línea de tiempo.</summary>
public sealed record PaginaResultados<T>(IReadOnlyList<T> Items, int Total, DateTimeOffset? UltimaProyeccionUtc = null);

/// <summary>Evento visible junto con la hora de la última proyección de su beca (actualizadoEnUtc, v1.3 §7.2).</summary>
public sealed record EventoLineaTiempoVisible(EventoLineaTiempo Evento, DateTimeOffset ActualizadoEnUtc);

/// <summary>Cabecera visible y página de eventos de la línea de tiempo de una beca.</summary>
public sealed record PaginaLineaTiempoBeca(
    CabeceraLineaTiempoBeca Cabecera,
    IReadOnlyList<EventoLineaTiempo> Eventos,
    int Total);

/// <summary>
/// Puerto de escritura del proyector de linea_tiempo_beca (DDD v3.3 §18, D-14). Cada operación es idempotente:
/// no existe ninguna operación para modificar ni eliminar un evento ya proyectado (HU-28.1 FA-5).
/// </summary>
public interface IProyeccionLineaTiempo
{
    Task<bool> ConsumoRegistradoAsync(string consumidor, Guid eventId, CancellationToken ct = default);

    Task<CabeceraLineaTiempoBeca?> ObtenerCabeceraAsync(Guid becaId, CancellationToken ct = default);

    /// <summary>Guarda la cabecera completando solo valores nulos; nunca sobrescribe un valor conocido.</summary>
    Task GuardarCabeceraAsync(CabeceraLineaTiempoBeca cabecera, CancellationToken ct = default);

    /// <summary>Inserta el evento si su RegistroDecisionId no existe. Devuelve true si lo insertó.</summary>
    Task<bool> AgregarEventoSiNoExisteAsync(EventoLineaTiempo evento, CancellationToken ct = default);

    Task RegistrarConsumoAsync(
        string consumidor,
        Guid eventId,
        string tipoEvento,
        DateTimeOffset procesadoEnUtc,
        CancellationToken ct = default);
}

/// <summary>
/// Puerto de lectura pura de linea_tiempo_beca (IConsultaLineaTiempo, DDD v3.3 §18).
/// El alcance se aplica dentro de la consulta de datos (ADR-11); no expone operaciones de escritura.
/// </summary>
public interface IConsultaLineaTiempo
{
    Task<PaginaResultados<BecaConsultableLineaTiempo>> ListarBecasAsync(
        AlcanceLineaTiempo alcance,
        Guid? programaId,
        int pagina,
        int tamanoPagina,
        CancellationToken ct = default);

    /// <summary>
    /// Devuelve null si la beca no existe o está fuera del alcance. Con <paramref name="descendente"/> pagina desde
    /// el evento más reciente, con el mismo orden total invertido (mostrar-linea-tiempo, D3).
    /// </summary>
    Task<PaginaLineaTiempoBeca?> ObtenerLineaTiempoAsync(
        AlcanceLineaTiempo alcance,
        Guid becaId,
        int pagina,
        int tamanoPagina,
        bool descendente = false,
        CancellationToken ct = default);

    /// <summary>Devuelve null si el evento no existe, no es de esa beca o la beca está fuera del alcance.</summary>
    Task<EventoLineaTiempoVisible?> ObtenerEventoAsync(
        AlcanceLineaTiempo alcance,
        Guid becaId,
        Guid eventoId,
        CancellationToken ct = default);
}
