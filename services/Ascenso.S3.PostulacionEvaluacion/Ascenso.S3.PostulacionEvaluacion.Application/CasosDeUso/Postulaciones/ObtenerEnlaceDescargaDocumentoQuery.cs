using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Genera un enlace temporal privado de corta vigencia para descargar un documento cargado (HU-03.1, ADR-06).
/// Autoriza únicamente al titular, coordinador del programa o evaluadores asignados y registra intentos indebidos (HU-03.1 E8).
/// </summary>
public sealed record ObtenerEnlaceDescargaDocumentoQuery(
    ActorActual Actor,
    Guid PostulacionId,
    Guid DocumentoId,
    Guid? CorrelationId = null) : IRequest<EnlaceDescargaDocumentoDto>;

public sealed class ObtenerEnlaceDescargaDocumentoHandler
    : IRequestHandler<ObtenerEnlaceDescargaDocumentoQuery, EnlaceDescargaDocumentoDto>
{
    public static readonly TimeSpan VigenciaEnlacePorDefecto = TimeSpan.FromMinutes(5);

    private readonly IPostulacionRepository _postulacionRepo;
    private readonly IAlmacenamientoArchivos _almacenamiento;
    private readonly IRegistroAuditoriaAccesoDenegado _auditoriaAccesoDenegado;
    private readonly IRelojNegocio _reloj;
    private readonly ILogger<ObtenerEnlaceDescargaDocumentoHandler> _logger;

    public ObtenerEnlaceDescargaDocumentoHandler(
        IPostulacionRepository postulacionRepo,
        IAlmacenamientoArchivos almacenamiento,
        IRegistroAuditoriaAccesoDenegado auditoriaAccesoDenegado,
        IRelojNegocio reloj,
        ILogger<ObtenerEnlaceDescargaDocumentoHandler> logger)
    {
        _postulacionRepo = postulacionRepo;
        _almacenamiento = almacenamiento;
        _auditoriaAccesoDenegado = auditoriaAccesoDenegado;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<EnlaceDescargaDocumentoDto> Handle(
        ObtenerEnlaceDescargaDocumentoQuery request,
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
                ? "Intento de descarga horizontal de documento perteneciente a otro postulante."
                : "Usuario sin asignación ni permiso sobre el programa intentó descargar un documento de la postulación.";

            _logger.LogWarning(
                "Acceso denegado a descarga: actor {ActorUsuarioId} ({ActorRol}) intentó descargar documento {DocumentoId} de postulación {PostulacionId}. CorrelationId={CorrelationId}",
                request.Actor.UsuarioId,
                request.Actor.Rol,
                request.DocumentoId,
                postulacion.Id,
                correlationId);

            await _auditoriaAccesoDenegado.RegistrarAsync(
                new EntradaAuditoriaAccesoDenegado(
                    ActorUsuarioId: request.Actor.UsuarioId,
                    ActorRol: request.Actor.Rol,
                    RecursoTipo: "DOCUMENTO_POSTULACION",
                    RecursoId: postulacion.Id,
                    Accion: "DESCARGAR_DOCUMENTO",
                    Motivo: motivoAuditoria,
                    CorrelationId: correlationId,
                    OcurridoEnUtc: ahoraUtc),
                cancellationToken);

            throw new ExcepcionDeDominio(
                "No tienes permiso para descargar documentos de esta postulación.",
                codigoError);
        }

        var documento = postulacion.Documentos.FirstOrDefault(d => d.Id == request.DocumentoId)
            ?? throw new ExcepcionDeDominio(
                "El documento indicado no pertenece a esta postulación.",
                "DOCUMENTO_NO_ENCONTRADO");

        if (documento.Referencia is null)
        {
            throw new ExcepcionDeDominio(
                "El documento aún no tiene un archivo cargado.",
                "DOCUMENTO_SIN_ARCHIVO");
        }

        var enlace = await _almacenamiento.GenerarEnlaceTemporalAsync(
            documento.Referencia,
            VigenciaEnlacePorDefecto,
            cancellationToken);

        return new EnlaceDescargaDocumentoDto(
            PostulacionId: postulacion.Id,
            DocumentoId: documento.Id,
            NombreDocumento: documento.Nombre,
            NombreArchivoOriginal: documento.NombreArchivoOriginal,
            UrlTemporal: enlace.UrlTemporal,
            ExpiraEnUtc: enlace.ExpiraEnUtc);
    }
}
