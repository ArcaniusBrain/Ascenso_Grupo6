using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Anula un resultado NoElegible con justificación obligatoria, transicionando la postulación a EnEvaluacion (HU-04.2, ADR-12).
/// Operación exclusiva del coordinador asignado al programa; persiste RegistroDecision inmutable ANULACION_NO_ELEGIBLE.
/// </summary>
public sealed record AnularNoElegibleCommand(
    ActorActual Actor,
    Guid PostulacionId,
    string? Justificacion,
    Guid? CorrelationId = null) : IRequest<AnulacionNoElegibleResultadoDto>;

public sealed class AnularNoElegibleHandler : IRequestHandler<AnularNoElegibleCommand, AnulacionNoElegibleResultadoDto>
{
    public const string ServicioOrigen = "Ascenso.S3.PostulacionEvaluacion";

    private readonly IPostulacionRepository _postulacionRepo;
    private readonly IUnidadAtomicaPostulacionEvaluacion _unidadAtomica;
    private readonly IRelojNegocio _reloj;

    public AnularNoElegibleHandler(
        IPostulacionRepository postulacionRepo,
        IUnidadAtomicaPostulacionEvaluacion unidadAtomica,
        IRelojNegocio reloj)
    {
        _postulacionRepo = postulacionRepo;
        _unidadAtomica = unidadAtomica;
        _reloj = reloj;
    }

    public async Task<AnulacionNoElegibleResultadoDto> Handle(
        AnularNoElegibleCommand request,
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

        await _unidadAtomica.ConfirmarConDecisionAsync(_ =>
        {
            var estadoAnterior = postulacion.Estado;
            postulacion.AnularNoElegible(request.Actor.UsuarioId, request.Justificacion, ahoraUtc);

            var registro = RegistroDecision.Crear(
                tipo: TipoDecision.ANULACION_NO_ELEGIBLE,
                sujeto: SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, postulacion.Id),
                actor: ActorDecision.Usuario(request.Actor.UsuarioId, request.Actor.Rol),
                ocurridoEnUtc: ahoraUtc,
                justificacionTexto: request.Justificacion!.Trim(),
                servicioOrigen: ServicioOrigen,
                correlationId: correlationId,
                programaId: postulacion.ProgramaId,
                propietarioUsuarioId: postulacion.PostulanteId,
                estadoAnterior: estadoAnterior.ToString(),
                estadoNuevo: postulacion.Estado.ToString());

            return Task.FromResult(registro);
        }, cancellationToken);

        return new AnulacionNoElegibleResultadoDto(
            PostulacionId: postulacion.Id,
            Estado: postulacion.Estado,
            CorrelationId: correlationId,
            Version: postulacion.Version);
    }
}
