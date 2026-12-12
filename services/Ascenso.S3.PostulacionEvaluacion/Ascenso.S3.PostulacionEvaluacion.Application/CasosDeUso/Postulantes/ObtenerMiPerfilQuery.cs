using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulantes;

/// <summary>
/// Consulta del perfil del postulante autenticado (HU-01.1, ADR-30).
/// Si el agregado aún no fue proyectado desde S1 (UsuarioRegistradoV1), devuelve EstadoRegistro = "COMPLETANDO_REGISTRO".
/// </summary>
public sealed record ObtenerMiPerfilQuery(ActorActual Actor) : IRequest<PerfilPostulanteDto>;

public sealed class ObtenerMiPerfilHandler : IRequestHandler<ObtenerMiPerfilQuery, PerfilPostulanteDto>
{
    private readonly IPostulanteRepository _postulanteRepo;

    public ObtenerMiPerfilHandler(IPostulanteRepository postulanteRepo)
    {
        _postulanteRepo = postulanteRepo;
    }

    public async Task<PerfilPostulanteDto> Handle(ObtenerMiPerfilQuery request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionPostulaciones.ExigirPostulante(
            request.Actor,
            "ACCESO_DENEGADO_PERFIL",
            "Solo un postulante puede consultar su perfil.");

        var postulante = await _postulanteRepo.ObtenerPorIdAsync(request.Actor.UsuarioId, cancellationToken);
        if (postulante is null)
        {
            return PostulanteMapper.CompletandoRegistro(request.Actor.UsuarioId);
        }

        return PostulanteMapper.ADto(postulante);
    }
}
