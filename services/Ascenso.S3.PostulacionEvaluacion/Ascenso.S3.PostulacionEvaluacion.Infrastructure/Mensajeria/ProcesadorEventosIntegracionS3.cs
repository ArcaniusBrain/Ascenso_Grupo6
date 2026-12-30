using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Mensajeria;

public enum ResultadoConsumoEventoS3
{
    PROCESADO = 1,
    DUPLICADO_OMITIDO = 2,
    EVENTO_NO_RELEVANTE = 3
}

/// <summary>
/// Procesador idempotente de eventos de integración entrantes en S3 (ADR-13, ADR-30):
/// - UsuarioRegistrado.v1 (S1 -> S3): crea Postulante idempotentemente con Id == UsuarioId.
/// - OfertaEmitida.v1 / OfertaAceptada.v1 / OfertaRechazada.v1 / OfertaExpirada.v1 (S4 -> S3): sincroniza Postulacion.
/// - BecaActivada.v1 / BecaSuspendida.v1 / BecaRevocada.v1 / BecaInactivada.v1 (S4 -> S3): registra Inbox para trazabilidad sin sustituir la consulta síncrona fail closed.
/// </summary>
public sealed class ProcesadorEventosIntegracionS3
{
    public const string NombreConsumidor = "s3-postulacion-evaluacion";

    public const string EventoUsuarioRegistrado = "UsuarioRegistrado.v1";
    public const string EventoOfertaEmitida = "OfertaEmitida.v1";
    public const string EventoOfertaAceptada = "OfertaAceptada.v1";
    public const string EventoVerificarAviso = "VerificarAvisoComite.v1";
    public const string EventoCupoLiberado = "CupoLiberado.v1";
    public const string EventoOfertaRechazada = "OfertaRechazada.v1";
    public const string EventoOfertaExpirada = "OfertaExpirada.v1";
    public const string EventoBecaActivada = "BecaActivada.v1";
    public const string EventoBecaSuspendida = "BecaSuspendida.v1";
    public const string EventoBecaRevocada = "BecaRevocada.v1";
    public const string EventoBecaInactivada = "BecaInactivada.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostulacionEvaluacionDbContext _db;
    private readonly IRelojNegocio _reloj;
    private readonly ILogger<ProcesadorEventosIntegracionS3> _logger;

    public ProcesadorEventosIntegracionS3(
        PostulacionEvaluacionDbContext db,
        IRelojNegocio reloj,
        ILogger<ProcesadorEventosIntegracionS3> logger)
    {
        _db = db;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<ResultadoConsumoEventoS3> ProcesarEventoAsync(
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
            return ResultadoConsumoEventoS3.DUPLICADO_OMITIDO;
        }

        var tipoNormalizado = (eventType ?? string.Empty).Trim();

        switch (tipoNormalizado)
        {
            case EventoUsuarioRegistrado:
                await ProcesarUsuarioRegistradoAsync(payloadJson, ct);
                break;

            case EventoOfertaEmitida:
                await ProcesarOfertaEmitidaAsync(payloadJson, ct);
                break;

            case EventoOfertaAceptada:
                await ProcesarOfertaAceptadaAsync(payloadJson, ct);
                break;

            case EventoOfertaRechazada:
                await ProcesarOfertaRechazadaAsync(payloadJson, ct);
                var rechazo = DeserializarPayload<OfertaRechazadaV1>(payloadJson);
                await Sugerir(rechazo.ProgramaId, rechazo.CicloId, rechazo.ReservaId, eventId, ct);
                break;

            case EventoOfertaExpirada:
                await ProcesarOfertaExpiradaAsync(payloadJson, ct);
                var expirada = DeserializarPayload<OfertaExpiradaV1>(payloadJson);
                await Sugerir(expirada.ProgramaId, expirada.CicloId, expirada.ReservaId, eventId, ct);
                break;

            case EventoVerificarAviso:
                await VerificarAvisoAsync(DeserializarPayload<VerificarAvisoComiteV1>(payloadJson), eventId, ct);
                break;

            case EventoCupoLiberado:
                var cupo = DeserializarPayload<CupoLiberadoV1>(payloadJson);
                if (cupo.CicloId is Guid ciclo)
                    await Sugerir(cupo.ProgramaId, ciclo, cupo.ReservaId, eventId, ct);
                break;

            case EventoBecaActivada:
                var becaActivada = DeserializarPayload<BecaActivadaV1>(payloadJson);
                _logger.LogInformation(
                    "S3 registró evento {EventType} en Inbox para Beca {BecaId} / Postulante {PostulanteId}.",
                    tipoNormalizado,
                    becaActivada.BecaId,
                    becaActivada.PostulanteId);
                break;

            case EventoBecaSuspendida:
                var becaSuspendida = DeserializarPayload<BecaSuspendidaV1>(payloadJson);
                _logger.LogInformation(
                    "S3 registró evento {EventType} en Inbox para Beca {BecaId} / Postulante {PostulanteId}.",
                    tipoNormalizado,
                    becaSuspendida.BecaId,
                    becaSuspendida.PostulanteId);
                break;

            case EventoBecaRevocada:
                var becaRevocada = DeserializarPayload<BecaRevocadaV1>(payloadJson);
                _logger.LogInformation(
                    "S3 registró evento {EventType} en Inbox para Beca {BecaId} / Postulante {PostulanteId}.",
                    tipoNormalizado,
                    becaRevocada.BecaId,
                    becaRevocada.PostulanteId);
                break;

            case EventoBecaInactivada:
                var becaInactivada = DeserializarPayload<BecaInactivadaV1>(payloadJson);
                _logger.LogInformation(
                    "S3 registró evento {EventType} en Inbox para Beca {BecaId} / Postulante {PostulanteId}.",
                    tipoNormalizado,
                    becaInactivada.BecaId,
                    becaInactivada.PostulanteId);
                break;

            default:
                return ResultadoConsumoEventoS3.EVENTO_NO_RELEVANTE;
        }

        var inbox = InboxMessage.Crear(NombreConsumidor, eventId, tipoNormalizado, _reloj.AhoraUtc);
        await _db.InboxMessages.AddAsync(inbox, ct);
        await _db.SaveChangesAsync(ct);

        return ResultadoConsumoEventoS3.PROCESADO;
    }

    private async Task VerificarAvisoAsync(VerificarAvisoComiteV1 aviso, Guid evento, CancellationToken ct)
    {
        var hoy = _reloj.HoyCaracas;
        var ciclo = await _db.CiclosPostulacion.AsNoTracking().SingleOrDefaultAsync(
            c => c.Id == aviso.CicloId && c.ProgramaId == aviso.ProgramaId, ct);
        var fechaValida = ciclo != null && (aviso.AsignacionId.HasValue
            ? ciclo.CierreRevision == null || hoy <= ciclo.CierreRevision
            : aviso.AnticipacionDias > 0 && ciclo.CierreRevision == aviso.CierreRevision &&
              ciclo.CierreRevision == hoy.AddDays(aviso.AnticipacionDias));
        var casos = _db.Postulaciones.AsNoTracking().Where(p => p.CicloId == aviso.CicloId &&
            p.ProgramaId == aviso.ProgramaId && p.Estado == EstadoPostulacion.EnEvaluacion &&
            p.EvaluadoresAsignados.Any(a => a.EvaluadorUsuarioId == aviso.EvaluadorId && a.RetiradaEnUtc == null &&
                (aviso.AsignacionId == null || a.Id == aviso.AsignacionId)) &&
            !_db.Conflictos.Any(c => c.UsuarioId == aviso.EvaluadorId && c.PostulanteId == p.PostulanteId) &&
            _db.Set<Comite>().Any(c => c.ProgramaId == p.ProgramaId && c.Miembros.Any(m => m.UsuarioId == aviso.EvaluadorId)));
        var vigentes = fechaValida ? await casos.Select(p => !_db.Set<Evaluacion>().Any(e =>
            e.PostulacionId == p.Id && e.EvaluadorId == aviso.EvaluadorId && e.EnviadaUtc != null)).ToListAsync(ct) : [];
        var respuesta = new VigenciaAvisoComiteV1(aviso.EnvioId, aviso.VerificacionId, aviso.EvaluadorId,
            vigentes.Count != 0, vigentes.Contains(true), hoy);
        _db.OutboxMessages.Add(OutboxMessage.Crear(Guid.NewGuid(), "VigenciaAvisoComite.v1", 1,
            JsonSerializer.Serialize(respuesta, JsonOptions), aviso.VerificacionId, evento, _reloj.AhoraUtc));
    }

    private async Task Sugerir(Guid programa, Guid ciclo, Guid reserva, Guid evento, CancellationToken ct)
    {
        // Expiración, rechazo y liberación pueden llegar con identificadores de evento distintos.
        const string consumidor = "s3-sugerencia-por-reserva";
        if (reserva == Guid.Empty || ciclo == Guid.Empty || await _db.InboxMessages.AnyAsync(
            x => x.ConsumerName == consumidor && x.EventId == reserva, ct)) return;
        var casos = await CasosSeleccion.Cargar(_db, ciclo, ct);
        var siguiente = casos.Where(p => p.ProgramaId == programa && p.EnEspera(_reloj.HoyCaracas))
            .OrderBy(p => p.Espera!.Puesto).FirstOrDefault();
        if (siguiente == null) return;
        var payload = new SugerenciaListaEsperaV1(ciclo, programa, siguiente.Id, siguiente.Espera!.Puesto);
        _db.InboxMessages.Add(InboxMessage.Crear(consumidor, reserva, EventoCupoLiberado, _reloj.AhoraUtc));
        _db.OutboxMessages.Add(OutboxMessage.Crear(Guid.NewGuid(), "SugerenciaListaEspera.v1", 1,
            JsonSerializer.Serialize(payload, JsonOptions), reserva, evento, _reloj.AhoraUtc));
    }

    private async Task ProcesarUsuarioRegistradoAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<UsuarioRegistradoV1>(payloadJson);

        if (!string.IsNullOrWhiteSpace(evento.TipoUsuario) &&
            !string.Equals(evento.TipoUsuario.Trim(), "POSTULANTE", StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogInformation(
                "S3 omitió creación de Postulante para Usuario {UsuarioId} con TipoUsuario '{TipoUsuario}'.",
                evento.UsuarioId,
                evento.TipoUsuario);
            return;
        }

        var existePorId = await _db.Postulantes
            .AsNoTracking()
            .AnyAsync(p => p.Id == evento.UsuarioId, ct);

        if (existePorId)
        {
            return;
        }

        var cedula = new Cedula(evento.Cedula);
        var existePorCedula = await _db.Postulantes
            .AsNoTracking()
            .AnyAsync(p => p.Cedula == cedula, ct);

        if (existePorCedula)
        {
            _logger.LogWarning(
                "S3 omitió creación duplicada de Postulante para Usuario {UsuarioId} porque la cédula ya existe.",
                evento.UsuarioId);
            return;
        }

        var contacto = new Contacto(evento.Correo, evento.Telefono);
        var postulante = Postulante.CrearDesdeRegistro(
            evento.UsuarioId,
            cedula,
            contacto,
            _reloj.AhoraUtc);

        await _db.Postulantes.AddAsync(postulante, ct);
    }

    private async Task ProcesarOfertaEmitidaAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<OfertaEmitidaV1>(payloadJson);
        var postulacion = await _db.Postulaciones
            .FirstOrDefaultAsync(p => p.Id == evento.PostulacionId, ct);

        if (postulacion is null)
        {
            _logger.LogWarning(
                "S3 recibió OfertaEmitidaV1 ({OfertaId}) para Postulacion {PostulacionId} no encontrada.",
                evento.OfertaId,
                evento.PostulacionId);
            return;
        }

        if (postulacion.Estado == EstadoPostulacion.EnEvaluacion)
        {
            postulacion.RegistrarOfertaEmitida(evento.OfertaId);
        }
    }

    private async Task ProcesarOfertaAceptadaAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<OfertaAceptadaV1>(payloadJson);
        var postulacion = await _db.Postulaciones
            .FirstOrDefaultAsync(p => p.Id == evento.PostulacionId, ct);

        if (postulacion is null)
        {
            _logger.LogWarning(
                "S3 recibió OfertaAceptadaV1 ({OfertaId}) para Postulacion {PostulacionId} no encontrada.",
                evento.OfertaId,
                evento.PostulacionId);
            return;
        }

        if (TransicionesPostulacion.Permite(postulacion.Estado, EstadoPostulacion.Otorgada))
        {
            postulacion.RegistrarOfertaAceptada(evento.OfertaId);
        }
    }

    private async Task ProcesarOfertaRechazadaAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<OfertaRechazadaV1>(payloadJson);
        var postulacion = await _db.Postulaciones
            .FirstOrDefaultAsync(p => p.Id == evento.PostulacionId, ct);

        if (postulacion is null)
        {
            _logger.LogWarning(
                "S3 recibió OfertaRechazadaV1 ({OfertaId}) para Postulacion {PostulacionId} no encontrada.",
                evento.OfertaId,
                evento.PostulacionId);
            return;
        }

        if (TransicionesPostulacion.Permite(postulacion.Estado, EstadoPostulacion.Retirada))
        {
            postulacion.RegistrarOfertaCerrada(evento.OfertaId, MotivoRetiro.OfertaRechazada, _reloj.AhoraUtc);
        }
    }

    private async Task ProcesarOfertaExpiradaAsync(string payloadJson, CancellationToken ct)
    {
        var evento = DeserializarPayload<OfertaExpiradaV1>(payloadJson);
        var postulacion = await _db.Postulaciones
            .FirstOrDefaultAsync(p => p.Id == evento.PostulacionId, ct);

        if (postulacion is null)
        {
            _logger.LogWarning(
                "S3 recibió OfertaExpiradaV1 ({OfertaId}) para Postulacion {PostulacionId} no encontrada.",
                evento.OfertaId,
                evento.PostulacionId);
            return;
        }

        if (TransicionesPostulacion.Permite(postulacion.Estado, EstadoPostulacion.Retirada))
        {
            postulacion.RegistrarOfertaCerrada(evento.OfertaId, MotivoRetiro.OfertaExpirada, _reloj.AhoraUtc);
        }
    }

    private static T DeserializarPayload<T>(string payloadJson)
    {
        using var doc = JsonDocument.Parse(payloadJson);
        if (doc.RootElement.ValueKind == JsonValueKind.Object &&
            doc.RootElement.TryGetProperty("payload", out var payloadElement) &&
            payloadElement.ValueKind == JsonValueKind.Object)
        {
            return payloadElement.Deserialize<T>(JsonOptions)
                ?? throw new InvalidOperationException($"No se pudo deserializar el sobre de {typeof(T).Name}.");
        }

        return JsonSerializer.Deserialize<T>(payloadJson, JsonOptions)
            ?? throw new InvalidOperationException($"No se pudo deserializar {typeof(T).Name}.");
    }
}
