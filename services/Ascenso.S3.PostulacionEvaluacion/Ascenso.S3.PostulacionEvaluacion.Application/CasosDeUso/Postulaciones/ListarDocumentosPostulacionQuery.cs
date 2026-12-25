using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Lista los documentos de soporte de una postulación con su estado, motivo de rechazo, fecha límite e indicador de completitud (HU-03.1, HU-03.2).
/// Autoriza únicamente al titular, al coordinador del programa o a los evaluadores asignados, registrando auditoría ante intentos indebidos (HU-03.1 E8).
/// </summary>
public sealed record ListarDocumentosPostulacionQuery(
    ActorActual Actor,
    Guid PostulacionId,
    Guid? CorrelationId = null) : IRequest<ListaDocumentosPostulacionDto>;

public sealed class ListarDocumentosPostulacionHandler
    : IRequestHandler<ListarDocumentosPostulacionQuery, ListaDocumentosPostulacionDto>
{
    private readonly IPostulacionRepository _postulacionRepo;
    private readonly IRegistroAuditoriaAccesoDenegado _auditoriaAccesoDenegado;
    private readonly IRelojNegocio _reloj;
    private readonly ILogger<ListarDocumentosPostulacionHandler> _logger;

    public ListarDocumentosPostulacionHandler(
        IPostulacionRepository postulacionRepo,
        IRegistroAuditoriaAccesoDenegado auditoriaAccesoDenegado,
        IRelojNegocio reloj,
        ILogger<ListarDocumentosPostulacionHandler> logger)
    {
        _postulacionRepo = postulacionRepo;
        _auditoriaAccesoDenegado = auditoriaAccesoDenegado;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<ListaDocumentosPostulacionDto> Handle(
        ListarDocumentosPostulacionQuery request,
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

        if (!PoliticaAutorizacionPostulaciones.PuedeAccederADocumentos(request.Actor, postulacion))
        {
            var esPostulanteAjeno = PoliticaAutorizacionPostulaciones.EsPostulante(request.Actor);
            var codigoError = esPostulanteAjeno
                ? "ACCESO_DENEGADO_POSTULACION"
                : "ACCESO_DENEGADO_DOCUMENTOS";
            var motivoAuditoria = esPostulanteAjeno
                ? "Intento de acceso horizontal a los documentos de otro postulante."
                : "Usuario sin asignación ni permiso sobre el programa intentó listar documentos de la postulación.";

            _logger.LogWarning(
                "Acceso denegado a documentos: actor {ActorUsuarioId} ({ActorRol}) intentó listar documentos de postulación {PostulacionId}. CorrelationId={CorrelationId}",
                request.Actor.UsuarioId,
                request.Actor.Rol,
                postulacion.Id,
                correlationId);

            await _auditoriaAccesoDenegado.RegistrarAsync(
                new EntradaAuditoriaAccesoDenegado(
                    ActorUsuarioId: request.Actor.UsuarioId,
                    ActorRol: request.Actor.Rol,
                    RecursoTipo: "DOCUMENTO_POSTULACION",
                    RecursoId: postulacion.Id,
                    Accion: "LISTAR_DOCUMENTOS",
                    Motivo: motivoAuditoria,
                    CorrelationId: correlationId,
                    OcurridoEnUtc: ahoraUtc),
                cancellationToken);

            throw new ExcepcionDeDominio(
                "No tienes permiso para consultar los documentos de esta postulación.",
                codigoError);
        }

        var faltantes = postulacion.ObtenerDocumentosObligatoriosPendientes()
            .Select(d => d.Nombre)
            .ToArray();

        return new ListaDocumentosPostulacionDto(
            PostulacionId: postulacion.Id,
            EstadoPostulacion: postulacion.Estado,
            Completa: postulacion.TieneDocumentosObligatoriosCompletos,
            FaltantesObligatorios: faltantes,
            MensajeEstado: PostulacionMapper.ConstruirMensajeCompletitud(faltantes),
            Documentos: postulacion.Documentos
                .Select(PostulacionMapper.ADocumentoDto)
                .ToArray());
    }
}
