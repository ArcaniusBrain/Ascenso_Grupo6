using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;

/// <summary>
/// Bandeja de desembolsos de Finanzas por rango de fecha prevista (Figma 10; HU-19.1, HU-20.1 paso 1, HU-20.2;
/// mostrar-desembolsos-pagos D2). Solo lectura: no carga agregados.
/// </summary>
public sealed record ListarDesembolsosFinanzasQuery(
    ActorActual? Actor,
    DateOnly? Desde,
    DateOnly? Hasta,
    Guid? ProgramaId,
    string? Estado) : IRequest<IReadOnlyList<DesembolsoBandejaDto>>;

public sealed class ListarDesembolsosFinanzasHandler(IConsultaBandejaDesembolsos consulta)
    : IRequestHandler<ListarDesembolsosFinanzasQuery, IReadOnlyList<DesembolsoBandejaDto>>
{
    public Task<IReadOnlyList<DesembolsoBandejaDto>> Handle(
        ListarDesembolsosFinanzasQuery request,
        CancellationToken cancellationToken)
    {
        var programas = PoliticaAutorizacionCalendarioDesembolsos.ExigirAlcanceFinanzas(request.Actor, request.ProgramaId);
        var filtro = FiltrosBandejaFinanzas.CrearFiltroDesembolsos(request, programas);
        return consulta.ListarDesembolsosAsync(filtro, cancellationToken);
    }
}

/// <summary>
/// Becas de los programas al alcance de Finanzas con lo aprobado y lo programado de un periodo, para abrir la beca y
/// definir su calendario (HU-19.1 paso 1; mostrar-desembolsos-pagos D2).
/// </summary>
public sealed record ListarCalendariosFinanzasQuery(
    ActorActual? Actor,
    string? Periodo,
    Guid? ProgramaId,
    bool SoloIncompletos) : IRequest<IReadOnlyList<CalendarioBecaResumenDto>>;

public sealed class ListarCalendariosFinanzasHandler(IConsultaBandejaDesembolsos consulta)
    : IRequestHandler<ListarCalendariosFinanzasQuery, IReadOnlyList<CalendarioBecaResumenDto>>
{
    public Task<IReadOnlyList<CalendarioBecaResumenDto>> Handle(
        ListarCalendariosFinanzasQuery request,
        CancellationToken cancellationToken)
    {
        var programas = PoliticaAutorizacionCalendarioDesembolsos.ExigirAlcanceFinanzas(request.Actor, request.ProgramaId);
        var filtro = FiltrosBandejaFinanzas.CrearFiltroCalendarios(request, programas);
        return consulta.ListarCalendariosAsync(filtro, cancellationToken);
    }
}

/// <summary>Validación de los filtros de las bandejas de Finanzas (400 <c>FILTRO_DESEMBOLSOS_INVALIDO</c>).</summary>
public static class FiltrosBandejaFinanzas
{
    public const string CodigoFiltroInvalido = "FILTRO_DESEMBOLSOS_INVALIDO";
    public const string MensajeRangoInvalido = "Indica un rango de fechas válido: desde y hasta, con desde anterior o igual a hasta.";
    public const string MensajeEstadoInvalido = "El estado del desembolso no es válido.";
    public const string MensajePeriodoObligatorio = "Indica el periodo académico.";

    public static FiltroBandejaDesembolsos CrearFiltroDesembolsos(
        ListarDesembolsosFinanzasQuery request,
        IReadOnlyCollection<Guid>? programas)
    {
        if (request.Desde is not { } desde || request.Hasta is not { } hasta || hasta < desde)
        {
            throw new ExcepcionDeDominio(MensajeRangoInvalido, CodigoFiltroInvalido);
        }

        EstadoDesembolso? estado = null;
        if (!string.IsNullOrWhiteSpace(request.Estado))
        {
            if (!Enum.TryParse<EstadoDesembolso>(request.Estado.Trim(), ignoreCase: true, out var parseado) ||
                !Enum.IsDefined(parseado))
            {
                throw new ExcepcionDeDominio(MensajeEstadoInvalido, CodigoFiltroInvalido);
            }

            estado = parseado;
        }

        return new FiltroBandejaDesembolsos(desde, hasta, programas, NormalizarPrograma(request.ProgramaId), estado);
    }

    public static FiltroCalendariosFinanzas CrearFiltroCalendarios(
        ListarCalendariosFinanzasQuery request,
        IReadOnlyCollection<Guid>? programas)
    {
        var periodo = (request.Periodo ?? string.Empty).Trim().ToUpperInvariant();
        if (periodo.Length == 0 || periodo.Length > 20)
        {
            throw new ExcepcionDeDominio(MensajePeriodoObligatorio, CodigoFiltroInvalido);
        }

        return new FiltroCalendariosFinanzas(periodo, programas, NormalizarPrograma(request.ProgramaId), request.SoloIncompletos);
    }

    private static Guid? NormalizarPrograma(Guid? programaId) =>
        programaId is { } id && id != Guid.Empty ? id : null;
}
