using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.PlazosReporte;

/// <summary>Fecha límite de reportes de un programa y periodo.</summary>
public sealed record PlazoReporteDto(Guid PlazoId, Guid ProgramaId, string CodigoPeriodo, DateOnly FechaLimite);

/// <summary>El coordinador del programa registra la fecha límite de reportes de un periodo registrado (HU-24.1 E7).</summary>
public sealed record RegistrarPlazoReporteCommand(
    ActorActual? Actor,
    Guid ProgramaId,
    string? CodigoPeriodo,
    DateOnly? FechaLimite) : IRequest<PlazoReporteDto>;

/// <summary>
/// Handler delgado: autoriza, valida que el periodo esté registrado y que no exista otro plazo, invoca la fábrica
/// del agregado y confirma. Registrar el plazo no es una decisión del catálogo (sin RegistroDecision; design.md §2).
/// </summary>
public sealed class RegistrarPlazoReporteHandler(
    IPlazoReporteRepository repositorio,
    IConsultaPeriodosRegistrados periodos,
    IUnidadTrabajoSeguimiento unidadTrabajo) : IRequestHandler<RegistrarPlazoReporteCommand, PlazoReporteDto>
{
    public async Task<PlazoReporteDto> Handle(RegistrarPlazoReporteCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionSeguimiento.ExigirCoordinadorDePrograma(request.Actor, request.ProgramaId);

        var periodo = new CodigoPeriodo(request.CodigoPeriodo ?? string.Empty);
        await ConsultasComunes.ExigirPeriodoRegistradoAsync(periodos, periodo, cancellationToken);

        if (await repositorio.ObtenerPorProgramaYPeriodoAsync(request.ProgramaId, periodo, cancellationToken) is not null)
        {
            throw new ExcepcionPlazoDuplicado();
        }

        var plazo = PlazoReporte.Registrar(Guid.NewGuid(), request.ProgramaId, periodo, request.FechaLimite ?? default);

        await repositorio.AgregarAsync(plazo, cancellationToken);
        await unidadTrabajo.ConfirmarAsync([], cancellationToken);

        return Mapear(plazo);
    }

    internal static PlazoReporteDto Mapear(PlazoReporte plazo) =>
        new(plazo.Id, plazo.ProgramaId, plazo.Periodo.Valor, plazo.FechaLimite.Fecha);
}

/// <summary>Consulta la fecha límite de reportes de un programa y periodo (consultable por separado, Anexo A HU-24.1).</summary>
public sealed record ConsultarPlazoReporteQuery(ActorActual? Actor, Guid ProgramaId, string? CodigoPeriodo) : IRequest<PlazoReporteDto>;

public sealed class ConsultarPlazoReporteHandler(IPlazoReporteRepository repositorio)
    : IRequestHandler<ConsultarPlazoReporteQuery, PlazoReporteDto>
{
    public async Task<PlazoReporteDto> Handle(ConsultarPlazoReporteQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionSeguimiento.ExigirCoordinadorDePrograma(request.Actor, request.ProgramaId);

        var periodo = new CodigoPeriodo(request.CodigoPeriodo ?? string.Empty);
        var plazo = await repositorio.ObtenerPorProgramaYPeriodoAsync(request.ProgramaId, periodo, cancellationToken)
            ?? throw new ExcepcionDeDominio(MensajesSeguimiento.PlazoNoEncontrado, "PLAZO_NO_ENCONTRADO");

        return RegistrarPlazoReporteHandler.Mapear(plazo);
    }
}
