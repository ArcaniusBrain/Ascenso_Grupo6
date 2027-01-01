using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;

public sealed record CriterioRubricaEntradaDto(
    Guid? Id,
    string? Nombre,
    decimal Peso,
    decimal Minimo,
    decimal Maximo);

public sealed record CriterioRubricaDto(
    Guid Id,
    string Nombre,
    decimal Peso,
    decimal Minimo,
    decimal Maximo);

public sealed record RubricaProgramaDto(
    Guid ProgramaId,
    int Version,
    string? MetodoConsolidacion,
    decimal? UmbralDiscrepancia,
    DateTimeOffset ActualizadaEnUtc,
    IReadOnlyList<CriterioRubricaDto> Criterios);

public sealed record ConsultarRubricaProgramaQuery(
    ActorSolicitudCatalogo Actor,
    Guid ProgramaId) : IRequest<RubricaProgramaDto>;

public sealed record ConfigurarRubricaProgramaCommand(
    ActorSolicitudCatalogo Actor,
    Guid ProgramaId,
    IReadOnlyList<CriterioRubricaEntradaDto>? Criterios,
    string? MetodoConsolidacion = null,
    decimal? UmbralDiscrepancia = null) : IRequest<RubricaProgramaDto>;

public sealed class ConsultarRubricaProgramaHandler
    : IRequestHandler<ConsultarRubricaProgramaQuery, RubricaProgramaDto>
{
    private readonly IProgramaRepository _programaRepo;

    public ConsultarRubricaProgramaHandler(IProgramaRepository programaRepo)
    {
        _programaRepo = programaRepo;
    }

    public async Task<RubricaProgramaDto> Handle(
        ConsultarRubricaProgramaQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirLectura(request.Actor);

        var programa = await _programaRepo.ObtenerPorIdAsync(request.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        if (programa.Rubrica is null)
        {
            throw new ExcepcionDeDominio(
                "Este programa aún no tiene una rúbrica de evaluación configurada.",
                "RUBRICA_NO_CONFIGURADA");
        }

        return Mapear(programa.Id, programa.Rubrica);
    }

    internal static RubricaProgramaDto Mapear(Guid programaId, RubricaPrograma rubrica) =>
        new(
            programaId,
            rubrica.Version,
            rubrica.MetodoConsolidacion,
            rubrica.UmbralDiscrepancia,
            rubrica.ActualizadaEnUtc,
            rubrica.Criterios
                .Select(c => new CriterioRubricaDto(c.Id, c.Nombre, c.Peso, c.Minimo, c.Maximo))
                .ToArray());
}

public sealed class ConfigurarRubricaProgramaHandler
    : IRequestHandler<ConfigurarRubricaProgramaCommand, RubricaProgramaDto>
{
    private readonly IProgramaRepository _programaRepo;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public ConfigurarRubricaProgramaHandler(
        IProgramaRepository programaRepo,
        IUnidadTrabajoCatalogo unidadTrabajo,
        IRelojNegocio reloj)
    {
        _programaRepo = programaRepo;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<RubricaProgramaDto> Handle(
        ConfigurarRubricaProgramaCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionProgramas.ExigirGestionRubrica(request.Actor, request.ProgramaId);

        var programa = await _programaRepo.ObtenerPorIdAsync(request.ProgramaId, cancellationToken)
            ?? throw new ExcepcionDeDominio("El programa de becas indicado no está registrado.", "PROGRAMA_NO_ENCONTRADO");

        var criterios = (request.Criterios ?? [])
            .Select(c => new CriterioRubricaPrograma(
                c?.Id ?? Guid.Empty,
                c?.Nombre ?? string.Empty,
                c?.Peso ?? 0m,
                c?.Minimo ?? 0m,
                c?.Maximo ?? 0m))
            .ToArray();

        var rubrica = programa.ConfigurarRubrica(
            criterios,
            request.MetodoConsolidacion,
            request.UmbralDiscrepancia,
            _reloj.AhoraUtc);

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);

        return ConsultarRubricaProgramaHandler.Mapear(programa.Id, rubrica);
    }
}
