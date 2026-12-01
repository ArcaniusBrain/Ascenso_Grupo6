using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;

public sealed record ActualizarCicloCommand(
    ActorActual Actor,
    Guid CicloId,
    DateOnly? FechaApertura = null,
    DateOnly? FechaCierre = null,
    int? CupoNuevos = null,
    IReadOnlyList<CriterioElegibilidadDto>? Criterios = null,
    IReadOnlyList<DocumentoRequeridoDto>? Documentos = null) : IRequest<CicloPostulacionDto>;

public sealed class ActualizarCicloHandler : IRequestHandler<ActualizarCicloCommand, CicloPostulacionDto>
{
    private readonly ICicloPostulacionRepository _cicloRepo;

    public ActualizarCicloHandler(ICicloPostulacionRepository cicloRepo)
    {
        _cicloRepo = cicloRepo;
    }

    public async Task<CicloPostulacionDto> Handle(ActualizarCicloCommand request, CancellationToken cancellationToken)
    {
        var ciclo = await _cicloRepo.ObtenerPorIdAsync(request.CicloId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "El ciclo de postulación no existe.",
                "CICLO_NO_ENCONTRADO");

        PoliticaAutorizacionCiclos.ExigirCoordinadorDePrograma(request.Actor, ciclo.ProgramaId);

        var criterios = CicloPostulacionMapper.MapearCriterios(request.Criterios);
        var documentos = CicloPostulacionMapper.MapearDocumentos(request.Documentos);

        if (request.FechaApertura.HasValue || request.FechaCierre.HasValue || request.CupoNuevos.HasValue)
        {
            ciclo.ActualizarConfiguracion(
                request.FechaApertura ?? ciclo.FechaApertura,
                request.FechaCierre ?? ciclo.FechaCierre,
                request.CupoNuevos ?? ciclo.CupoNuevos,
                criterios,
                documentos);
        }
        else
        {
            if (criterios is not null)
            {
                ciclo.ConfigurarCriterios(criterios);
            }

            if (documentos is not null)
            {
                ciclo.ConfigurarDocumentos(documentos);
            }
        }

        await _cicloRepo.GuardarCambiosAsync(cancellationToken);

        return CicloPostulacionMapper.ADto(ciclo);
    }
}
