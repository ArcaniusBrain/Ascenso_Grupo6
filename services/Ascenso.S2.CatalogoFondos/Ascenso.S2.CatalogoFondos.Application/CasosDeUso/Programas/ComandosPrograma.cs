using Ascenso.Contracts.Eventos;
using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;

public sealed record CrearProgramaCommand(
    ActorSolicitudCatalogo Actor,
    string? Nombre,
    string? PeriodoInicio,
    int? CupoBecarios,
    int? DuracionPeriodos,
    decimal? MontoPorPeriodo,
    string? Moneda,
    ModalidadPago? ModalidadPago,
    AlcancePrograma? Alcance,
    bool PermiteAcumulacion = false) : IRequest<ProgramaResumenDto>;

public sealed class CrearProgramaHandler : IRequestHandler<CrearProgramaCommand, ProgramaResumenDto>
{
    public const string MensajeSinPeriodos =
        "No hay periodos académicos registrados. Pide a Dirección que los registre.";

    public const string NombreEventoIntegracion = "ProgramaActualizado.v1";

    private readonly IProgramaRepository _programaRepo;
    private readonly ICalendarioAcademicoRepository _calendarioRepo;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;
    private readonly IRelojNegocio _reloj;
    private readonly ISincronizadorPresupuestoPrograma? _sincronizadorPresupuesto;
    private readonly IEscritorOutboxCatalogo? _outbox;

    public CrearProgramaHandler(
        IProgramaRepository programaRepo,
        ICalendarioAcademicoRepository calendarioRepo,
        IUnidadTrabajoCatalogo unidadTrabajo,
        IRelojNegocio reloj,
        ISincronizadorPresupuestoPrograma? sincronizadorPresupuesto = null,
        IEscritorOutboxCatalogo? outbox = null)
    {
        _programaRepo = programaRepo;
        _calendarioRepo = calendarioRepo;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
        _sincronizadorPresupuesto = sincronizadorPresupuesto;
        _outbox = outbox;
    }

    public async Task<ProgramaResumenDto> Handle(CrearProgramaCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirCreacion(request.Actor);

        var calendario = await _calendarioRepo.ObtenerInstitucionalAsync(cancellationToken);
        if (calendario is null || calendario.Periodos.Count == 0)
        {
            throw new ExcepcionDeDominio(MensajeSinPeriodos, "SIN_PERIODOS_REGISTRADOS");
        }

        if (string.IsNullOrWhiteSpace(request.PeriodoInicio))
        {
            throw new ExcepcionDeDominio(
                "Indica el periodo académico al que se liga el programa.",
                "PERIODO_INICIO_OBLIGATORIO");
        }

        var codigoPeriodo = new CodigoPeriodo(request.PeriodoInicio);
        var periodo = calendario.ObtenerPeriodo(codigoPeriodo)
            ?? throw new ExcepcionDeDominio($"El periodo {codigoPeriodo.Valor} no está registrado.", "PERIODO_NO_ENCONTRADO");

        if (periodo.Estado != EstadoPeriodo.ABIERTO)
        {
            throw new ExcepcionDeDominio(
                $"El periodo {codigoPeriodo.Valor} está cerrado y no puede ligarse a un programa nuevo.",
                "PERIODO_CERRADO_NO_ASIGNABLE");
        }

        var programa = Programa.Crear(
            request.Nombre,
            codigoPeriodo,
            request.CupoBecarios,
            request.DuracionPeriodos,
            request.MontoPorPeriodo,
            request.Moneda,
            request.ModalidadPago,
            request.Alcance,
            request.PermiteAcumulacion,
            _reloj.AhoraUtc);

        if (await _programaRepo.ExisteNombreNormalizadoAsync(programa.NombreNormalizado, null, cancellationToken))
        {
            throw new ExcepcionDeDominio(
                $"Ya existe un programa de becas registrado con el nombre '{programa.Nombre}'.",
                "PROGRAMA_DUPLICADO");
        }

        await _programaRepo.AgregarAsync(programa, cancellationToken);

        if (_outbox is not null)
        {
            await RegistrarEventoProgramaActualizadoAsync(_outbox, programa, _reloj.AhoraUtc, cancellationToken);
        }

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);

        if (_sincronizadorPresupuesto is not null)
        {
            await _sincronizadorPresupuesto.InicializarParaProgramaAsync(programa, _reloj.AhoraUtc, cancellationToken);
        }

        return MapearResumen(programa);
    }

    internal static Task RegistrarEventoProgramaActualizadoAsync(
        IEscritorOutboxCatalogo outbox,
        Programa programa,
        DateTimeOffset ahoraUtc,
        CancellationToken cancellationToken)
    {
        var correlationId = Guid.NewGuid();
        return outbox.RegistrarEventoAsync(
            Guid.NewGuid(),
            NombreEventoIntegracion,
            schemaVersion: 1,
            new ProgramaActualizadoV1(
                programa.Id,
                programa.Nombre,
                programa.Alcance.ToString(),
                programa.ModalidadPago.ToString(),
                programa.MontoPorPeriodo.Cantidad,
                programa.MontoPorPeriodo.Moneda,
                programa.DuracionPeriodos,
                programa.CupoBecarios,
                programa.PeriodoInicio.Valor,
                programa.PermiteAcumulacion,
                programa.Version,
                ahoraUtc),
            correlationId: correlationId,
            causationId: correlationId,
            occurredAtUtc: ahoraUtc,
            ct: cancellationToken);
    }

    internal static ProgramaResumenDto MapearResumen(Programa p) =>
        new(
            p.Id,
            p.Nombre,
            p.PeriodoInicio.Valor,
            p.CupoBecarios,
            p.DuracionPeriodos,
            p.MontoPorPeriodo.Cantidad,
            p.MontoPorPeriodo.Moneda,
            p.ModalidadPago.ToString(),
            p.Alcance.ToString(),
            p.PermiteAcumulacion,
            p.Version);
}

public sealed record ActualizarConfiguracionBaseProgramaCommand(
    ActorSolicitudCatalogo Actor,
    Guid ProgramaId,
    string? Nombre,
    decimal? MontoPorPeriodo,
    string? Moneda,
    ModalidadPago? ModalidadPago,
    AlcancePrograma? Alcance,
    bool PermiteAcumulacion = false) : IRequest<ProgramaResumenDto>;

public sealed class ActualizarConfiguracionBaseProgramaHandler
    : IRequestHandler<ActualizarConfiguracionBaseProgramaCommand, ProgramaResumenDto>
{
    private readonly IProgramaRepository _programaRepo;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;
    private readonly IEscritorOutboxCatalogo? _outbox;
    private readonly IRelojNegocio? _reloj;

    public ActualizarConfiguracionBaseProgramaHandler(
        IProgramaRepository programaRepo,
        IUnidadTrabajoCatalogo unidadTrabajo,
        IEscritorOutboxCatalogo? outbox = null,
        IRelojNegocio? reloj = null)
    {
        _programaRepo = programaRepo;
        _unidadTrabajo = unidadTrabajo;
        _outbox = outbox;
        _reloj = reloj;
    }

    public async Task<ProgramaResumenDto> Handle(
        ActualizarConfiguracionBaseProgramaCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirGestionPrograma(request.Actor, request.ProgramaId);

        var programa = await _programaRepo.ObtenerPorIdAsync(request.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        var claveNueva = UniversidadAliada.NormalizarClaveTexto(request.Nombre);
        if (!string.IsNullOrEmpty(claveNueva)
            && await _programaRepo.ExisteNombreNormalizadoAsync(claveNueva, programa.Id, cancellationToken))
        {
            throw new ExcepcionDeDominio(
                $"Ya existe otro programa de becas registrado con el nombre '{UniversidadAliada.LimpiarNombreVisible(request.Nombre)}'.",
                "PROGRAMA_DUPLICADO");
        }

        programa.ActualizarConfiguracionBase(
            request.Nombre,
            request.MontoPorPeriodo,
            request.Moneda,
            request.ModalidadPago,
            request.Alcance,
            request.PermiteAcumulacion);

        if (_outbox is not null)
        {
            await CrearProgramaHandler.RegistrarEventoProgramaActualizadoAsync(
                _outbox,
                programa,
                _reloj?.AhoraUtc ?? DateTimeOffset.UtcNow,
                cancellationToken);
        }

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);

        return CrearProgramaHandler.MapearResumen(programa);
    }
}
