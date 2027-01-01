using System.Text.Json;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Domain.ValueObjects;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Ejecuta la verificación automática de elegibilidad de una postulación sobre CopiaPerfil,
/// criterios del ciclo, restricciones de S2 (C17) y promedio certificado (C5, R35, HU-04.1).
/// </summary>
public sealed record VerificarElegibilidadCommand(
    ActorActual Actor,
    Guid PostulacionId,
    Guid? CorrelationId = null) : IRequest<VerificacionElegibilidadResultadoDto>;

public sealed class VerificarElegibilidadHandler
    : IRequestHandler<VerificarElegibilidadCommand, VerificacionElegibilidadResultadoDto>
{
    public const string ServicioOrigen = "Ascenso.S3.PostulacionEvaluacion";

    private readonly IPostulacionRepository _postulacionRepo;
    private readonly ICicloPostulacionRepository _cicloRepo;
    private readonly IConsultorCatalogoS2 _catalogoS2;
    private readonly IFuenteAcademicaS3 _fuenteAcademica;
    private readonly IUnidadAtomicaPostulacionEvaluacion _unidadAtomica;
    private readonly IRelojNegocio _reloj;
    private readonly VerificadorElegibilidad _verificador;

    public VerificarElegibilidadHandler(
        IPostulacionRepository postulacionRepo,
        ICicloPostulacionRepository cicloRepo,
        IConsultorCatalogoS2 catalogoS2,
        IFuenteAcademicaS3 fuenteAcademica,
        IUnidadAtomicaPostulacionEvaluacion unidadAtomica,
        IRelojNegocio reloj,
        VerificadorElegibilidad? verificador = null)
    {
        _postulacionRepo = postulacionRepo;
        _cicloRepo = cicloRepo;
        _catalogoS2 = catalogoS2;
        _fuenteAcademica = fuenteAcademica;
        _unidadAtomica = unidadAtomica;
        _reloj = reloj;
        _verificador = verificador ?? new VerificadorElegibilidad();
    }

    public async Task<VerificacionElegibilidadResultadoDto> Handle(
        VerificarElegibilidadCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAutorizacionCiclos.ValidarAutenticado(request.Actor);

        var postulacion = await _postulacionRepo.ObtenerPorIdAsync(request.PostulacionId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "La postulación no existe.",
                "POSTULACION_NO_ENCONTRADA");

        var autorizado = PoliticaAutorizacionPostulaciones.EsSistema(request.Actor)
            || PoliticaAutorizacionCiclos.EsCoordinadorDePrograma(request.Actor, postulacion.ProgramaId)
            || (PoliticaAutorizacionPostulaciones.EsPostulante(request.Actor)
                && postulacion.PostulanteId == request.Actor.UsuarioId);

        if (!autorizado)
        {
            throw new ExcepcionDeDominio(
                "No tienes permiso para verificar la elegibilidad de esta postulación.",
                "ACCESO_DENEGADO_VERIFICACION");
        }

        if (PoliticaAutorizacionCiclos.EsCoordinador(request.Actor))
            postulacion.ExigirSinConflicto(request.Actor.UsuarioId, decision: true);

        var ahoraUtc = _reloj.AhoraUtc;
        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty
            ? corr
            : Guid.NewGuid();

        var transicionoAEnVerificacion = false;
        if (postulacion.Estado == EstadoPostulacion.Recibida)
        {
            postulacion.IniciarVerificacionSiCompleta(ahoraUtc);
            transicionoAEnVerificacion = true;
        }

        if (postulacion.Estado != EstadoPostulacion.EnVerificacion)
        {
            throw new ExcepcionDeDominio(
                $"Solo se puede verificar la elegibilidad cuando la postulación está en estado EnVerificacion (estado actual: {postulacion.Estado}).",
                "TRANSICION_POSTULACION_INVALIDA");
        }

        var ciclo = await _cicloRepo.ObtenerPorIdAsync(postulacion.CicloId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "El ciclo de postulación no existe.",
                "CICLO_NO_ENCONTRADO");

        var programa = await _catalogoS2.ObtenerProgramaAsync(postulacion.ProgramaId, cancellationToken);
        var universidad = await _catalogoS2.ObtenerUniversidadAliadaAsync(
            postulacion.CopiaPerfil.UniversidadId,
            postulacion.CodigoPeriodo.Valor,
            cancellationToken);

        var restricciones = new RestriccionesProgramaS2(
            UniversidadesElegibles: programa?.UniversidadesPermitidas ?? [],
            CarrerasElegibles: programa?.CarrerasPermitidas ?? [],
            UniversidadAliadaActiva: universidad is not null && universidad.Activa);

        var promedioCertificado = await _fuenteAcademica.ObtenerPromedioAsync(
            postulacion.PostulanteId,
            postulacion.CopiaPerfil.UniversidadId,
            postulacion.CodigoPeriodo.Valor,
            cancellationToken);

        var resultado = _verificador.Evaluar(new ContextoVerificacionElegibilidad(
            postulacion.CopiaPerfil,
            ciclo.Criterios,
            restricciones,
            promedioCertificado));

        if (resultado.PendientePromedio)
        {
            if (transicionoAEnVerificacion)
            {
                await _postulacionRepo.GuardarCambiosAsync(cancellationToken);
            }

            return new VerificacionElegibilidadResultadoDto(
                PostulacionId: postulacion.Id,
                Estado: postulacion.Estado,
                Elegible: false,
                PendientePromedio: true,
                MotivoNoElegibilidad: null,
                ViaEntradaPromedio: resultado.ViaEntradaPromedio,
                OrigenPromedio: resultado.OrigenPromedio,
                MensajeInformativo: resultado.MensajeInformativo,
                CorrelationId: correlationId,
                Version: postulacion.Version);
        }

        if (resultado.EsElegible)
        {
            postulacion.RegistrarVerificacion(resultado, ahoraUtc);
            await _postulacionRepo.GuardarCambiosAsync(cancellationToken);

            return new VerificacionElegibilidadResultadoDto(
                PostulacionId: postulacion.Id,
                Estado: postulacion.Estado,
                Elegible: true,
                PendientePromedio: false,
                MotivoNoElegibilidad: null,
                ViaEntradaPromedio: resultado.ViaEntradaPromedio,
                OrigenPromedio: resultado.OrigenPromedio,
                MensajeInformativo: null,
                CorrelationId: correlationId,
                Version: postulacion.Version);
        }

        await _unidadAtomica.ConfirmarConDecisionAsync(_ =>
        {
            var estadoAnterior = postulacion.Estado;
            postulacion.RegistrarVerificacion(resultado, ahoraUtc);

            var datosJson = JsonSerializer.Serialize(new
            {
                criteriosIncumplidos = postulacion.MotivoNoElegibilidad!.CriteriosIncumplidos,
                via_entrada = resultado.ViaEntradaPromedio.ToString(),
                origen_promedio = resultado.OrigenPromedio
            });

            var registro = RegistroDecision.CrearAutomatica(
                tipo: TipoDecision.NO_ELEGIBLE,
                sujeto: SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, postulacion.Id),
                ocurridoEnUtc: ahoraUtc,
                justificacionAutomatica: postulacion.MotivoNoElegibilidad!.Resumen,
                servicioOrigen: ServicioOrigen,
                correlationId: correlationId,
                programaId: postulacion.ProgramaId,
                propietarioUsuarioId: postulacion.PostulanteId,
                estadoAnterior: estadoAnterior.ToString(),
                estadoNuevo: postulacion.Estado.ToString(),
                datosJson: datosJson,
                rolSistema: "VerificadorElegibilidad");

            return Task.FromResult(registro);
        }, cancellationToken);

        return new VerificacionElegibilidadResultadoDto(
            PostulacionId: postulacion.Id,
            Estado: postulacion.Estado,
            Elegible: false,
            PendientePromedio: false,
            MotivoNoElegibilidad: PostulacionMapper.AMotivoDto(postulacion.MotivoNoElegibilidad!),
            ViaEntradaPromedio: resultado.ViaEntradaPromedio,
            OrigenPromedio: resultado.OrigenPromedio,
            MensajeInformativo: null,
            CorrelationId: correlationId,
            Version: postulacion.Version);
    }
}
