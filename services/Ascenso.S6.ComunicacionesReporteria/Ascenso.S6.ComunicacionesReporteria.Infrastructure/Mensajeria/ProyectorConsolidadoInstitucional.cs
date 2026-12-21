using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;
using Ascenso.SharedKernel.Tiempo;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

/// <summary>
/// Proyector idempotente del consolidado institucional (RF-34, HU-34.1, design D2–D4). Escribe solo las
/// colecciones <c>ci_*</c> de MongoDB. Cada efecto es idempotente por clave natural, porque MongoDB standalone no
/// ofrece transacciones de varios documentos; el registro en <c>ci_inbox</c> se escribe después del efecto, así que
/// un reproceso tras una caída repite un efecto idempotente (design D3).
/// </summary>
public sealed class ProyectorConsolidadoInstitucional
{
    public const string NombreConsumidor = "s6.consolidado-institucional";

    public const string EventoPeriodoAbierto = "PeriodoAbierto.v1";
    public const string EventoPeriodoMarcadoActual = "PeriodoMarcadoActual.v1";
    public const string EventoPostulacionRecibida = "PostulacionRecibida.v1";
    public const string EventoBecaActivada = "BecaActivada.v1";
    public const string EventoBecaSuspendida = "BecaSuspendida.v1";
    public const string EventoBecaRevocada = "BecaRevocada.v1";
    public const string EventoBecaInactivada = "BecaInactivada.v1";
    public const string EventoPagoConfirmado = "PagoConfirmado.v1";
    public const string EventoPagoFallido = "PagoFallido.v1";
    public const string EventoPagoDevuelto = "PagoDevuelto.v1";
    public const string EventoAporteRegistrado = "AporteRegistrado.v1";

    /// <summary>Los 11 eventos que consume (routing keys de la cola <c>s6.consolidado-institucional</c>).</summary>
    public static readonly IReadOnlyList<string> EventosConsumidos =
    [
        EventoPeriodoAbierto, EventoPeriodoMarcadoActual, EventoPostulacionRecibida,
        EventoBecaActivada, EventoBecaSuspendida, EventoBecaRevocada, EventoBecaInactivada,
        EventoPagoConfirmado, EventoPagoFallido, EventoPagoDevuelto, EventoAporteRegistrado
    ];

    private const int CodigoClaveDuplicada = 11000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ColeccionesConsolidado _c;
    private readonly IRelojNegocio _reloj;

    public ProyectorConsolidadoInstitucional(ColeccionesConsolidado colecciones, IRelojNegocio reloj)
    {
        _c = colecciones;
        _reloj = reloj;
    }

    public async Task<ResultadoConsumoEvento> ProcesarEventoAsync(
        Guid eventId,
        string eventType,
        string payloadJson,
        DateTimeOffset ocurridoEnUtc,
        CancellationToken ct = default)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("EventId obligatorio para idempotencia Inbox.", nameof(eventId));
        }

        var tipo = (eventType ?? string.Empty).Trim();
        if (!EventosConsumidos.Contains(tipo))
        {
            return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        var idInbox = $"{NombreConsumidor}:{eventId}";
        if (await _c.InboxCol.Find(i => i.Id == idInbox).AnyAsync(ct))
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        var instante = ocurridoEnUtc.UtcDateTime;
        switch (tipo)
        {
            case EventoPeriodoAbierto:
                await RegistrarPeriodoAsync(Leer<PeriodoAbiertoV1>(payloadJson).CodigoPeriodo, null, ct);
                break;

            case EventoPeriodoMarcadoActual:
                var marcado = Leer<PeriodoMarcadoActualV1>(payloadJson);
                await RegistrarPeriodoAsync(marcado.CodigoPeriodo, instante, ct);
                if (!string.IsNullOrWhiteSpace(marcado.CodigoPeriodoAnterior))
                {
                    await RegistrarPeriodoAsync(marcado.CodigoPeriodoAnterior, null, ct);
                }

                break;

            case EventoPostulacionRecibida:
                await ProyectarPostulacionAsync(Leer<PostulacionRecibidaV1>(payloadJson), ct);
                break;

            case EventoBecaActivada:
                var activada = Leer<BecaActivadaV1>(payloadJson);
                await ProyectarTransicionAsync(activada.BecaId, activada.PostulanteId, activada.ProgramaId,
                    activada.PostulacionId, activada.UniversidadId, activada.CodigoPeriodo, EstadoBecaProyectado.Activa, eventId, instante, ct);
                break;

            case EventoBecaSuspendida:
                var suspendida = Leer<BecaSuspendidaV1>(payloadJson);
                await ProyectarTransicionAsync(suspendida.BecaId, suspendida.PostulanteId, suspendida.ProgramaId,
                    null, null, suspendida.CodigoPeriodo, EstadoBecaProyectado.Suspendida, eventId, instante, ct);
                break;

            case EventoBecaRevocada:
                var revocada = Leer<BecaRevocadaV1>(payloadJson);
                await ProyectarTransicionAsync(revocada.BecaId, revocada.PostulanteId, revocada.ProgramaId,
                    null, null, revocada.CodigoPeriodo, EstadoBecaProyectado.Revocada, eventId, instante, ct);
                break;

            case EventoBecaInactivada:
                var inactivada = Leer<BecaInactivadaV1>(payloadJson);
                await ProyectarTransicionAsync(inactivada.BecaId, inactivada.PostulanteId, inactivada.ProgramaId,
                    null, null, inactivada.CodigoPeriodo, EstadoBecaProyectado.Inactiva, eventId, instante, ct);
                break;

            case EventoPagoConfirmado:
                await ProyectarPagoConfirmadoAsync(Leer<PagoConfirmadoV1>(payloadJson), instante, ct);
                break;

            case EventoPagoFallido:
                var fallido = Leer<PagoFallidoV1>(payloadJson);
                await ProyectarIncidenciaAsync(fallido.PagoId, fallido.BecaId, fallido.CodigoPeriodo, "FALLIDO", instante, ct);
                break;

            case EventoPagoDevuelto:
                var devuelto = Leer<PagoDevueltoV1>(payloadJson);
                await ProyectarIncidenciaAsync(devuelto.PagoId, devuelto.BecaId, devuelto.CodigoPeriodo, "DEVUELTO", instante, ct);
                break;

            case EventoAporteRegistrado:
                await ProyectarAporteAsync(Leer<AporteRegistradoV1>(payloadJson), ct);
                break;
        }

        await RegistrarInboxAsync(idInbox, eventId, tipo, ct);
        return ResultadoConsumoEvento.PROCESADO;
    }

    private async Task RegistrarPeriodoAsync(string codigo, DateTime? marcadoActualDesde, CancellationToken ct)
    {
        var clave = ProyeccionConsolidadoMongo.ClavePeriodo(codigo);
        if (clave is null)
        {
            return;
        }

        var update = Builders<PeriodoDocumento>.Update.Set(p => p.Registrado, true);
        if (marcadoActualDesde is not null)
        {
            update = update.AddToSet(p => p.MarcadoActualDesdeUtc, marcadoActualDesde.Value);
        }
        else
        {
            update = update.SetOnInsert(p => p.MarcadoActualDesdeUtc, new List<DateTime>());
        }

        await _c.PeriodosCol.UpdateOneAsync(p => p.Codigo == clave, update, new UpdateOptions { IsUpsert = true }, ct);
    }

    private Task ProyectarPostulacionAsync(PostulacionRecibidaV1 e, CancellationToken ct)
    {
        var documento = new PostulacionDocumento
        {
            PostulacionId = e.PostulacionId.ToString(),
            PostulanteId = e.PostulanteId.ToString(),
            ProgramaId = e.ProgramaId.ToString(),
            CodigoPeriodo = ProyeccionConsolidadoMongo.ClavePeriodo(e.CodigoPeriodo) ?? e.CodigoPeriodo,
            UniversidadId = e.UniversidadId.ToString(),
            Carrera = e.Carrera,
            CarreraNormalizada = NormalizadorCarrera.Normalizar(e.Carrera),
            RecibidaEnUtc = e.RecibidaEnUtc.UtcDateTime
        };

        return _c.PostulacionesCol.ReplaceOneAsync(
            p => p.PostulacionId == documento.PostulacionId,
            documento,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    private async Task ProyectarTransicionAsync(
        Guid becaId,
        Guid postulanteId,
        Guid programaId,
        Guid? postulacionId,
        Guid? universidadId,
        string? codigoPeriodo,
        EstadoBecaProyectado estado,
        Guid eventId,
        DateTime instante,
        CancellationToken ct)
    {
        var id = becaId.ToString();
        var periodo = await ResolverPeriodoTransicionAsync(codigoPeriodo, instante, ct);

        var datos = Builders<BecaDocumento>.Update
            .Set(b => b.PostulanteId, postulanteId.ToString())
            .Set(b => b.ProgramaId, programaId.ToString());
        if (postulacionId is not null)
        {
            datos = datos.Set(b => b.PostulacionId, postulacionId.Value.ToString());
        }

        if (universidadId is not null)
        {
            datos = datos.Set(b => b.UniversidadIdBeca, universidadId.Value.ToString());
        }

        await _c.BecasCol.UpdateOneAsync(b => b.BecaId == id, datos, new UpdateOptions { IsUpsert = true }, ct);

        // La transición se agrega una sola vez por eventId, aunque el periodo de respaldo se resuelva distinto al reprocesar.
        var transicion = new TransicionDocumento
        {
            CodigoPeriodo = periodo,
            Estado = estado.ToString(),
            OcurridoEnUtc = instante,
            EventId = eventId.ToString()
        };
        var filtro = Builders<BecaDocumento>.Filter.And(
            Builders<BecaDocumento>.Filter.Eq(b => b.BecaId, id),
            Builders<BecaDocumento>.Filter.Not(
                Builders<BecaDocumento>.Filter.ElemMatch(b => b.Transiciones, t => t.EventId == transicion.EventId)));

        await _c.BecasCol.UpdateOneAsync(filtro, Builders<BecaDocumento>.Update.Push(b => b.Transiciones, transicion), cancellationToken: ct);
    }

    private async Task ProyectarPagoConfirmadoAsync(PagoConfirmadoV1 e, DateTime instante, CancellationToken ct)
    {
        var id = e.PagoId.ToString();
        var periodo = await ResolverPeriodoAsync(e.CodigoPeriodo, instante, ct);

        // Una incidencia ya registrada no se borra: el pago marcado como fallido o devuelto nunca vuelve a contar.
        var update = Builders<PagoDocumento>.Update
            .Set(p => p.BecaId, e.BecaId.ToString())
            .Set(p => p.ProgramaId, e.ProgramaId.ToString())
            .Set(p => p.CodigoPeriodo, periodo)
            .Set(p => p.Monto, e.Monto)
            .Set(p => p.Moneda, e.Moneda)
            .Set(p => p.Confirmado, true);

        await _c.PagosCol.UpdateOneAsync(p => p.PagoId == id, update, new UpdateOptions { IsUpsert = true }, ct);
    }

    private async Task ProyectarIncidenciaAsync(
        Guid pagoId,
        Guid becaId,
        string? codigoPeriodo,
        string incidencia,
        DateTime instante,
        CancellationToken ct)
    {
        var id = pagoId.ToString();
        var periodo = await ResolverPeriodoAsync(codigoPeriodo, instante, ct);

        var update = Builders<PagoDocumento>.Update
            .Set(p => p.BecaId, becaId.ToString())
            .Set(p => p.Incidencia, incidencia)
            .SetOnInsert(p => p.CodigoPeriodo, periodo)
            .SetOnInsert(p => p.Confirmado, false)
            .SetOnInsert(p => p.Monto, 0m)
            .SetOnInsert(p => p.Moneda, CalculadoraConsolidadoInstitucional.MonedaPorDefecto);

        await _c.PagosCol.UpdateOneAsync(p => p.PagoId == id, update, new UpdateOptions { IsUpsert = true }, ct);
    }

    private Task ProyectarAporteAsync(AporteRegistradoV1 e, CancellationToken ct)
    {
        var documento = new AporteDocumento
        {
            AporteId = e.AporteId.ToString(),
            ProgramaId = e.ProgramaId.ToString(),
            CodigoPeriodo = ProyeccionConsolidadoMongo.ClavePeriodo(e.CodigoPeriodo) ?? e.CodigoPeriodo,
            Monto = e.Monto,
            Moneda = e.Moneda
        };

        return _c.AportesCol.ReplaceOneAsync(
            a => a.AporteId == documento.AporteId,
            documento,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    /// <summary>
    /// Periodo de un cambio de estado de la beca (design D4). El cambio rige desde que ocurre: si el evento trae un
    /// periodo posterior al que S6 tenía como actual en ese instante (por ejemplo, la reanudación publica el último
    /// tramo de la beca), se ubica en el periodo actual de ese instante. Sin periodo en el evento, también.
    /// </summary>
    private async Task<string?> ResolverPeriodoTransicionAsync(string? codigoPeriodo, DateTime instante, CancellationToken ct)
    {
        var periodos = await _c.PeriodosCol.Find(FilterDefinition<PeriodoDocumento>.Empty).ToListAsync(ct);
        var actualEnInstante = PeriodosConsolidado.PeriodoActualEn(periodos, instante);
        var delEvento = ProyeccionConsolidadoMongo.ClavePeriodo(codigoPeriodo);

        if (delEvento is null)
        {
            return actualEnInstante;
        }

        return actualEnInstante is not null
            && CodigoPeriodoComparable.Crear(delEvento).CompareTo(CodigoPeriodoComparable.Crear(actualEnInstante)) > 0
                ? actualEnInstante
                : delEvento;
    }

    /// <summary>Periodo del evento o, si no lo trae, el que S6 tenía como actual en ese instante (design D4).</summary>
    private async Task<string?> ResolverPeriodoAsync(string? codigoPeriodo, DateTime instante, CancellationToken ct)
    {
        var clave = ProyeccionConsolidadoMongo.ClavePeriodo(codigoPeriodo);
        if (clave is not null)
        {
            return clave;
        }

        var periodos = await _c.PeriodosCol.Find(FilterDefinition<PeriodoDocumento>.Empty).ToListAsync(ct);
        return PeriodosConsolidado.PeriodoActualEn(periodos, instante);
    }

    private async Task RegistrarInboxAsync(string idInbox, Guid eventId, string tipo, CancellationToken ct)
    {
        try
        {
            await _c.InboxCol.InsertOneAsync(
                new InboxDocumento
                {
                    Id = idInbox,
                    Consumidor = NombreConsumidor,
                    EventId = eventId.ToString(),
                    EventType = tipo,
                    ProcesadoEnUtc = _reloj.AhoraUtc.UtcDateTime
                },
                cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Code == CodigoClaveDuplicada)
        {
            // Otro consumidor lo registró al mismo tiempo; el efecto ya era idempotente.
        }
    }

    /// <summary>Acepta el sobre IntegrationEventEnvelope (S4, S5) o el evento solo (S2, S3).</summary>
    private static T Leer<T>(string payloadJson) =>
        LectorEventoIntegracion.Deserializar<T>(payloadJson, JsonOptions);
}
