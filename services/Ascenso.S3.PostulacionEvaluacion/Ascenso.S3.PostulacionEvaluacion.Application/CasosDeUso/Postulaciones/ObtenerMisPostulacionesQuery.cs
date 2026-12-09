using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Lista postulaciones según el rol del actor autenticado aplicando autorización a nivel de campo
/// sobre datos socioeconómicos (HU-01.1).
/// </summary>
public sealed record ObtenerMisPostulacionesQuery(
    ActorActual Actor,
    Guid? CicloId = null) : IRequest<IReadOnlyList<PostulacionDto>>;

public sealed class ObtenerMisPostulacionesHandler : IRequestHandler<ObtenerMisPostulacionesQuery, IReadOnlyList<PostulacionDto>>
{
    private readonly IPostulacionRepository _postulacionRepo;

    public ObtenerMisPostulacionesHandler(IPostulacionRepository postulacionRepo)
    {
        _postulacionRepo = postulacionRepo;
    }

    public async Task<IReadOnlyList<PostulacionDto>> Handle(
        ObtenerMisPostulacionesQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionCiclos.ValidarAutenticado(request.Actor);

        if (PoliticaAutorizacionPostulaciones.EsPostulante(request.Actor))
        {
            var propias = await _postulacionRepo.ListarPorPostulanteAsync(request.Actor.UsuarioId, cancellationToken);
            var filtradas = request.CicloId.HasValue
                ? propias.Where(p => p.CicloId == request.CicloId.Value)
                : propias;

            return filtradas
                .Select(p => PostulacionMapper.ADto(p, incluirDatosSocioeconomicos: true))
                .ToArray();
        }

        if (PoliticaAutorizacionCiclos.EsCoordinador(request.Actor))
        {
            if (request.Actor.ProgramasAsignados is null || request.Actor.ProgramasAsignados.Count == 0)
            {
                return [];
            }

            var postulaciones = await _postulacionRepo.ListarPorProgramasAsync(
                programasPermitidos: request.Actor.ProgramasAsignados,
                evaluadorUsuarioId: null,
                cicloId: request.CicloId,
                ct: cancellationToken);

            return postulaciones
                .Select(p => PostulacionMapper.ADto(
                    p,
                    incluirDatosSocioeconomicos: PoliticaAutorizacionPostulaciones.PuedeVerDatosSocioeconomicos(request.Actor, p)))
                .ToArray();
        }

        if (PoliticaAutorizacionPostulaciones.EsEvaluador(request.Actor))
        {
            var postulaciones = await _postulacionRepo.ListarPorProgramasAsync(
                programasPermitidos: request.Actor.ProgramasAsignados,
                evaluadorUsuarioId: request.Actor.UsuarioId,
                cicloId: request.CicloId,
                ct: cancellationToken);

            return postulaciones
                .Select(p => PostulacionMapper.ADto(
                    p,
                    incluirDatosSocioeconomicos: p.TieneEvaluadorAsignado(request.Actor.UsuarioId)))
                .ToArray();
        }

        if (PoliticaAutorizacionPostulaciones.EsAdminFinanciero(request.Actor))
        {
            var postulaciones = await _postulacionRepo.ListarPorProgramasAsync(
                programasPermitidos: request.Actor.ProgramasAsignados,
                evaluadorUsuarioId: null,
                cicloId: request.CicloId,
                ct: cancellationToken);

            return postulaciones
                .Select(p => PostulacionMapper.ADto(p, incluirDatosSocioeconomicos: false))
                .ToArray();
        }

        throw new ExcepcionDeDominio(
            "No tienes permisos para listar postulaciones.",
            "ACCESO_DENEGADO_POSTULACION");
    }
}
