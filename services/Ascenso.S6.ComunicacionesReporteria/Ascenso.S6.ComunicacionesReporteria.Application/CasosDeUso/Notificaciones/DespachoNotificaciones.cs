using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using MediatR;

namespace Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;

public sealed record ResultadoDespachoNotificacionDto(
    int Creados,
    int Entregados,
    int Fallidos,
    int OmitidosPorIdempotencia,
    IReadOnlyList<Guid> RegistroEnvioIds);

public sealed record DespacharNotificacionHitoCommand(
    Guid ProgramaId,
    Guid DestinatarioId,
    string Hito,
    Guid SujetoId,
    PlantillaNotificacion Plantilla,
    int AnticipacionDias = 0,
    Guid? LoteId = null,
    bool DespacharInmediato = true,
    bool SoloCorreo = false) : IRequest<ResultadoDespachoNotificacionDto>;

public sealed class DespacharNotificacionHitoHandler
    : IRequestHandler<DespacharNotificacionHitoCommand, ResultadoDespachoNotificacionDto>
{
    private readonly IRepositorioNotificaciones _repositorio;
    private readonly IRepositorioCorrelacionNotificaciones _correlacion;
    private readonly IReadOnlyDictionary<CanalNotificacionTipo, ICanalNotificacion> _canales;
    private readonly IColaDespachoNotificaciones _cola;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public DespacharNotificacionHitoHandler(
        IRepositorioNotificaciones repositorio,
        IRepositorioCorrelacionNotificaciones correlacion,
        IEnumerable<ICanalNotificacion> canales,
        IColaDespachoNotificaciones cola,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _correlacion = correlacion;
        _canales = canales.ToDictionary(c => c.Canal);
        _cola = cola;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<ResultadoDespachoNotificacionDto> Handle(
        DespacharNotificacionHitoCommand request,
        CancellationToken cancellationToken)
    {
        var canalesActivos = await ResolverCanalesActivosAsync(request.ProgramaId, request.SoloCorreo, cancellationToken);
        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(request.DestinatarioId, cancellationToken);
        var hitoNormalizado = request.Hito.Trim().ToUpperInvariant();
        if (hitoNormalizado is AvisosComite.Asignacion or AvisosComite.Cierre)
            throw new ExcepcionDeDominio("El aviso de comité requiere un vínculo verificado.", "HITO_RESERVADO");
        var ahoraUtc = _reloj.AhoraUtc;

        var creados = 0;
        var entregados = 0;
        var fallidos = 0;
        var omitidos = 0;
        var ids = new List<Guid>();
        var porEncolar = new List<Guid>();

        foreach (var canal in canalesActivos)
        {
            var clave = new ClaveIdempotenciaEnvio(
                request.DestinatarioId,
                hitoNormalizado,
                request.AnticipacionDias,
                request.SujetoId,
                canal);

            if (await _repositorio.ExisteEnvioPorClaveAsync(clave, cancellationToken))
            {
                omitidos++;
                continue;
            }

            var direccion = ResolverDireccion(contacto, canal);
            var envio = RegistroEnvio.CrearPendiente(
                request.ProgramaId,
                request.DestinatarioId,
                direccion,
                hitoNormalizado,
                request.AnticipacionDias,
                request.SujetoId,
                canal,
                request.Plantilla.Asunto,
                request.Plantilla.Cuerpo,
                ahoraUtc,
                request.LoteId);

            await _repositorio.AgregarEnvioAsync(envio, cancellationToken);
            creados++;
            ids.Add(envio.Id);

            if (request.DespacharInmediato)
            {
                var estadoFinal = await EntregarEnvioAsync(envio, _canales, _reloj, cancellationToken);
                if (estadoFinal == EstadoEnvio.ENTREGADO)
                {
                    entregados++;
                }
                else
                {
                    fallidos++;
                }
            }
            else
            {
                porEncolar.Add(envio.Id);
            }
        }

        if (creados > 0)
        {
            await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);
        }

        if (porEncolar.Count > 0)
        {
            await _cola.EncolarEnviosAsync(porEncolar, cancellationToken);
        }

        return new ResultadoDespachoNotificacionDto(creados, entregados, fallidos, omitidos, ids);
    }

    private async Task<IReadOnlyList<CanalNotificacionTipo>> ResolverCanalesActivosAsync(
        Guid programaId,
        bool soloCorreo,
        CancellationToken ct)
    {
        if (soloCorreo || programaId == Guid.Empty)
        {
            return [CanalNotificacionTipo.Correo];
        }

        var config = await _repositorio.ObtenerConfiguracionPorProgramaAsync(programaId, ct);
        return config?.ObtenerCanalesActivos() ?? [CanalNotificacionTipo.Correo];
    }

    internal static string? ResolverDireccion(ContactoUsuarioNotificacion? contacto, CanalNotificacionTipo canal) =>
        canal switch
        {
            CanalNotificacionTipo.Correo => contacto?.Correo,
            CanalNotificacionTipo.Sms => contacto?.Telefono,
            _ => null
        };

    internal static async Task<EstadoEnvio> EntregarEnvioAsync(
        RegistroEnvio envio,
        IReadOnlyDictionary<CanalNotificacionTipo, ICanalNotificacion> canales,
        IRelojNegocio reloj,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(envio.DestinatarioDireccion))
        {
            envio.MarcarFallido($"No existe dirección registrada para el canal {envio.Canal}.", reloj.AhoraUtc);
            return envio.Estado;
        }

        if (!canales.TryGetValue(envio.Canal, out var adaptador))
        {
            envio.MarcarFallido($"No existe adaptador configurado para el canal {envio.Canal}.", reloj.AhoraUtc);
            return envio.Estado;
        }

        try
        {
            var resultado = await adaptador.EnviarAsync(
                new MensajeNotificacion(
                    envio.Id,
                    envio.Canal,
                    envio.DestinatarioDireccion,
                    envio.Asunto,
                    envio.Cuerpo),
                ct);

            if (resultado.Exitoso)
            {
                envio.MarcarEntregado(reloj.AhoraUtc);
            }
            else
            {
                envio.MarcarFallido(
                    resultado.DetalleError ?? "El proveedor del canal rechazó el mensaje.",
                    reloj.AhoraUtc);
            }
        }
        catch (Exception ex)
        {
            envio.MarcarFallido(ex.Message, reloj.AhoraUtc);
        }

        return envio.Estado;
    }
}

public sealed record EjecutarEnvioPendienteCommand(Guid RegistroEnvioId) : IRequest<EstadoEnvio?>;

public sealed class EjecutarEnvioPendienteHandler
    : IRequestHandler<EjecutarEnvioPendienteCommand, EstadoEnvio?>
{
    private readonly IRepositorioNotificaciones _repositorio;
    private readonly IReadOnlyDictionary<CanalNotificacionTipo, ICanalNotificacion> _canales;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    private readonly IVigenciaComite? _vigencia;

    public EjecutarEnvioPendienteHandler(
        IRepositorioNotificaciones repositorio,
        IEnumerable<ICanalNotificacion> canales,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        IRelojNegocio reloj, IVigenciaComite? vigencia = null)
    {
        _repositorio = repositorio;
        _canales = canales.ToDictionary(c => c.Canal);
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
        _vigencia = vigencia;
    }

    public async Task<EstadoEnvio?> Handle(
        EjecutarEnvioPendienteCommand request,
        CancellationToken cancellationToken)
    {
        var envio = await _repositorio.ObtenerEnvioPorIdAsync(request.RegistroEnvioId, cancellationToken);
        if (envio is null)
        {
            return null;
        }

        if (envio.Estado != EstadoEnvio.PENDIENTE)
        {
            return envio.Estado;
        }

        if (envio.Hito is AvisosComite.Asignacion or AvisosComite.Cierre)
        {
            if (_vigencia == null) throw new InvalidOperationException("Falta el validador de avisos de comité.");
            if (!await _vigencia.PrepararIntentoAsync(envio, cancellationToken))
            {
                await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);
                return envio.Estado;
            }
        }
        var estadoFinal = await DespacharNotificacionHitoHandler.EntregarEnvioAsync(
            envio,
            _canales,
            _reloj,
            cancellationToken);

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);
        return estadoFinal;
    }
}

public sealed record DestinatarioEnvioMasivoDto(
    Guid DestinatarioId,
    Guid SujetoId,
    string? NombreDestinatario,
    string Resultado,
    string? AccionEsperada = null);

public sealed record ResultadoEnvioMasivoDto(
    Guid? LoteId,
    int TotalDestinatarios,
    int EnviosEncolados,
    int OmitidosPorIdempotencia);

public sealed record IniciarEnvioMasivoCicloCommand(
    ActorSolicitudComunicaciones Actor,
    Guid ProgramaId,
    Guid CicloId,
    string NombreCiclo,
    string Hito,
    IReadOnlyList<DestinatarioEnvioMasivoDto>? Destinatarios = null,
    Guid? LoteId = null) : IRequest<ResultadoEnvioMasivoDto>;

public sealed class IniciarEnvioMasivoCicloHandler
    : IRequestHandler<IniciarEnvioMasivoCicloCommand, ResultadoEnvioMasivoDto>
{
    private readonly IRepositorioNotificaciones _repositorio;
    private readonly IRepositorioCorrelacionNotificaciones _correlacion;
    private readonly IColaDespachoNotificaciones _cola;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public IniciarEnvioMasivoCicloHandler(
        IRepositorioNotificaciones repositorio,
        IRepositorioCorrelacionNotificaciones correlacion,
        IColaDespachoNotificaciones cola,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _correlacion = correlacion;
        _cola = cola;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<ResultadoEnvioMasivoDto> Handle(
        IniciarEnvioMasivoCicloCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAccesoNotificaciones.ExigirCoordinadorDePrograma(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Actor.ProgramasAsignados,
            request.ProgramaId);

        if (request.CicloId == Guid.Empty)
        {
            throw new ExcepcionDeDominio("Indica el ciclo para el envío masivo.", "CICLO_INVALIDO");
        }

        if (string.IsNullOrWhiteSpace(request.Hito))
        {
            throw new ExcepcionDeDominio("Indica el hito del envío masivo.", "HITO_INVALIDO");
        }

        IReadOnlyList<DestinatarioEnvioMasivoDto> destinatarios;
        if (request.Destinatarios is not null)
        {
            destinatarios = request.Destinatarios;
        }
        else
        {
            var postulaciones = await _correlacion.ListarPostulacionesPorCicloAsync(
                request.CicloId,
                request.ProgramaId,
                cancellationToken);
            destinatarios = postulaciones
                .Select(p => new DestinatarioEnvioMasivoDto(
                    p.PostulanteId,
                    p.ReferenciaId,
                    NombreDestinatario: null,
                    Resultado: p.EstadoActual ?? "Evaluación finalizada"))
                .ToArray();
        }

        if (destinatarios.Count == 0)
        {
            return new ResultadoEnvioMasivoDto(
                LoteId: null,
                TotalDestinatarios: 0,
                EnviosEncolados: 0,
                OmitidosPorIdempotencia: 0);
        }

        var config = await _repositorio.ObtenerConfiguracionPorProgramaAsync(request.ProgramaId, cancellationToken);
        var canalesActivos = config?.ObtenerCanalesActivos() ?? [CanalNotificacionTipo.Correo];
        var hitoNormalizado = request.Hito.Trim().ToUpperInvariant();
        if (hitoNormalizado is AvisosComite.Asignacion or AvisosComite.Cierre)
            throw new ExcepcionDeDominio("El aviso de comité requiere un vínculo verificado.", "HITO_RESERVADO");
        var loteId = request.LoteId ?? Guid.NewGuid();
        var ahoraUtc = _reloj.AhoraUtc;

        var contactos = await _correlacion.ObtenerContactosUsuariosAsync(
            destinatarios.Select(d => d.DestinatarioId).Distinct().ToArray(),
            cancellationToken);

        var clavesCandidatas = new List<ClaveIdempotenciaEnvio>(destinatarios.Count * canalesActivos.Count);
        foreach (var dest in destinatarios)
        {
            foreach (var canal in canalesActivos)
            {
                clavesCandidatas.Add(new ClaveIdempotenciaEnvio(
                    dest.DestinatarioId,
                    hitoNormalizado,
                    0,
                    dest.SujetoId,
                    canal));
            }
        }

        var clavesExistentes = await _repositorio.ObtenerClavesExistentesAsync(clavesCandidatas, cancellationToken);
        var clavesEnLote = new HashSet<ClaveIdempotenciaEnvio>(clavesExistentes);

        var nuevosEnvios = new List<RegistroEnvio>(clavesCandidatas.Count);
        var omitidos = 0;

        foreach (var dest in destinatarios)
        {
            contactos.TryGetValue(dest.DestinatarioId, out var contacto);
            var plantilla = GeneradorPlantillaNotificacion.GenerarResultadoEvaluacionCiclo(
                dest.NombreDestinatario ?? contacto?.NombreCompleto,
                request.NombreCiclo,
                dest.Resultado,
                dest.AccionEsperada);

            foreach (var canal in canalesActivos)
            {
                var clave = new ClaveIdempotenciaEnvio(
                    dest.DestinatarioId,
                    hitoNormalizado,
                    0,
                    dest.SujetoId,
                    canal);

                if (!clavesEnLote.Add(clave))
                {
                    omitidos++;
                    continue;
                }

                var direccion = DespacharNotificacionHitoHandler.ResolverDireccion(contacto, canal);
                nuevosEnvios.Add(RegistroEnvio.CrearPendiente(
                    request.ProgramaId,
                    dest.DestinatarioId,
                    direccion,
                    hitoNormalizado,
                    0,
                    dest.SujetoId,
                    canal,
                    plantilla.Asunto,
                    plantilla.Cuerpo,
                    ahoraUtc,
                    loteId));
            }
        }

        if (nuevosEnvios.Count > 0)
        {
            await _repositorio.AgregarEnviosAsync(nuevosEnvios, cancellationToken);
            await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);
            await _cola.EncolarEnviosAsync(nuevosEnvios.Select(e => e.Id).ToArray(), cancellationToken);
        }

        return new ResultadoEnvioMasivoDto(
            loteId,
            destinatarios.Count,
            nuevosEnvios.Count,
            omitidos);
    }
}

public sealed record ResultadoReintentoLoteDto(
    Guid LoteId,
    int EnviosReencolados);

public sealed record ReintentarEnviosFallidosLoteCommand(
    ActorSolicitudComunicaciones Actor,
    Guid ProgramaId,
    Guid LoteId) : IRequest<ResultadoReintentoLoteDto>;

public sealed class ReintentarEnviosFallidosLoteHandler
    : IRequestHandler<ReintentarEnviosFallidosLoteCommand, ResultadoReintentoLoteDto>
{
    private readonly IRepositorioNotificaciones _repositorio;
    private readonly IColaDespachoNotificaciones _cola;
    private readonly IUnidadTrabajoComunicaciones _unidadTrabajo;
    private readonly IRelojNegocio _reloj;

    public ReintentarEnviosFallidosLoteHandler(
        IRepositorioNotificaciones repositorio,
        IColaDespachoNotificaciones cola,
        IUnidadTrabajoComunicaciones unidadTrabajo,
        IRelojNegocio reloj)
    {
        _repositorio = repositorio;
        _cola = cola;
        _unidadTrabajo = unidadTrabajo;
        _reloj = reloj;
    }

    public async Task<ResultadoReintentoLoteDto> Handle(
        ReintentarEnviosFallidosLoteCommand request,
        CancellationToken cancellationToken)
    {
        PoliticaAccesoNotificaciones.ExigirCoordinadorDePrograma(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Actor.ProgramasAsignados,
            request.ProgramaId);

        var fallidos = await _repositorio.ListarEnviosFallidosPorLoteAsync(request.LoteId, cancellationToken);
        var delPrograma = fallidos
            .Where(e => e.ProgramaId == request.ProgramaId && e.Estado == EstadoEnvio.FALLIDO)
            .ToArray();

        if (delPrograma.Length == 0)
        {
            return new ResultadoReintentoLoteDto(request.LoteId, 0);
        }

        var ahoraUtc = _reloj.AhoraUtc;
        var ids = new List<Guid>(delPrograma.Length);
        foreach (var envio in delPrograma)
        {
            envio.PrepararReintento(ahoraUtc);
            ids.Add(envio.Id);
        }

        await _unidadTrabajo.GuardarCambiosAsync(cancellationToken);
        await _cola.EncolarEnviosAsync(ids, cancellationToken);

        return new ResultadoReintentoLoteDto(request.LoteId, ids.Count);
    }
}

public sealed record RegistroEnvioDto(
    Guid Id,
    Guid ProgramaId,
    Guid DestinatarioId,
    string? DestinatarioDireccion,
    string Hito,
    int AnticipacionDias,
    Guid SujetoId,
    CanalNotificacionTipo Canal,
    Guid? LoteId,
    EstadoEnvio Estado,
    int Intentos,
    string? DetalleError,
    DateTimeOffset CreadoEnUtc,
    DateTimeOffset? EntregadoEnUtc);

public sealed record ConsultarRegistrosEnvioQuery(
    ActorSolicitudComunicaciones Actor,
    Guid ProgramaId,
    Guid? LoteId = null,
    EstadoEnvio? Estado = null,
    string? Hito = null,
    int Pagina = 1,
    int TamanoPagina = 50) : IRequest<IReadOnlyList<RegistroEnvioDto>>;

public sealed class ConsultarRegistrosEnvioHandler
    : IRequestHandler<ConsultarRegistrosEnvioQuery, IReadOnlyList<RegistroEnvioDto>>
{
    private readonly IRepositorioNotificaciones _repositorio;

    public ConsultarRegistrosEnvioHandler(IRepositorioNotificaciones repositorio) =>
        _repositorio = repositorio;

    public async Task<IReadOnlyList<RegistroEnvioDto>> Handle(
        ConsultarRegistrosEnvioQuery request,
        CancellationToken cancellationToken)
    {
        PoliticaAccesoNotificaciones.ExigirCoordinadorDePrograma(
            request.Actor.UsuarioId,
            request.Actor.Rol,
            request.Actor.ProgramasAsignados,
            request.ProgramaId);

        if (request.Pagina < 1 || request.TamanoPagina is < 1 or > 200)
        {
            throw new ExcepcionDeDominio(
                "La paginación debe tener página >= 1 y tamaño entre 1 y 200.",
                "PAGINACION_INVALIDA");
        }

        var registros = await _repositorio.ConsultarRegistrosEnvioAsync(
            request.ProgramaId,
            request.LoteId,
            request.Estado,
            request.Hito,
            request.Pagina,
            request.TamanoPagina,
            cancellationToken);

        return registros
            .Select(r => new RegistroEnvioDto(
                r.Id,
                r.ProgramaId,
                r.DestinatarioId,
                r.DestinatarioDireccion,
                r.Hito,
                r.AnticipacionDias,
                r.SujetoId,
                r.Canal,
                r.LoteId,
                r.Estado,
                r.Intentos,
                r.DetalleError,
                r.CreadoEnUtc,
                r.EntregadoEnUtc))
            .ToArray();
    }
}
