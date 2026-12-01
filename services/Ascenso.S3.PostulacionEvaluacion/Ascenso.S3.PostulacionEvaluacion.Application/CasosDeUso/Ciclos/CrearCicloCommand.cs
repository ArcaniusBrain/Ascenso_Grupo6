using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;

public sealed record CrearCicloCommand(
    ActorActual Actor,
    Guid ProgramaId,
    string CodigoPeriodo,
    DateOnly FechaApertura,
    DateOnly FechaCierre,
    int? CupoNuevos,
    IReadOnlyList<CriterioElegibilidadDto>? Criterios = null,
    IReadOnlyList<DocumentoRequeridoDto>? Documentos = null) : IRequest<CicloPostulacionDto>;

public sealed class CrearCicloHandler : IRequestHandler<CrearCicloCommand, CicloPostulacionDto>
{
    private readonly ICicloPostulacionRepository _cicloRepo;
    private readonly IConsultorCatalogoS2 _catalogoS2;

    public CrearCicloHandler(
        ICicloPostulacionRepository cicloRepo,
        IConsultorCatalogoS2 catalogoS2)
    {
        _cicloRepo = cicloRepo;
        _catalogoS2 = catalogoS2;
    }

    public async Task<CicloPostulacionDto> Handle(CrearCicloCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionCiclos.ExigirCoordinadorDePrograma(request.Actor, request.ProgramaId);

        var codigoPeriodo = new CodigoPeriodo(request.CodigoPeriodo);

        if (!await _catalogoS2.PeriodoExisteAsync(codigoPeriodo.Valor, cancellationToken))
        {
            throw new ExcepcionDeDominio(
                $"El periodo académico '{codigoPeriodo.Valor}' no existe en el calendario académico.",
                "PERIODO_NO_ENCONTRADO");
        }

        if (!await _catalogoS2.ProgramaExisteAsync(request.ProgramaId, cancellationToken))
        {
            throw new ExcepcionDeDominio(
                "El programa de becas indicado no existe.",
                "PROGRAMA_NO_ENCONTRADO");
        }

        var criterios = CicloPostulacionMapper.MapearCriterios(request.Criterios);
        var documentos = CicloPostulacionMapper.MapearDocumentos(request.Documentos);

        var ciclo = CicloPostulacion.Crear(
            request.ProgramaId,
            codigoPeriodo,
            request.FechaApertura,
            request.FechaCierre,
            request.CupoNuevos,
            criterios,
            documentos);

        await _cicloRepo.AgregarAsync(ciclo, cancellationToken);
        await _cicloRepo.GuardarCambiosAsync(cancellationToken);

        return CicloPostulacionMapper.ADto(ciclo);
    }
}
