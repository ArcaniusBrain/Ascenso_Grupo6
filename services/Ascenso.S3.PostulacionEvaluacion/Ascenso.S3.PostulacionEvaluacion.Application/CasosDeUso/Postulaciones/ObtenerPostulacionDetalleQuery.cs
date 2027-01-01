using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Consulta el detalle de una postulación con aislamiento horizontal entre postulantes
/// y autorización a nivel de campo sobre DatosSocioeconomicos (HU-01.1 E5, E8, E9).
/// </summary>
public sealed record ObtenerPostulacionDetalleQuery(
    ActorActual Actor,
    Guid PostulacionId,
    Guid? CorrelationId = null) : IRequest<PostulacionDto>;

public sealed class ObtenerPostulacionDetalleHandler : IRequestHandler<ObtenerPostulacionDetalleQuery, PostulacionDto>
{
    private readonly IPostulacionRepository _postulacionRepo;
    private readonly IRegistroAuditoriaAccesoDenegado _auditoriaAccesoDenegado;
    private readonly IRelojNegocio _reloj;
    private readonly ILogger<ObtenerPostulacionDetalleHandler> _logger;

    public ObtenerPostulacionDetalleHandler(
        IPostulacionRepository postulacionRepo,
        IRegistroAuditoriaAccesoDenegado auditoriaAccesoDenegado,
        IRelojNegocio reloj,
        ILogger<ObtenerPostulacionDetalleHandler> logger)
    {
        _postulacionRepo = postulacionRepo;
        _auditoriaAccesoDenegado = auditoriaAccesoDenegado;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<PostulacionDto> Handle(
        ObtenerPostulacionDetalleQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionCiclos.ValidarAutenticado(request.Actor);

        var postulacion = await _postulacionRepo.ObtenerPorIdAsync(request.PostulacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "La postulación no existe.",
                "POSTULACION_NO_ENCONTRADA");

        var ahoraUtc = _reloj.AhoraUtc;
        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty
            ? corr
            : Guid.NewGuid();

        if (PoliticaAutorizacionPostulaciones.EsPostulante(request.Actor))
        {
            if (postulacion.PostulanteId != request.Actor.UsuarioId)
            {
                await RegistrarIntentoIndebidoAsync(
                    request.Actor,
                    postulacion.Id,
                    "CONSULTAR_DETALLE",
                    "Intento de acceso horizontal a la postulación de otro postulante.",
                    correlationId,
                    ahoraUtc,
                    cancellationToken);

                throw new ExcepcionDeDominio(
                    "No tienes permiso para consultar esta postulación.",
                    "ACCESO_DENEGADO_POSTULACION");
            }

            return PostulacionMapper.ADto(postulacion, incluirDatosSocioeconomicos: true);
        }

        if (PoliticaAutorizacionPostulaciones.EsEvaluador(request.Actor))
        {
            postulacion.ExigirSinConflicto(request.Actor.UsuarioId);
            var asignado = postulacion.TieneEvaluadorAsignado(request.Actor.UsuarioId);
            if (!asignado)
            {
                await RegistrarIntentoIndebidoAsync(
                    request.Actor,
                    postulacion.Id,
                    "CONSULTAR_DATOS_SOCIOECONOMICOS",
                    "Evaluador no asignado a la postulación intentó consultar el detalle.",
                    correlationId,
                    ahoraUtc,
                    cancellationToken);
            }

            return PostulacionMapper.ADto(postulacion, incluirDatosSocioeconomicos: asignado);
        }

        if (PoliticaAutorizacionCiclos.EsCoordinador(request.Actor))
        {
            if (!PoliticaAutorizacionCiclos.EsCoordinadorDePrograma(request.Actor, postulacion.ProgramaId))
            {
                await RegistrarIntentoIndebidoAsync(
                    request.Actor,
                    postulacion.Id,
                    "CONSULTAR_DETALLE",
                    "Coordinador sin acceso al programa intentó consultar la postulación.",
                    correlationId,
                    ahoraUtc,
                    cancellationToken);

                throw new ExcepcionDeDominio(
                    "No tienes permiso para consultar postulaciones de este programa.",
                    "ACCESO_DENEGADO_POSTULACION");
            }

            return PostulacionMapper.ADto(postulacion, incluirDatosSocioeconomicos: true);
        }

        if (PoliticaAutorizacionPostulaciones.EsAdminFinanciero(request.Actor))
        {
            return PostulacionMapper.ADto(postulacion, incluirDatosSocioeconomicos: false);
        }

        await RegistrarIntentoIndebidoAsync(
            request.Actor,
            postulacion.Id,
            "CONSULTAR_DETALLE",
            "Rol sin permisos intentó consultar el detalle de la postulación.",
            correlationId,
            ahoraUtc,
            cancellationToken);

        throw new ExcepcionDeDominio(
            "No tienes permiso para consultar esta postulación.",
            "ACCESO_DENEGADO_POSTULACION");
    }

    private async Task RegistrarIntentoIndebidoAsync(
        ActorActual actor,
        Guid postulacionId,
        string accion,
        string motivo,
        Guid correlationId,
        DateTimeOffset ahoraUtc,
        CancellationToken cancellationToken)
    {
        _logger.LogWarning(
            "Acceso denegado/restringido: actor {ActorUsuarioId} ({ActorRol}) ejecutó {Accion} sobre postulación {PostulacionId}. Motivo={Motivo}. CorrelationId={CorrelationId}",
            actor.UsuarioId,
            actor.Rol,
            accion,
            postulacionId,
            motivo,
            correlationId);

        await _auditoriaAccesoDenegado.RegistrarAsync(
            new EntradaAuditoriaAccesoDenegado(
                ActorUsuarioId: actor.UsuarioId,
                ActorRol: actor.Rol,
                RecursoTipo: "POSTULACION",
                RecursoId: postulacionId,
                Accion: accion,
                Motivo: motivo,
                CorrelationId: correlationId,
                OcurridoEnUtc: ahoraUtc),
            cancellationToken);
    }
}
