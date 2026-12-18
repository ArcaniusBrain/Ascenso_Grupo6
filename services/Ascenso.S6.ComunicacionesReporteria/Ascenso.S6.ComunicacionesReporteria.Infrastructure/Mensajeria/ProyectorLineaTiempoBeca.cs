using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

/// <summary>
/// Proyector idempotente de linea_tiempo_beca (RF-28, HU-28.1; DDD v3.3 §18, D-14; ADR-13).
/// Consume DecisionRegistradaV1 de S4 y S5, acepta las decisiones con sujeto BECA y la aceptación de oferta
/// con becaId (otorgamiento), tolera duplicados y desorden, y escribe la marca de Inbox después del efecto.
/// </summary>
public sealed class ProyectorLineaTiempoBeca
{
    public const string NombreConsumidor = "s6.linea-tiempo-beca";
    public const string EventoDecisionRegistrada = "DecisionRegistradaV1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IProyeccionLineaTiempo _proyeccion;
    private readonly IRelojNegocio _reloj;
    private readonly ILogger<ProyectorLineaTiempoBeca> _logger;

    public ProyectorLineaTiempoBeca(
        IProyeccionLineaTiempo proyeccion,
        IRelojNegocio reloj,
        ILogger<ProyectorLineaTiempoBeca>? logger = null)
    {
        _proyeccion = proyeccion;
        _reloj = reloj;
        _logger = logger ?? NullLogger<ProyectorLineaTiempoBeca>.Instance;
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

        if (!EsDecisionRegistrada(eventType))
        {
            return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        if (await _proyeccion.ConsumoRegistradoAsync(NombreConsumidor, eventId, ct))
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        var decision = Deserializar(payloadJson);
        var clasificacion = CatalogoEventosLineaTiempo.Clasificar(
            decision.TipoDecision,
            decision.TipoSujeto,
            decision.SujetoId,
            decision.DatosResumenJson);

        if (clasificacion is null)
        {
            return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        var ahora = _reloj.AhoraUtc;
        var cabecera = await _proyeccion.ObtenerCabeceraAsync(clasificacion.BecaId, ct)
                       ?? CabeceraLineaTiempoBeca.Crear(clasificacion.BecaId, ahora);

        if (cabecera.Completar(decision.ProgramaId, decision.PropietarioUsuarioId, ahora))
        {
            _logger.LogWarning(
                "La decisión {RegistroDecisionId} trae programa o titular distintos a los ya proyectados para la beca {BecaId}; se conservan los primeros.",
                decision.RegistroDecisionId,
                clasificacion.BecaId);
        }

        if (clasificacion.Categoria == CategoriaEventoLineaTiempo.OTORGAMIENTO)
        {
            cabecera.RegistrarOtorgamiento(decision.OcurridoEnUtc, ahora);
        }

        await _proyeccion.GuardarCabeceraAsync(cabecera, ct);

        await _proyeccion.AgregarEventoSiNoExisteAsync(
            new EventoLineaTiempo(
                decision.RegistroDecisionId,
                clasificacion.BecaId,
                decision.TipoDecision.Trim(),
                clasificacion.Categoria,
                decision.OcurridoEnUtc,
                decision.EstadoAnterior,
                decision.EstadoNuevo,
                decision.Justificacion ?? string.Empty,
                decision.ActorRol ?? string.Empty,
                decision.ActorEsSistema,
                decision.ServicioOrigen ?? string.Empty,
                decision.DatosResumenJson),
            ct);

        // La marca de Inbox va después del efecto: un reproceso repite un efecto idempotente.
        await _proyeccion.RegistrarConsumoAsync(NombreConsumidor, eventId, eventType.Trim(), ahora, ct);

        return ResultadoConsumoEvento.PROCESADO;
    }

    private static bool EsDecisionRegistrada(string? eventType)
    {
        var tipo = (eventType ?? string.Empty).Trim();
        return string.Equals(tipo, EventoDecisionRegistrada, StringComparison.Ordinal)
               || string.Equals(tipo, "DecisionRegistrada.v1", StringComparison.Ordinal);
    }

    /// <summary>Acepta el sobre IntegrationEventEnvelope o el payload solo.</summary>
    private static DecisionRegistradaV1 Deserializar(string payloadJson)
    {
        using var documento = JsonDocument.Parse(payloadJson);
        var raiz = documento.RootElement;

        var cuerpo = raiz.ValueKind == JsonValueKind.Object
                     && raiz.TryGetProperty("payload", out var payload)
                     && payload.ValueKind == JsonValueKind.Object
            ? payload
            : raiz;

        return cuerpo.Deserialize<DecisionRegistradaV1>(JsonOptions)
               ?? throw new InvalidOperationException("No se pudo deserializar DecisionRegistradaV1.");
    }
}
