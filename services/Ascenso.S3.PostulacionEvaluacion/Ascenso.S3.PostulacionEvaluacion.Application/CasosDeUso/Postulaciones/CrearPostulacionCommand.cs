using Ascenso.Contracts.Eventos;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulantes;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using MediatR;

namespace Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Postulaciones;

/// <summary>
/// Crea una nueva postulación en estado Recibida tras verificar perfil completo, ventana abierta,
/// programa y universidad aliada en S2, prevención de doble beneficio en S4 (fail closed, R39)
/// y persiste atómicamente Postulacion + RegistroDecision (POSTULACION_RECIBIDA) + Outbox (ADR-12).
/// </summary>
public sealed record CrearPostulacionCommand(
    ActorActual Actor,
    Guid CicloId,
    Guid? CorrelationId = null) : IRequest<PostulacionDto>;

public sealed class CrearPostulacionHandler : IRequestHandler<CrearPostulacionCommand, PostulacionDto>
{
    public const string ServicioOrigen = "Ascenso.S3.PostulacionEvaluacion";
    public const string CodigoServicioBeneficiosNoDisponible = "SERVICIO_BENEFICIOS_NO_DISPONIBLE";

    /// <summary>Evento para el reporte institucional de S6 (RF-34, HU-34.1).</summary>
    public const string NombreEventoIntegracion = "PostulacionRecibida.v1";

    private readonly IPostulanteRepository _postulanteRepo;
    private readonly ICicloPostulacionRepository _cicloRepo;
    private readonly IPostulacionRepository _postulacionRepo;
    private readonly IConsultorCatalogoS2 _catalogoS2;
    private readonly IConsultaBeneficiosPersona _consultaBeneficios;
    private readonly IUnidadAtomicaPostulacionEvaluacion _unidadAtomica;
    private readonly IRelojNegocio _reloj;
    private readonly IEscritorOutboxPostulacionEvaluacion? _outbox;

    public CrearPostulacionHandler(
        IPostulanteRepository postulanteRepo,
        ICicloPostulacionRepository cicloRepo,
        IPostulacionRepository postulacionRepo,
        IConsultorCatalogoS2 catalogoS2,
        IConsultaBeneficiosPersona consultaBeneficios,
        IUnidadAtomicaPostulacionEvaluacion unidadAtomica,
        IRelojNegocio reloj,
        IEscritorOutboxPostulacionEvaluacion? outbox = null)
    {
        _postulanteRepo = postulanteRepo;
        _cicloRepo = cicloRepo;
        _postulacionRepo = postulacionRepo;
        _catalogoS2 = catalogoS2;
        _consultaBeneficios = consultaBeneficios;
        _unidadAtomica = unidadAtomica;
        _reloj = reloj;
        _outbox = outbox;
    }

    public async Task<PostulacionDto> Handle(CrearPostulacionCommand request, CancellationToken cancellationToken)
    {
        PoliticaAutorizacionPostulaciones.ExigirPostulante(
            request.Actor,
            "ACCESO_DENEGADO_POSTULACION",
            "Solo un postulante puede enviar una postulación.");

        var postulante = await _postulanteRepo.ObtenerPorIdAsync(request.Actor.UsuarioId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "Tu registro de postulante aún se está completando. Intenta nuevamente en unos segundos.",
                "POSTULANTE_COMPLETANDO_REGISTRO");

        if (!postulante.SeccionesCompletas)
        {
            throw new ExcepcionDeDominio(
                postulante.ObtenerMensajeFaltantesParaPostular()!,
                "PERFIL_INCOMPLETO");
        }

        var ciclo = await _cicloRepo.ObtenerPorIdAsync(request.CicloId, cancellationToken)
            ?? throw new ExcepcionDeDominio(
                "El ciclo de postulación no existe.",
                "CICLO_NO_ENCONTRADO");

        var postulacionesExistentes = await _postulacionRepo.ListarPorPostulanteAsync(postulante.Id, cancellationToken);
        if (postulacionesExistentes.Any(p => p.CicloId == request.CicloId && p.Estado != EstadoPostulacion.Retirada))
        {
            throw new ExcepcionDeDominio(
                "Ya tienes una postulación activa en esta convocatoria.",
                "POSTULACION_DUPLICADA_CICLO");
        }

        var universidadId = postulante.UniversidadId!.Value;
        var universidad = await _catalogoS2.ObtenerUniversidadAliadaAsync(
            universidadId,
            ciclo.CodigoPeriodo.Valor,
            cancellationToken);

        if (universidad is null || !universidad.Activa)
        {
            throw new ExcepcionDeDominio(
                ActualizarMiPerfilHandler.MensajeUniversidadNoAliada,
                "UNIVERSIDAD_NO_ALIADA");
        }

        var inicioInscripciones = universidad.InicioInscripciones
            ?? await _catalogoS2.ObtenerInicioInscripcionesUniversidadAsync(
                universidadId,
                ciclo.CodigoPeriodo.Valor,
                cancellationToken);

        var resultadoVentana = PoliticaVentanaPostulacion.Evaluar(ciclo, inicioInscripciones, _reloj);
        if (!resultadoVentana.AdmitePostulaciones)
        {
            throw new ExcepcionDeDominio(
                resultadoVentana.Mensaje ?? "La convocatoria no admite postulaciones en este momento.",
                resultadoVentana.CodigoEstado);
        }

        var programa = await _catalogoS2.ObtenerProgramaAsync(ciclo.ProgramaId, cancellationToken);
        if (programa is null || !programa.Activo)
        {
            throw new ExcepcionDeDominio(
                "El programa de becas asociado al ciclo no se encuentra disponible.",
                "PROGRAMA_NO_ENCONTRADO");
        }

        ResultadoBeneficiosPersonaS4 beneficiosS4;
        try
        {
            beneficiosS4 = await _consultaBeneficios.ConsultarBeneficiosVigentesAsync(
                postulante.Id,
                ciclo.CodigoPeriodo.Valor,
                cancellationToken);
        }
        catch (ExcepcionDeDominio)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            throw new ExcepcionDeDominio(
                "No fue posible comprobar tus beneficios vigentes en este momento. Intenta nuevamente más tarde.",
                CodigoServicioBeneficiosNoDisponible);
        }

        var contextoBeneficios = MapearContextoBeneficios(beneficiosS4);
        var programaDestino = new ProgramaDestinoEvaluacion(
            programa.ProgramaId,
            ciclo.CodigoPeriodo.Valor,
            programa.Alcance,
            programa.PermiteAcumulacion,
            programa.MontoPeriodo,
            programa.Moneda);

        var resultadoDobleBeneficio = PoliticaDobleBeneficio.Evaluar(
            programaDestino,
            contextoBeneficios,
            universidad.CostoMatriculaVigente);

        if (!resultadoDobleBeneficio.Permitido)
        {
            throw new ExcepcionDeDominio(
                resultadoDobleBeneficio.Mensaje!,
                resultadoDobleBeneficio.CodigoError!);
        }

        var ahoraUtc = _reloj.AhoraUtc;
        var correlationId = request.CorrelationId is { } corr && corr != Guid.Empty
            ? corr
            : Guid.NewGuid();

        var postulacion = Postulacion.Crear(postulante, ciclo, ahoraUtc);

        await _unidadAtomica.ConfirmarConDecisionAsync(async ct =>
        {
            await _postulacionRepo.AgregarAsync(postulacion, ct);

            // RF-34: universidad y carrera de la copia del perfil, sin cédula ni datos socioeconómicos.
            // Va en la misma transacción que la postulación y su RegistroDecision (ADR-12, ADR-13).
            if (_outbox is not null)
            {
                await _outbox.RegistrarEventoAsync(
                    Guid.NewGuid(),
                    NombreEventoIntegracion,
                    schemaVersion: 1,
                    new PostulacionRecibidaV1(
                        postulacion.Id,
                        postulacion.PostulanteId,
                        postulacion.ProgramaId,
                        ciclo.Id,
                        ciclo.CodigoPeriodo.Valor,
                        postulacion.CopiaPerfil.UniversidadId,
                        postulacion.CopiaPerfil.Carrera,
                        ahoraUtc),
                    correlationId,
                    causationId: correlationId,
                    occurredAtUtc: ahoraUtc,
                    ct: ct);
            }

            return RegistroDecision.Crear(
                tipo: TipoDecision.POSTULACION_RECIBIDA,
                sujeto: SujetoRef.DesdeGuid(TipoSujeto.POSTULACION, postulacion.Id),
                actor: ActorDecision.Usuario(request.Actor.UsuarioId, request.Actor.Rol),
                ocurridoEnUtc: ahoraUtc,
                justificacionTexto: "Postulación enviada por el postulante.",
                servicioOrigen: ServicioOrigen,
                correlationId: correlationId,
                programaId: postulacion.ProgramaId,
                propietarioUsuarioId: postulacion.PostulanteId,
                estadoAnterior: null,
                estadoNuevo: postulacion.Estado.ToString());
        }, cancellationToken);

        return PostulacionMapper.ADto(postulacion, incluirDatosSocioeconomicos: true, correlationId);
    }

    private static ContextoBeneficiosPostulante MapearContextoBeneficios(ResultadoBeneficiosPersonaS4 respuesta)
    {
        var lista = new List<BeneficioExistente>();

        if (respuesta.Beneficios is { Count: > 0 })
        {
            foreach (var b in respuesta.Beneficios)
            {
                if (!PoliticaDobleBeneficio.TryParseEstado(b.Estado, out var estado))
                {
                    continue;
                }

                lista.Add(new BeneficioExistente(
                    b.BecaId,
                    b.ProgramaId,
                    b.CodigoPeriodo,
                    PoliticaDobleBeneficio.ParseAlcance(b.Alcance),
                    b.MontoPeriodo,
                    b.Moneda,
                    estado));
            }
        }

        var detalleIncompleto = respuesta.DetalleIncompletoConBecaActiva
            || (respuesta.TieneBecaActiva && lista.Count == 0);

        return new ContextoBeneficiosPostulante(lista, detalleIncompleto);
    }
}
