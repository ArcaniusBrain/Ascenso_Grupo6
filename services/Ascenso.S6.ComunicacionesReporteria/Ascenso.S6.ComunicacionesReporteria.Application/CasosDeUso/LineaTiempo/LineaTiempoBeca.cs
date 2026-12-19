using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.LineaTiempo;

// ── DTO de salida (lectura eventual con actualizadoEnUtc, v1.3 §7.2) ──

public sealed record BecaConsultableDto(
    Guid BecaId,
    Guid? ProgramaId,
    DateTimeOffset? OtorgadaEn,
    string? EstadoActual,
    int CantidadEventos);

public sealed record BecasConsultablesResponse(
    DateTimeOffset ActualizadoEnUtc,
    IReadOnlyList<BecaConsultableDto> Items,
    int Total,
    int Pagina,
    int TamanoPagina);

public sealed record EventoLineaTiempoDto(
    Guid EventoId,
    DateTimeOffset OcurridoEn,
    string Tipo,
    string Etiqueta,
    string Categoria,
    string? EstadoAnterior,
    string? EstadoNuevo,
    string? Justificacion,
    string? ActorRol,
    IReadOnlyDictionary<string, string?> Detalle);

public sealed record LineaTiempoBecaResponse(
    DateTimeOffset ActualizadoEnUtc,
    Guid BecaId,
    Guid? ProgramaId,
    IReadOnlyList<EventoLineaTiempoDto> Eventos,
    int Total,
    int Pagina,
    int TamanoPagina);

public sealed record EventoLineaTiempoResponse(
    DateTimeOffset ActualizadoEnUtc,
    Guid BecaId,
    EventoLineaTiempoDto Evento);

// ── Consultas (MediatR 12.5.0, ADR-27). Handlers delgados: alcance → puerto → detalle por audiencia ──

public sealed record ListarBecasConsultablesQuery(
    ActorSolicitudComunicaciones Actor,
    Guid? ProgramaId,
    int? Pagina,
    int? TamanoPagina) : IRequest<BecasConsultablesResponse>;

public sealed record ObtenerLineaTiempoBecaQuery(
    ActorSolicitudComunicaciones Actor,
    Guid BecaId,
    int? Pagina,
    int? TamanoPagina) : IRequest<LineaTiempoBecaResponse>;

public sealed record ObtenerEventoLineaTiempoQuery(
    ActorSolicitudComunicaciones Actor,
    Guid BecaId,
    Guid EventoId) : IRequest<EventoLineaTiempoResponse>;

/// <summary>Paginación de la línea de tiempo (Anexo A HU-28.1, escalabilidad).</summary>
public static class PaginacionLineaTiempo
{
    public const int TamanoPorDefecto = 50;
    public const int TamanoMaximo = 200;
    public const string CodigoPaginacionInvalida = "PAGINACION_INVALIDA";

    public static (int Pagina, int Tamano) Validar(int? pagina, int? tamanoPagina)
    {
        var p = pagina ?? 1;
        var t = tamanoPagina ?? TamanoPorDefecto;

        if (p < 1)
        {
            throw new ExcepcionDeDominio("La página debe ser mayor o igual a 1.", CodigoPaginacionInvalida);
        }

        if (t < 1 || t > TamanoMaximo)
        {
            throw new ExcepcionDeDominio(
                $"El tamaño de página debe estar entre 1 y {TamanoMaximo}.",
                CodigoPaginacionInvalida);
        }

        return (p, t);
    }
}

internal static class MapeoLineaTiempo
{
    public static AlcanceLineaTiempo Alcance(ActorSolicitudComunicaciones? actor)
    {
        if (actor is null)
        {
            throw new ExcepcionDeDominio("Se requiere un usuario autenticado.", "NO_AUTENTICADO");
        }

        return PoliticaAccesoLineaTiempo.ResolverAlcance(actor.UsuarioId, actor.Rol, actor.ProgramasAsignados);
    }

    public static EventoLineaTiempoDto Evento(EventoLineaTiempo evento, AudienciaLineaTiempo audiencia)
    {
        var d = PoliticaDetalleEventoLineaTiempo.Construir(evento, audiencia);
        return new EventoLineaTiempoDto(
            d.EventoId,
            d.OcurridoEn,
            d.Tipo,
            d.Etiqueta,
            d.Categoria.ToString(),
            d.EstadoAnterior,
            d.EstadoNuevo,
            d.Justificacion,
            d.ActorRol,
            d.Campos);
    }

    public static ExcepcionDeDominio NoEncontrada(string mensaje) =>
        new(mensaje, PoliticaAccesoLineaTiempo.CodigoNoEncontrada);
}

public sealed class ListarBecasConsultablesHandler(IConsultaLineaTiempo consulta, IRelojNegocio reloj)
    : IRequestHandler<ListarBecasConsultablesQuery, BecasConsultablesResponse>
{
    public async Task<BecasConsultablesResponse> Handle(ListarBecasConsultablesQuery request, CancellationToken cancellationToken)
    {
        var alcance = MapeoLineaTiempo.Alcance(request.Actor);
        var (pagina, tamano) = PaginacionLineaTiempo.Validar(request.Pagina, request.TamanoPagina);

        var resultado = await consulta.ListarBecasAsync(alcance, request.ProgramaId, pagina, tamano, cancellationToken);

        var items = resultado.Items
            .Select(b => new BecaConsultableDto(
                b.BecaId,
                b.ProgramaId,
                b.OtorgadaEnUtc is { } otorgada ? OrdenLineaTiempo.FechaNegocio(otorgada) : null,
                b.EstadoActual,
                b.CantidadEventos))
            .ToArray();

        // actualizadoEnUtc = última proyección entre las becas visibles; sin ninguna, la hora de la consulta.
        return new BecasConsultablesResponse(resultado.UltimaProyeccionUtc ?? reloj.AhoraUtc, items, resultado.Total, pagina, tamano);
    }
}

public sealed class ObtenerLineaTiempoBecaHandler(IConsultaLineaTiempo consulta)
    : IRequestHandler<ObtenerLineaTiempoBecaQuery, LineaTiempoBecaResponse>
{
    public async Task<LineaTiempoBecaResponse> Handle(ObtenerLineaTiempoBecaQuery request, CancellationToken cancellationToken)
    {
        var alcance = MapeoLineaTiempo.Alcance(request.Actor);
        var (pagina, tamano) = PaginacionLineaTiempo.Validar(request.Pagina, request.TamanoPagina);

        var resultado = await consulta.ObtenerLineaTiempoAsync(alcance, request.BecaId, pagina, tamano, cancellationToken)
            ?? throw MapeoLineaTiempo.NoEncontrada(PoliticaAccesoLineaTiempo.MensajeNoEncontrada);

        var eventos = OrdenLineaTiempo.Ordenar(resultado.Eventos)
            .Select(e => MapeoLineaTiempo.Evento(e, alcance.Audiencia))
            .ToArray();

        return new LineaTiempoBecaResponse(
            resultado.Cabecera.ActualizadoEnUtc,
            resultado.Cabecera.BecaId,
            resultado.Cabecera.ProgramaId,
            eventos,
            resultado.Total,
            pagina,
            tamano);
    }
}

public sealed class ObtenerEventoLineaTiempoHandler(IConsultaLineaTiempo consulta)
    : IRequestHandler<ObtenerEventoLineaTiempoQuery, EventoLineaTiempoResponse>
{
    public async Task<EventoLineaTiempoResponse> Handle(ObtenerEventoLineaTiempoQuery request, CancellationToken cancellationToken)
    {
        var alcance = MapeoLineaTiempo.Alcance(request.Actor);

        var visible = await consulta.ObtenerEventoAsync(alcance, request.BecaId, request.EventoId, cancellationToken)
            ?? throw MapeoLineaTiempo.NoEncontrada(PoliticaAccesoLineaTiempo.MensajeEventoNoEncontrado);

        return new EventoLineaTiempoResponse(
            visible.ActualizadoEnUtc,
            request.BecaId,
            MapeoLineaTiempo.Evento(visible.Evento, alcance.Audiencia));
    }
}
