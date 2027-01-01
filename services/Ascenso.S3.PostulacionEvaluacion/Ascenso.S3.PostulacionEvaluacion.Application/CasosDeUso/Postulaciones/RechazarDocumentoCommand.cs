using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Rechaza un documento cargado en estado Recibida con motivo obligatorio y fecha límite de resubida en UTC-4 (HU-03.2, R20, ADR-12).
/// Solo el coordinador asignado al programa puede ejecutar esta acción; cada rechazo genera un RegistroDecision inmutable append-only.
/// </summary>
public sealed record RechazarDocumentoCommand(
    ActorActual Actor,
    Guid PostulacionId,
    Guid DocumentoId,
    string? Motivo,
    DateOnly FechaLimiteResubida,
    Guid? CorrelationId = null) : IRequest<RechazoDocumentoResultadoDto>;

public sealed class RechazarDocumentoHandler : IRequestHandler<RechazarDocumentoCommand, RechazoDocumentoResultadoDto>
{
    public const string ServicioOrigen = "Ascenso.S3.PostulacionEvaluacion";

    private readonly IPostulacionRepository _postulacionRepo;
    private readonly IUnidadAtomicaPostulacionEvaluacion _unidadAtomica;
    private readonly IRelojNegocio _reloj;

    public RechazarDocumentoHandler(
        IPostulacionRepository postulacionRepo,
        IUnidadAtomicaPostulacionEvaluacion unidadAtomica,
        IRelojNegocio reloj)
    {
        _postulacionRepo = postulacionRepo;
        _unidadAtomica = unidadAtomica;
        _reloj = reloj;
    }

    public async Task<RechazoDocumentoResultadoDto> Handle(
        RechazarDocumentoCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionCiclos.ValidarAutenticado(request.Actor);

        var postulacion = await _postulacionRepo.ObtenerPorIdAsync(request.PostulacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "La postulación no existe.",
                "POSTULACION_NO_ENCONTRADA");

        PoliticaAutorizacionCiclos.ExigirCoordinadorDePrograma(request.Actor, postulacion.ProgramaId);
        postulacion.ExigirSinConflicto(request.Actor.UsuarioId, decision: true);

        var ahoraUtc = _reloj.AhoraUtc;
        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty
            ? corr
            : Guid.NewGuid();

        DocumentoCargado? documentoRechazado = null;

        await _unidadAtomica.ConfirmarConDecisionAsync(_ =>
        {
            var estadoAnterior = postulacion.Estado;
            var fechaLimite = new FechaLimite(request.FechaLimiteResubida);

            documentoRechazado = postulacion.RechazarDocumento(
                request.DocumentoId,
                request.Motivo,
                fechaLimite,
                request.Actor.UsuarioId,
                ahoraUtc);

            var datosJson = JsonSerializer.Serialize(new
            {
                documentoId = documentoRechazado.Id,
                nombreDocumento = documentoRechazado.Nombre,
                fechaLimiteResubida = fechaLimite.Fecha.ToString("yyyy-MM-dd")
            });

            var registro = RegistroDecision.Crear(
                tipo: TipoDecision.DOCUMENTO_RECHAZADO,
                sujeto: SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, postulacion.Id),
                actor: ActorDecision.Usuario(request.Actor.UsuarioId, request.Actor.Rol),
                ocurridoEnUtc: ahoraUtc,
                justificacionTexto: documentoRechazado.MotivoRechazo!.Texto,
                servicioOrigen: ServicioOrigen,
                correlationId: correlationId,
                programaId: postulacion.ProgramaId,
                propietarioUsuarioId: postulacion.PostulanteId,
                estadoAnterior: estadoAnterior.ToString(),
                estadoNuevo: postulacion.Estado.ToString(),
                datosJson: datosJson);

            return Task.FromResult(registro);
        }, cancellationToken);

        return new RechazoDocumentoResultadoDto(
            PostulacionId: postulacion.Id,
            EstadoPostulacion: postulacion.Estado,
            Documento: PostulacionMapper.ADocumentoDto(documentoRechazado!),
            CorrelationId: correlationId,
            Version: postulacion.Version);
    }
}
