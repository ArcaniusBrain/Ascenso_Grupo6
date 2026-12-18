using Ascenso.Contracts.Eventos;
using Ascenso.S2.CatalogoFondos.Application.Puertos;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using MediatR;

namespace Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Calendario;

public sealed record AbrirPeriodoCommand(
    ActorSolicitudCatalogo Actor,
    string? CodigoPeriodo) : IRequest<PeriodoResumenDto>;

public sealed class AbrirPeriodoHandler : IRequestHandler<AbrirPeriodoCommand, PeriodoResumenDto>
{
    /// <summary>Evento para el reporte institucional de S6 (RF-34, HU-34.1 FA-4).</summary>
    public const string NombreEventoIntegracion = "PeriodoAbierto.v1";

    private readonly ICalendarioAcademicoRepository _calendarioRepo;
    private readonly IEscritorOutboxCatalogo _outbox;
    private readonly IUnidadTrabajoCatalogo _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public AbrirPeriodoHandler(
        ICalendarioAcademicoRepository calendarioRepo,
        IEscritorOutboxCatalogo outbox,
        IUnidadTrabajoCatalogo unidadTrabajo,
        IRelojNegocio reloj)
    {
        _calendarioRepo = calendarioRepo;
        _outbox = outbox;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<PeriodoResumenDto> Handle(AbrirPeriodoCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionCalendario.ExigirDireccion(request.Actor);

        var calendario = await _calendarioRepo.ObtenerInstitucionalAsync(cancellationToken);
        var esNuevo = calendario is null;
        calendario ??= CalendarioAcademico.CrearInstitucional();

        var ahoraUtc = _reloj.AhoraUtc;
        var periodo = calendario.AbrirPeriodo(request.CodigoPeriodo, ahoraUtc);

        if (esNuevo)
        {
            await _calendarioRepo.AgregarAsync(calendario, cancellationToken);
        }

        // Outbox en la misma transacción que el calendario (ADR-13).
        var correlacion = Guid.NewGuid();
        await _outbox.RegistrarEventoAsync(
            Guid.NewGuid(),
            NombreEventoIntegracion,
            schemaVersion: 1,
            new PeriodoAbiertoV1(calendario.Id, periodo.Codigo.Valor, ahoraUtc),
            correlationId: correlacion,
            causationId: correlacion,
            occurredAtUtc: ahoraUtc,
            ct: cancellationToken);

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);

        return new PeriodoResumenDto(
            periodo.Codigo.Valor,
            periodo.Estado.ToString(),
            periodo.EsActual,
            periodo.RegistradoEnUtc);
    }
}
