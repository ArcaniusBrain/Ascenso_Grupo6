using Ascenso.Contracts.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;

public sealed record PublicarCicloCommand(
    ActorActual Actor,
    Guid CicloId,
    Guid? CorrelationId = null) : IRequest<CicloPostulacionDto>;

public sealed class PublicarCicloHandler : IRequestHandler<PublicarCicloCommand, CicloPostulacionDto>
{
    public const string NombreEventoIntegracion = "CicloPublicado.v1";

    private readonly ICicloPostulacionRepository _cicloRepo;
    private readonly IEscritorOutboxPostulacionEvaluacion _outbox;
    private readonly IRelojNegocio _reloj;

    public PublicarCicloHandler(
        ICicloPostulacionRepository cicloRepo,
        IEscritorOutboxPostulacionEvaluacion outbox,
        IRelojNegocio reloj)
    {
        _cicloRepo = cicloRepo;
        _outbox = outbox;
        _reloj = reloj;
    }

    public async Task<CicloPostulacionDto> Handle(PublicarCicloCommand request, CancellationToken cancellationToken)
    {
        var ciclo = await _cicloRepo.ObtenerPorIdAsync(request.CicloId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "El ciclo de postulación no existe.",
                "CICLO_NO_ENCONTRADO");

        PoliticaAutorizacionCiclos.ExigirCoordinadorDePrograma(request.Actor, ciclo.ProgramaId);

        var ahoraUtc = _reloj.AhoraUtc;
        ciclo.Publicar(ahoraUtc);

        var eventoIntegracion = new CicloPublicadoV1(
            ciclo.Id,
            ciclo.ProgramaId,
            ciclo.CodigoPeriodo.Valor,
            ciclo.CupoNuevos,
            ciclo.FechaApertura,
            ciclo.FechaCierre);

        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty
            ? corr
            : Guid.NewGuid();

        await _outbox.RegistrarEventoAsync(
            Guid.NewGuid(),
            NombreEventoIntegracion,
            schemaVersion: 1,
            eventoIntegracion,
            correlationId,
            causationId: correlationId,
            occurredAtUtc: ahoraUtc,
            ct: cancellationToken);

        await _cicloRepo.GuardarCambiosAsync(cancellationToken);

        return CicloPostulacionMapper.ADto(ciclo);
    }
}
