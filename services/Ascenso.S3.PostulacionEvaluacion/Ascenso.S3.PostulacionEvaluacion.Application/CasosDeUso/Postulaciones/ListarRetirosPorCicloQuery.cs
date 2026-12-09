using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Consulta permanente de postulaciones retiradas de un ciclo para el coordinador del programa (HU-05.1 E4, E5, E6).
/// </summary>
public sealed record ListarRetirosPorCicloQuery(
    ActorActual Actor,
    Guid CicloId) : IRequest<ListaRetirosCicloDto>;

public sealed class ListarRetirosPorCicloHandler : IRequestHandler<ListarRetirosPorCicloQuery, ListaRetirosCicloDto>
{
    public const string MensajeSinRetiros = "No hay postulaciones retiradas en este ciclo.";

    private readonly ICicloPostulacionRepository _cicloRepo;
    private readonly IPostulacionRepository _postulacionRepo;

    public ListarRetirosPorCicloHandler(
        ICicloPostulacionRepository cicloRepo,
        IPostulacionRepository postulacionRepo)
    {
        _cicloRepo = cicloRepo;
        _postulacionRepo = postulacionRepo;
    }

    public async Task<ListaRetirosCicloDto> Handle(
        ListarRetirosPorCicloQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionCiclos.ExigirCoordinador(request.Actor);

        var ciclo = await _cicloRepo.ObtenerPorIdAsync(request.CicloId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "El ciclo de postulación no existe.",
                "CICLO_NO_ENCONTRADO");

        PoliticaAutorizacionCiclos.ExigirCoordinadorDePrograma(request.Actor, ciclo.ProgramaId);

        var retiradas = await _postulacionRepo.ListarRetiradasPorCicloAsync(ciclo.Id, cancellationToken);
        var dtos = retiradas.Select(PostulacionMapper.AResumenRetiro).ToArray();
        var mensaje = dtos.Length == 0 ? MensajeSinRetiros : null;

        return new ListaRetirosCicloDto(ciclo.Id, dtos, mensaje);
    }
}
