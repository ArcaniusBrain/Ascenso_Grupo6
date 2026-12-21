using System.Globalization;
using Ascenso.Contracts.Eventos;
using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;

public sealed record ConfigurarCondicionesProgramaCommand(
    ActorSolicitudCatalogo Actor,
    Guid ProgramaId,
    string? PromedioMinimoTexto,
    bool ExigeHorasServicio,
    int? HorasServicio,
    IReadOnlyList<string>? ReportesExigidos,
    int? DuracionMaxPausaMeses,
    string? DescripcionRenovacion,
    Guid? CorrelationId = null) : IRequest<ProgramaDetalleDto>;

/// <summary>
/// Configura las condiciones de permanencia del programa (HU-11.2) y publica en el Outbox, en la misma
/// transacción, la foto completa <c>CondicionesPermanenciaConfiguradas.v1</c> que S5 usa para evaluar el
/// cumplimiento (RF-25, HU-25.1). Mismo patrón que <see cref="ConfigurarCompromisoProgramaHandler"/>.
/// </summary>
public sealed class ConfigurarCondicionesProgramaHandler
    : IRequestHandler<ConfigurarCondicionesProgramaCommand, ProgramaDetalleDto>
{
    public const string NombreEventoIntegracion = "CondicionesPermanenciaConfiguradas.v1";

    private readonly IProgramaRepository _programaRepo;
    private readonly IConsultorDonantesYAportes _consultorDonantes;
    private readonly IUniversidadAliadaRepository _universidadRepo;
    private readonly IEscritorOutboxCatalogo _outbox;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public ConfigurarCondicionesProgramaHandler(
        IProgramaRepository programaRepo,
        IConsultorDonantesYAportes consultorDonantes,
        IUniversidadAliadaRepository universidadRepo,
        IEscritorOutboxCatalogo outbox,
        IUnidadTrabajoCatalogo unidadTrabajo,
        IRelojNegocio reloj)
    {
        _programaRepo = programaRepo;
        _consultorDonantes = consultorDonantes;
        _universidadRepo = universidadRepo;
        _outbox = outbox;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<ProgramaDetalleDto> Handle(
        ConfigurarCondicionesProgramaCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirGestionPrograma(request.Actor, request.ProgramaId);

        var programa = await _programaRepo.ObtenerPorIdAsync(request.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        var promedio = ParsearPromedio(request.PromedioMinimoTexto);
        var condiciones = CondicionesPermanencia.Crear(
            promedio,
            request.ExigeHorasServicio,
            request.HorasServicio,
            request.ReportesExigidos,
            request.DuracionMaxPausaMeses,
            request.DescripcionRenovacion);

        programa.ConfigurarCondiciones(condiciones);

        var ahoraUtc = _reloj.AhoraUtc;
        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty ? corr : Guid.NewGuid();

        await _outbox.RegistrarEventoAsync(
            Guid.NewGuid(),
            NombreEventoIntegracion,
            schemaVersion: 1,
            new CondicionesPermanenciaConfiguradasV1(
                programa.Id,
                condiciones.PromedioMinimo,
                condiciones.ExigeHorasServicio,
                condiciones.HorasServicio,
                condiciones.ObtenerReportesExigidos(),
                condiciones.DuracionMaxPausaMeses,
                condiciones.DescripcionRenovacion,
                ahoraUtc),
            correlationId: correlationId,
            causationId: correlationId,
            occurredAtUtc: ahoraUtc,
            ct: cancellationToken);

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);

        return await ConsultarProgramaDetalleHandler.ConstruirDetalleAsync(
            programa,
            _consultorDonantes,
            _universidadRepo,
            cancellationToken);
    }

    private static decimal? ParsearPromedio(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return null;
        }

        var normalizado = texto.Trim().Replace(',', '.');
        return decimal.TryParse(normalizado, NumberStyles.Number, CultureInfo.InvariantCulture, out var valor)
            ? valor
            : null;
    }
}

public sealed record ConfigurarCompromisoProgramaCommand(
    ActorSolicitudCatalogo Actor,
    Guid ProgramaId,
    bool ExigeCompromiso,
    string? CondicionesCompromiso,
    Guid? CorrelationId = null) : IRequest<ProgramaDetalleDto>;

public sealed class ConfigurarCompromisoProgramaHandler
    : IRequestHandler<ConfigurarCompromisoProgramaCommand, ProgramaDetalleDto>
{
    public const string NombreEventoIntegracion = "CompromisoRequerido.v1";

    private readonly IProgramaRepository _programaRepo;
    private readonly IConsultorDonantesYAportes _consultorDonantes;
    private readonly IUniversidadAliadaRepository _universidadRepo;
    private readonly IEscritorOutboxCatalogo _outbox;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public ConfigurarCompromisoProgramaHandler(
        IProgramaRepository programaRepo,
        IConsultorDonantesYAportes consultorDonantes,
        IUniversidadAliadaRepository universidadRepo,
        IEscritorOutboxCatalogo outbox,
        IUnidadTrabajoCatalogo unidadTrabajo,
        IRelojNegocio reloj)
    {
        _programaRepo = programaRepo;
        _consultorDonantes = consultorDonantes;
        _universidadRepo = universidadRepo;
        _outbox = outbox;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<ProgramaDetalleDto> Handle(
        ConfigurarCompromisoProgramaCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirGestionCompromiso(request.Actor, request.ProgramaId);

        var programa = await _programaRepo.ObtenerPorIdAsync(request.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        var ahoraUtc = _reloj.AhoraUtc;
        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty ? corr : Guid.NewGuid();

        programa.ConfigurarCompromiso(request.ExigeCompromiso, request.CondicionesCompromiso, ahoraUtc);

        await _outbox.RegistrarEventoAsync(
            Guid.NewGuid(),
            NombreEventoIntegracion,
            schemaVersion: 1,
            new CompromisoRequeridoV1(
                programa.Id,
                programa.ExigeCompromiso,
                programa.CondicionesCompromiso,
                ahoraUtc),
            correlationId: correlationId,
            causationId: correlationId,
            occurredAtUtc: ahoraUtc,
            ct: cancellationToken);

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);
        programa.LimpiarEventos();

        return await ConsultarProgramaDetalleHandler.ConstruirDetalleAsync(
            programa,
            _consultorDonantes,
            _universidadRepo,
            cancellationToken);
    }
}
