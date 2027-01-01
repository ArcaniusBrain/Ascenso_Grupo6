using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

/// <summary>
/// Consumidor idempotente de eventos de integración v1 para notificaciones automáticas de S6
/// (RF-29 · HU-29.1, DDD-14, ADR-13).
/// Guarda <see cref="InboxMessage"/> (<c>s6.notificaciones</c>) en la misma transacción EF Core
/// que la correlación local y los <see cref="RegistroEnvio"/> en estado <c>PENDIENTE</c>.
/// </summary>
public sealed partial class ManejadorEventosNotificaciones
{
    public const string NombreConsumidor = "s6.notificaciones";

    public const string EventoUsuarioRegistrado = "UsuarioRegistrado.v1";
    public const string EventoPostulacionRecibida = "PostulacionRecibida.v1";
    public const string EventoOfertaEmitida = "OfertaEmitida.v1";
    public const string EventoOfertaAceptada = "OfertaAceptada.v1";
    public const string EventoOfertaRechazada = "OfertaRechazada.v1";
    public const string EventoOfertaExpirada = "OfertaExpirada.v1";
    public const string EventoBecaActivada = "BecaActivada.v1";
    public const string EventoBecaSuspendida = "BecaSuspendida.v1";
    public const string EventoRevisionSuspensionAlcanzada = "RevisionSuspensionAlcanzada.v1";
    public const string EventoBecaRevocada = "BecaRevocada.v1";
    public const string EventoBecaInactivada = "BecaInactivada.v1";
    public const string EventoReporteAcademicoRegistrado = "ReporteAcademicoRegistrado.v1";
    public const string EventoConsecuenciaPermanenciaAplicada = "ConsecuenciaPermanenciaAplicada.v1";
    public const string EventoRenovacionSolicitada = "RenovacionSolicitada.v1";
    public const string EventoRenovacionAprobada = "RenovacionAprobada.v1";
    public const string EventoRenovacionRechazada = "RenovacionRechazada.v1";
    public const string EventoDecisionRegistrada = "DecisionRegistrada.v1";

    public static readonly string[] RoutingKeysSoportadas =
    [
        EventoAsignacion, EventoCierre, EventoVigencia,
        EventoUsuarioRegistrado,
        EventoPostulacionRecibida,
        EventoOfertaEmitida,
        EventoOfertaAceptada,
        EventoOfertaRechazada,
        EventoOfertaExpirada,
        EventoBecaActivada,
        EventoBecaSuspendida,
        EventoRevisionSuspensionAlcanzada,
        EventoBecaRevocada,
        EventoBecaInactivada,
        EventoReporteAcademicoRegistrado,
        EventoConsecuenciaPermanenciaAplicada,
        EventoRenovacionSolicitada,
        EventoRenovacionAprobada,
        EventoRenovacionRechazada,
        EventoDecisionRegistrada
    ];

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ComunicacionesDbContext _db;
    private readonly IRepositorioNotificaciones _repositorio;
    private readonly IRepositorioCorrelacionNotificaciones _correlacion;
    private readonly IColaDespachoNotificaciones _cola;
    private readonly IRelojNegocio _reloj;
    private readonly NotificacionesOptions _options;

    public ManejadorEventosNotificaciones(
        ComunicacionesDbContext db,
        IRepositorioNotificaciones repositorio,
        IRepositorioCorrelacionNotificaciones correlacion,
        IColaDespachoNotificaciones cola,
        IRelojNegocio reloj,
        IOptions<NotificacionesOptions> options)
    {
        _db = db;
        _repositorio = repositorio;
        _correlacion = correlacion;
        _cola = cola;
        _reloj = reloj;
        _options = options.Value;
    }

    public async Task<ResultadoConsumoEvento> ProcesarEventoAsync(
        Guid eventId,
        string eventType,
        string payloadJson,
        CancellationToken ct = default)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("EventId obligatorio para idempotencia Inbox.", nameof(eventId));
        }

        var yaProcesado = await _db.InboxMessages
            .AsNoTracking()
            .AnyAsync(x => x.ConsumerName == NombreConsumidor && x.EventId == eventId, ct);

        if (yaProcesado)
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        var enviosCreados = new List<Guid>();
        var tipo = eventType.Trim();

        switch (tipo)
        {
            case EventoAsignacion:
                await AsignacionAsync(LectorEventoIntegracion.Deserializar<AsignacionEvaluadorActualizadaV1>(payloadJson, JsonOptions), enviosCreados, ct);
                break;

            case EventoCierre:
                await CierreAsync(LectorEventoIntegracion.Deserializar<CierreEvaluacionFijadoV1>(payloadJson, JsonOptions), ct);
                break;

            case EventoVigencia:
                await VigenciaAsync(LectorEventoIntegracion.Deserializar<VigenciaAvisoComiteV1>(payloadJson, JsonOptions), enviosCreados, ct);
                break;

            case EventoUsuarioRegistrado:
                await ManejarUsuarioRegistradoAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoPostulacionRecibida:
                await ManejarPostulacionRecibidaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoOfertaEmitida:
                await ManejarOfertaEmitidaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoOfertaAceptada:
                await ManejarOfertaAceptadaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoOfertaRechazada:
                await ManejarOfertaRechazadaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoOfertaExpirada:
                await ManejarOfertaExpiradaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoBecaActivada:
                await ManejarBecaActivadaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoBecaSuspendida:
                await ManejarBecaSuspendidaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoRevisionSuspensionAlcanzada:
                await ManejarRevisionSuspensionAlcanzadaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoBecaRevocada:
                await ManejarBecaRevocadaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoBecaInactivada:
                await ManejarBecaInactivadaAsync(payloadJson, ct);
                break;

            case EventoReporteAcademicoRegistrado:
                await ManejarReporteAcademicoRegistradoAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoConsecuenciaPermanenciaAplicada:
                await ManejarConsecuenciaPermanenciaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoRenovacionSolicitada:
                await ManejarRenovacionSolicitadaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoRenovacionAprobada:
                await ManejarRenovacionAprobadaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoRenovacionRechazada:
                await ManejarRenovacionRechazadaAsync(payloadJson, enviosCreados, ct);
                break;

            case EventoDecisionRegistrada:
                await ManejarDecisionRegistradaAsync(payloadJson, ct);
                break;

            default:
                return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        var inbox = InboxMessage.Crear(NombreConsumidor, eventId, tipo, _reloj.AhoraUtc);
        await _db.InboxMessages.AddAsync(inbox, ct);
        await _db.SaveChangesAsync(ct);

        if (enviosCreados.Count > 0)
        {
            await _cola.EncolarEnviosAsync(enviosCreados, ct);
        }

        return ResultadoConsumoEvento.PROCESADO;
    }

    private async Task ManejarUsuarioRegistradoAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<UsuarioRegistradoV1>(json, JsonOptions);
        var contacto = new ContactoUsuarioNotificacion(ev.UsuarioId, ev.Correo, ev.Telefono, ev.TipoUsuario);
        await _correlacion.UpsertContactoUsuarioAsync(contacto, _reloj.AhoraUtc, ct);

        var plantilla = GeneradorPlantillaNotificacion.GenerarBienvenidaUsuario(null);
        await CrearEnviosPendientesAsync(
            Guid.Empty,
            ev.UsuarioId,
            contacto,
            "USUARIO_REGISTRADO",
            ev.UsuarioId,
            plantilla,
            soloCorreo: true,
            enviosCreados,
            ct);
    }

    private async Task ManejarPostulacionRecibidaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<PostulacionRecibidaV1>(json, JsonOptions);
        await _correlacion.UpsertReferenciaAsync(
            new CorrelacionReferenciaNotificacion("POSTULACION", ev.PostulacionId, ev.PostulanteId, ev.ProgramaId, ev.CicloId, "Recibida"),
            _reloj.AhoraUtc,
            ct);

        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(ev.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarPostulacionRecibida(contacto?.NombreCompleto, ev.CodigoPeriodo);
        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            ev.PostulanteId,
            contacto,
            "POSTULACION_RECIBIDA",
            ev.PostulacionId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarOfertaEmitidaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<OfertaEmitidaV1>(json, JsonOptions);
        await _correlacion.UpsertReferenciaAsync(
            new CorrelacionReferenciaNotificacion("OFERTA", ev.OfertaId, ev.PostulanteId, ev.ProgramaId, ev.CicloId, "Emitida"),
            _reloj.AhoraUtc,
            ct);

        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(ev.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarOfertaEmitida(
            contacto?.NombreCompleto,
            ev.CodigoPeriodo,
            ev.OfertaId,
            ev.FechaLimite,
            _options.UrlBasePlataforma);

        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            ev.PostulanteId,
            contacto,
            "OFERTA_EMITIDA",
            ev.OfertaId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarOfertaAceptadaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<OfertaAceptadaV1>(json, JsonOptions);
        await _correlacion.UpsertReferenciaAsync(
            new CorrelacionReferenciaNotificacion("OFERTA", ev.OfertaId, ev.PostulanteId, ev.ProgramaId, ev.CicloId, "Aceptada"),
            _reloj.AhoraUtc,
            ct);

        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(ev.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarOfertaAceptada(contacto?.NombreCompleto);
        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            ev.PostulanteId,
            contacto,
            "OFERTA_ACEPTADA",
            ev.OfertaId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarOfertaRechazadaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<OfertaRechazadaV1>(json, JsonOptions);
        var refOferta = await _correlacion.ObtenerReferenciaAsync("OFERTA", ev.OfertaId, ct)
                        ?? await _correlacion.ObtenerReferenciaAsync("POSTULACION", ev.PostulacionId, ct);
        if (refOferta is null)
        {
            return;
        }

        await _correlacion.UpsertReferenciaAsync(
            refOferta with { TipoReferencia = "OFERTA", ReferenciaId = ev.OfertaId, EstadoActual = "Rechazada" },
            _reloj.AhoraUtc,
            ct);

        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(refOferta.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarOfertaRechazada(contacto?.NombreCompleto);
        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            refOferta.PostulanteId,
            contacto,
            "OFERTA_RECHAZADA",
            ev.OfertaId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarOfertaExpiradaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<OfertaExpiradaV1>(json, JsonOptions);
        var refOferta = await _correlacion.ObtenerReferenciaAsync("OFERTA", ev.OfertaId, ct)
                        ?? await _correlacion.ObtenerReferenciaAsync("POSTULACION", ev.PostulacionId, ct);
        if (refOferta is null)
        {
            return;
        }

        await _correlacion.UpsertReferenciaAsync(
            refOferta with { TipoReferencia = "OFERTA", ReferenciaId = ev.OfertaId, EstadoActual = "Expirada" },
            _reloj.AhoraUtc,
            ct);

        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(refOferta.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarOfertaExpirada(contacto?.NombreCompleto);
        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            refOferta.PostulanteId,
            contacto,
            "OFERTA_EXPIRADA",
            ev.OfertaId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarBecaActivadaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<BecaActivadaV1>(json, JsonOptions);
        await _correlacion.UpsertReferenciaAsync(
            new CorrelacionReferenciaNotificacion("BECA", ev.BecaId, ev.PostulanteId, ev.ProgramaId, null, "Activa"),
            _reloj.AhoraUtc,
            ct);

        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(ev.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarBecaActivada(contacto?.NombreCompleto, ev.CodigoPeriodo);
        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            ev.PostulanteId,
            contacto,
            "BECA_ACTIVADA",
            ev.BecaId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarBecaSuspendidaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<BecaSuspendidaV1>(json, JsonOptions);
        await _correlacion.UpsertReferenciaAsync(
            new CorrelacionReferenciaNotificacion("BECA", ev.BecaId, ev.PostulanteId, ev.ProgramaId, null, "Suspendida"),
            _reloj.AhoraUtc,
            ct);

        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(ev.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarBecaSuspendida(
            contacto?.NombreCompleto,
            ev.Motivo ?? ev.TipoSuspension,
            ev.AccionRequerida ?? "Regulariza la situación indicada con tu coordinador.",
            ev.FechaRevision);

        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            ev.PostulanteId,
            contacto,
            "BECA_SUSPENDIDA",
            ev.BecaId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarRevisionSuspensionAlcanzadaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<RevisionSuspensionAlcanzadaV1>(json, JsonOptions);
        var coordinadores = await _correlacion.ListarCoordinadoresDeProgramaAsync(ev.ProgramaId, ct);
        if (coordinadores.Count == 0)
        {
            return;
        }

        var plantilla = GeneradorPlantillaNotificacion.GenerarAvisoRevisionSuspensionCoordinador(
            ev.BecaId,
            null,
            ev.FechaRevision);

        foreach (var coordId in coordinadores)
        {
            var contacto = await _correlacion.ObtenerContactoUsuarioAsync(coordId, ct);
            await CrearEnviosPendientesAsync(
                ev.ProgramaId,
                coordId,
                contacto,
                "REVISION_SUSPENSION_ALCANZADA",
                ev.SuspensionId,
                plantilla,
                soloCorreo: true,
                enviosCreados,
                ct);
        }
    }

    private async Task ManejarBecaRevocadaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<BecaRevocadaV1>(json, JsonOptions);
        await _correlacion.UpsertReferenciaAsync(
            new CorrelacionReferenciaNotificacion("BECA", ev.BecaId, ev.PostulanteId, ev.ProgramaId, null, "Revocada"),
            _reloj.AhoraUtc,
            ct);

        var vencimientosBeca = await _db.NotifVencimientosProyeccion
            .Where(x => x.SujetoId == ev.BecaId)
            .ToListAsync(ct);
        foreach (var v in vencimientosBeca)
        {
            v.EstadoCaso = "Revocada";
            v.ActualizadoEnUtc = _reloj.AhoraUtc;
        }

        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(ev.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarBecaRevocada(contacto?.NombreCompleto);
        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            ev.PostulanteId,
            contacto,
            "BECA_REVOCADA",
            ev.BecaId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarBecaInactivadaAsync(string json, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<BecaInactivadaV1>(json, JsonOptions);
        await _correlacion.UpsertReferenciaAsync(
            new CorrelacionReferenciaNotificacion("BECA", ev.BecaId, ev.PostulanteId, ev.ProgramaId, null, "Inactiva"),
            _reloj.AhoraUtc,
            ct);
    }

    private async Task ManejarReporteAcademicoRegistradoAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<ReporteAcademicoRegistradoV1>(json, JsonOptions);

        // Marca cumplimiento local para recordatorios de reporte académico (incluye BECARIO, ENLACE_UNIVERSIDAD y API_UNIVERSIDAD)
        var vencimientos = await _db.NotifVencimientosProyeccion
            .Where(x => x.TipoPlazo == TipoPlazoRecordatorio.REPORTE_ACADEMICO && x.SujetoId == ev.BecaId && !x.Cumplido)
            .ToListAsync(ct);
        foreach (var v in vencimientos)
        {
            v.Cumplido = true;
            v.ActualizadoEnUtc = _reloj.AhoraUtc;
        }

        if (!ev.Tardio)
        {
            return;
        }

        var refBeca = await _correlacion.ObtenerReferenciaAsync("BECA", ev.BecaId, ct);
        if (refBeca is null)
        {
            return;
        }

        var coordinadores = await _correlacion.ListarCoordinadoresDeProgramaAsync(refBeca.ProgramaId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarAvisoReporteTardioCoordinador(
            ev.BecaId,
            null,
            ev.CodigoPeriodo);

        foreach (var coordId in coordinadores)
        {
            var contacto = await _correlacion.ObtenerContactoUsuarioAsync(coordId, ct);
            await CrearEnviosPendientesAsync(
                refBeca.ProgramaId,
                coordId,
                contacto,
                "REPORTE_ACADEMICO_TARDIO",
                ev.ReporteId,
                plantilla,
                soloCorreo: true,
                enviosCreados,
                ct);
        }
    }

    private async Task ManejarConsecuenciaPermanenciaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<ConsecuenciaPermanenciaAplicadaV1>(json, JsonOptions);
        var refBeca = await _correlacion.ObtenerReferenciaAsync("BECA", ev.BecaId, ct);
        if (refBeca is null)
        {
            return;
        }

        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(refBeca.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarConsecuenciaPermanencia(
            contacto?.NombreCompleto,
            ev.Consecuencia,
            ev.SiguientePaso);

        await CrearEnviosPendientesAsync(
            refBeca.ProgramaId,
            refBeca.PostulanteId,
            contacto,
            "CONSECUENCIA_PERMANENCIA_APLICADA",
            ev.EvaluacionCumplimientoId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarRenovacionSolicitadaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<RenovacionSolicitadaV1>(json, JsonOptions);

        var vencimientos = await _db.NotifVencimientosProyeccion
            .Where(x => x.TipoPlazo == TipoPlazoRecordatorio.VENTANA_RENOVACION && x.SujetoId == ev.BecaId && !x.Cumplido)
            .ToListAsync(ct);
        foreach (var v in vencimientos)
        {
            v.Cumplido = true;
            v.ActualizadoEnUtc = _reloj.AhoraUtc;
        }

        var coordinadores = await _correlacion.ListarCoordinadoresDeProgramaAsync(ev.ProgramaId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarAvisoRenovacionSolicitadaCoordinador(ev.BecaId, null);

        foreach (var coordId in coordinadores)
        {
            var contacto = await _correlacion.ObtenerContactoUsuarioAsync(coordId, ct);
            await CrearEnviosPendientesAsync(
                ev.ProgramaId,
                coordId,
                contacto,
                "RENOVACION_SOLICITADA",
                ev.SolicitudRenovacionId,
                plantilla,
                soloCorreo: true,
                enviosCreados,
                ct);
        }
    }

    private async Task ManejarRenovacionAprobadaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<RenovacionAprobadaV1>(json, JsonOptions);
        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(ev.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarRenovacionAprobada(contacto?.NombreCompleto);

        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            ev.PostulanteId,
            contacto,
            "RENOVACION_APROBADA",
            ev.SolicitudRenovacionId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarRenovacionRechazadaAsync(string json, List<Guid> enviosCreados, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<RenovacionRechazadaV1>(json, JsonOptions);
        var contacto = await _correlacion.ObtenerContactoUsuarioAsync(ev.PostulanteId, ct);
        var plantilla = GeneradorPlantillaNotificacion.GenerarRenovacionRechazada(contacto?.NombreCompleto);

        await CrearEnviosPendientesAsync(
            ev.ProgramaId,
            ev.PostulanteId,
            contacto,
            "RENOVACION_RECHAZADA",
            ev.SolicitudRenovacionId,
            plantilla,
            soloCorreo: false,
            enviosCreados,
            ct);
    }

    private async Task ManejarDecisionRegistradaAsync(string json, CancellationToken ct)
    {
        var ev = LectorEventoIntegracion.Deserializar<DecisionRegistradaV1>(json, JsonOptions);

        // Correlación auxiliar de coordinadores por programa (nunca expone ev.Justificacion).
        if (ev.ProgramaId is { } programaId
            && programaId != Guid.Empty
            && ev.ActorUsuarioId is { } actorId
            && actorId != Guid.Empty
            && string.Equals(ev.ActorRol?.Trim(), "COORDINADOR", StringComparison.OrdinalIgnoreCase))
        {
            await _correlacion.RegistrarCoordinadorDeProgramaAsync(programaId, actorId, _reloj.AhoraUtc, ct);
        }
    }

    private async Task CrearEnviosPendientesAsync(
        Guid programaId,
        Guid destinatarioId,
        ContactoUsuarioNotificacion? contacto,
        string hito,
        Guid sujetoId,
        PlantillaNotificacion plantilla,
        bool soloCorreo,
        List<Guid> enviosCreados,
        CancellationToken ct)
    {
        IReadOnlyList<CanalNotificacionTipo> canalesActivos;
        if (soloCorreo || programaId == Guid.Empty)
        {
            canalesActivos = [CanalNotificacionTipo.Correo];
        }
        else
        {
            var config = await _repositorio.ObtenerConfiguracionPorProgramaAsync(programaId, ct);
            canalesActivos = config?.ObtenerCanalesActivos() ?? [CanalNotificacionTipo.Correo];
        }

        foreach (var canal in canalesActivos)
        {
            var clave = new ClaveIdempotenciaEnvio(destinatarioId, hito, 0, sujetoId, canal);
            if (await _repositorio.ExisteEnvioPorClaveAsync(clave, ct))
            {
                continue;
            }

            var direccion = canal switch
            {
                CanalNotificacionTipo.Correo => contacto?.Correo,
                CanalNotificacionTipo.Sms => contacto?.Telefono,
                _ => null
            };

            var envio = RegistroEnvio.CrearPendiente(
                programaId,
                destinatarioId,
                direccion,
                hito,
                0,
                sujetoId,
                canal,
                plantilla.Asunto,
                plantilla.Cuerpo,
                _reloj.AhoraUtc);

            await _repositorio.AgregarEnvioAsync(envio, ct);
            enviosCreados.Add(envio.Id);
        }
    }
}
