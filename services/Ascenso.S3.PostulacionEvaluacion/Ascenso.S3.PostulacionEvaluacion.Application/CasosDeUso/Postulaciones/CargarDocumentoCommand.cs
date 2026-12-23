using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Sube o vuelve a subir un documento de soporte en el almacenamiento privado de la Fundación (HU-03.1, HU-03.2, ADR-06, ADR-17).
/// Solo el postulante titular puede ejecutar esta operación mientras la postulación esté en estado Recibida.
/// </summary>
public sealed record CargarDocumentoCommand(
    ActorActual Actor,
    Guid PostulacionId,
    Guid DocumentoId,
    string NombreArchivoOriginal,
    string? TipoMime,
    byte[] Contenido,
    Guid? CorrelationId = null) : IRequest<CargaDocumentoResultadoDto>;

public sealed class CargarDocumentoHandler : IRequestHandler<CargarDocumentoCommand, CargaDocumentoResultadoDto>
{
    public const string MensajeErrorAlmacenamiento = "No pudimos guardar el documento. Intenta de nuevo.";

    private readonly IPostulacionRepository _postulacionRepo;
    private readonly IAlmacenamientoArchivos _almacenamiento;
    private readonly IRegistroAuditoriaAccesoDenegado _auditoriaAccesoDenegado;
    private readonly IRelojNegocio _reloj;
    private readonly ILogger<CargarDocumentoHandler> _logger;

    public CargarDocumentoHandler(
        IPostulacionRepository postulacionRepo,
        IAlmacenamientoArchivos almacenamiento,
        IRegistroAuditoriaAccesoDenegado auditoriaAccesoDenegado,
        IRelojNegocio reloj,
        ILogger<CargarDocumentoHandler> logger)
    {
        _postulacionRepo = postulacionRepo;
        _almacenamiento = almacenamiento;
        _auditoriaAccesoDenegado = auditoriaAccesoDenegado;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<CargaDocumentoResultadoDto> Handle(
        CargarDocumentoCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionPostulaciones.ExigirPostulante(
            request.Actor,
            "ACCESO_DENEGADO_POSTULACION",
            "Solo el postulante titular puede cargar documentos en su postulación.");

        var postulacion = await _postulacionRepo.ObtenerPorIdAsync(request.PostulacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "La postulación no existe.",
                "POSTULACION_NO_ENCONTRADA");

        var ahoraUtc = _reloj.AhoraUtc;
        var hoyCaracas = _reloj.HoyCaracas;
        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty
            ? corr
            : Guid.NewGuid();

        if (postulacion.PostulanteId != request.Actor.UsuarioId)
        {
            await _auditoriaAccesoDenegado.RegistrarAsync(
                new EntradaAuditoriaAccesoDenegado(
                    ActorUsuarioId: request.Actor.UsuarioId,
                    ActorRol: request.Actor.Rol,
                    RecursoTipo: "DOCUMENTO_POSTULACION",
                    RecursoId: postulacion.Id,
                    Accion: "CARGAR_DOCUMENTO",
                    Motivo: "Intento de carga de documento sobre postulación perteneciente a otro postulante.",
                    CorrelationId: correlationId,
                    OcurridoEnUtc: ahoraUtc),
                cancellationToken);

            throw new ExcepcionDeDominio(
                "No tienes permiso para cargar documentos en esta postulación.",
                "ACCESO_DENEGADO_POSTULACION");
        }

        if (postulacion.Estado != EstadoPostulacion.Recibida)
        {
            throw new ExcepcionDeDominio(
                $"No se pueden cargar documentos cuando la postulación está en estado {postulacion.Estado}.",
                "ESTADO_NO_PERMITE_CARGA_DOCUMENTO");
        }

        if (!postulacion.Documentos.Any(d => d.Id == request.DocumentoId))
        {
            throw new ExcepcionDeDominio(
                "El documento indicado no pertenece a esta postulación.",
                "DOCUMENTO_NO_ENCONTRADO");
        }

        if (request.Contenido is null || request.Contenido.Length == 0)
        {
            throw new ExcepcionDeDominio(
                "El archivo del documento no puede estar vacío.",
                "DOCUMENTO_ARCHIVO_VACIO");
        }

        ReferenciaArchivo referencia;
        try
        {
            referencia = await _almacenamiento.GuardarAsync(
                new SolicitudGuardadoArchivo(
                    PostulacionId: postulacion.Id,
                    DocumentoId: request.DocumentoId,
                    NombreArchivoOriginal: request.NombreArchivoOriginal,
                    TipoMime: request.TipoMime,
                    Contenido: request.Contenido),
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Falla al guardar archivo de postulación {PostulacionId}, documento {DocumentoId}. CorrelationId={CorrelationId}",
                postulacion.Id,
                request.DocumentoId,
                correlationId);

            throw new ExcepcionDeDominio(
                MensajeErrorAlmacenamiento,
                "ERROR_ALMACENAMIENTO_DOCUMENTO");
        }

        var documento = postulacion.CargarDocumento(
            request.DocumentoId,
            referencia,
            request.NombreArchivoOriginal,
            request.TipoMime,
            request.Contenido.LongLength,
            hoyCaracas,
            ahoraUtc);

        await _postulacionRepo.GuardarCambiosAsync(cancellationToken);

        var faltantes = postulacion.ObtenerDocumentosObligatoriosPendientes()
            .Select(d => d.Nombre)
            .ToArray();

        return new CargaDocumentoResultadoDto(
            PostulacionId: postulacion.Id,
            EstadoPostulacion: postulacion.Estado,
            Completa: postulacion.TieneDocumentosObligatoriosCompletos,
            MensajeEstado: PostulacionMapper.ConstruirMensajeCompletitud(faltantes),
            Documento: PostulacionMapper.ADocumentoDto(documento),
            Version: postulacion.Version);
    }
}
