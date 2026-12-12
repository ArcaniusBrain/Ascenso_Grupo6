using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Retira voluntariamente una postulación propia en estado Recibida o EnVerificacion con confirmación explícita (HU-05.1).
/// Si Confirmado == false, conserva el estado actual intacto sin persistir cambios (E3).
/// Si un postulante distinto al titular intenta retirar, registra auditoría append-only + log estructurado y lanza 403 (E7).
/// </summary>
public sealed record RetirarPostulacionCommand(
    ActorActual Actor,
    Guid PostulacionId,
    bool Confirmado,
    string? Justificacion = null,
    Guid? CorrelationId = null) : IRequest<RetiroPostulacionResultadoDto>;

public sealed class RetirarPostulacionHandler : IRequestHandler<RetirarPostulacionCommand, RetiroPostulacionResultadoDto>
{
    public const string ServicioOrigen = "Ascenso.S3.PostulacionEvaluacion";

    private readonly IPostulacionRepository _postulacionRepo;
    private readonly IUnidadAtomicaPostulacionEvaluacion _unidadAtomica;
    private readonly IRegistroAuditoriaAccesoDenegado _auditoriaAccesoDenegado;
    private readonly IRelojNegocio _reloj;
    private readonly ILogger<RetirarPostulacionHandler> _logger;

    public RetirarPostulacionHandler(
        IPostulacionRepository postulacionRepo,
        IUnidadAtomicaPostulacionEvaluacion unidadAtomica,
        IRegistroAuditoriaAccesoDenegado auditoriaAccesoDenegado,
        IRelojNegocio reloj,
        ILogger<RetirarPostulacionHandler> logger)
    {
        _postulacionRepo = postulacionRepo;
        _unidadAtomica = unidadAtomica;
        _auditoriaAccesoDenegado = auditoriaAccesoDenegado;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<RetiroPostulacionResultadoDto> Handle(
        RetirarPostulacionCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionPostulaciones.ExigirPostulante(
            request.Actor,
            "ACCESO_DENEGADO_RETIRO",
            "Solo el postulante titular puede retirar su postulación.");

        var postulacion = await _postulacionRepo.ObtenerPorIdAsync(request.PostulacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "La postulación no existe.",
                "POSTULACION_NO_ENCONTRADA");

        var ahoraUtc = _reloj.AhoraUtc;
        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty
            ? corr
            : Guid.NewGuid();

        if (postulacion.PostulanteId != request.Actor.UsuarioId)
        {
            _logger.LogWarning(
                "Acceso denegado: postulante {ActorUsuarioId} intentó retirar la postulación ajena {PostulacionId}. CorrelationId={CorrelationId}",
                request.Actor.UsuarioId,
                postulacion.Id,
                correlationId);

            await _auditoriaAccesoDenegado.RegistrarAsync(
                new EntradaAuditoriaAccesoDenegado(
                    ActorUsuarioId: request.Actor.UsuarioId,
                    ActorRol: request.Actor.Rol,
                    RecursoTipo: "POSTULACION",
                    RecursoId: postulacion.Id,
                    Accion: "RETIRAR",
                    Motivo: "Intento de retiro sobre postulación perteneciente a otro postulante.",
                    CorrelationId: correlationId,
                    OcurridoEnUtc: ahoraUtc),
                cancellationToken);

            throw new ExcepcionDeDominio(
                "No tienes permiso para retirar esta postulación.",
                "ACCESO_DENEGADO_RETIRO");
        }

        // HU-05.1 E3: cancelación de confirmación conserva el estado actual intacto sin registrar retiro.
        if (!request.Confirmado)
        {
            return new RetiroPostulacionResultadoDto(
                Id: postulacion.Id,
                Estado: postulacion.Estado,
                FechaRetiroUtc: postulacion.FechaRetiroUtc,
                MotivoRetiro: postulacion.MotivoRetiro,
                CorrelationId: correlationId,
                Version: postulacion.Version,
                RetiroEjecutado: false);
        }

        await _unidadAtomica.ConfirmarConDecisionAsync(_ =>
        {
            var estadoAnterior = postulacion.Estado;
            postulacion.RetirarVoluntariamente(request.Actor.UsuarioId, request.Justificacion, ahoraUtc);

            var justificacionDecision = !string.IsNullOrWhiteSpace(request.Justificacion) &&
                                        request.Justificacion.Trim().Length >= 3
                ? request.Justificacion.Trim()
                : "Retiro voluntario confirmado por el postulante.";

            var registro = RegistroDecision.Crear(
                tipo: TipoDecision.RETIRO,
                sujeto: SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, postulacion.Id),
                actor: ActorDecision.Usuario(request.Actor.UsuarioId, request.Actor.Rol),
                ocurridoEnUtc: ahoraUtc,
                justificacionTexto: justificacionDecision,
                servicioOrigen: ServicioOrigen,
                correlationId: correlationId,
                programaId: postulacion.ProgramaId,
                propietarioUsuarioId: postulacion.PostulanteId,
                estadoAnterior: estadoAnterior.ToString(),
                estadoNuevo: postulacion.Estado.ToString());

            return Task.FromResult(registro);
        }, cancellationToken);

        return new RetiroPostulacionResultadoDto(
            Id: postulacion.Id,
            Estado: postulacion.Estado,
            FechaRetiroUtc: postulacion.FechaRetiroUtc,
            MotivoRetiro: postulacion.MotivoRetiro,
            CorrelationId: correlationId,
            Version: postulacion.Version,
            RetiroEjecutado: true);
    }
}
