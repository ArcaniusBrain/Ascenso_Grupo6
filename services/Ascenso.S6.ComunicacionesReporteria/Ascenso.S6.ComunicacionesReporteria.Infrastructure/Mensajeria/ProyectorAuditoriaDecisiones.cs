using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;
using Ascenso.SharedKernel.Tiempo;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

/// <summary>
/// Proyector append-only e idempotente de <c>aud_decisiones</c> (RF-36, HU-36.1; design D2–D3).
/// Consume <c>DecisionRegistradaV1</c> (y <c>DecisionRegistrada.v1</c>), extrae únicamente <c>pagoId</c> y <c>metodo</c>
/// de <c>PAGO_REGISTRADO</c>/<c>PAGO_CONFIRMADO</c>, descarta el resto de <c>DatosResumenJson</c> y escribe la marca de
/// Inbox <c>aud_inbox</c> después del efecto.
/// </summary>
public sealed class ProyectorAuditoriaDecisiones
{
    public const string NombreConsumidor = "s6.auditoria-exportacion";
    public const string EventoDecisionRegistrada = "DecisionRegistradaV1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IEscritorProyeccionAuditoria _escritor;
    private readonly IRelojNegocio _reloj;

    public ProyectorAuditoriaDecisiones(IEscritorProyeccionAuditoria escritor, IRelojNegocio reloj)
    {
        _escritor = escritor;
        _reloj = reloj;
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

        var idInbox = $"{NombreConsumidor}:{eventId}";
        if (await _escritor.ExisteInboxAsync(idInbox, ct))
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        var decision = Deserializar(payloadJson);
        var (pagoIdExtraido, metodoPagoExtraido) = ExtraerDatosPago(decision.TipoDecision, decision.DatosResumenJson);

        var documento = new DecisionAuditoriaDocumento
        {
            RegistroDecisionId = decision.RegistroDecisionId.ToString("D"),
            TipoDecision = (decision.TipoDecision ?? string.Empty).Trim(),
            TipoSujeto = (decision.TipoSujeto ?? string.Empty).Trim(),
            SujetoId = (decision.SujetoId ?? string.Empty).Trim(),
            ProgramaId = decision.ProgramaId?.ToString("D"),
            PropietarioUsuarioId = decision.PropietarioUsuarioId?.ToString("D"),
            ActorUsuarioId = decision.ActorUsuarioId?.ToString("D"),
            ActorRol = (decision.ActorRol ?? string.Empty).Trim(),
            ActorEsSistema = decision.ActorEsSistema,
            OcurridoEnUtc = decision.OcurridoEnUtc.UtcDateTime,
            Justificacion = decision.Justificacion ?? string.Empty,
            EstadoAnterior = string.IsNullOrWhiteSpace(decision.EstadoAnterior) ? null : decision.EstadoAnterior.Trim(),
            EstadoNuevo = string.IsNullOrWhiteSpace(decision.EstadoNuevo) ? null : decision.EstadoNuevo.Trim(),
            ServicioOrigen = (decision.ServicioOrigen ?? string.Empty).Trim(),
            PagoIdExtraido = pagoIdExtraido?.ToString("D"),
            MetodoPagoExtraido = metodoPagoExtraido
        };

        await _escritor.InsertarDecisionSiNoExisteAsync(documento, ct);

        // La marca de Inbox va después de la inserción append-only: un reproceso nunca altera ni duplica registros.
        await _escritor.RegistrarInboxAsync(idInbox, NombreConsumidor, eventId, eventType.Trim(), _reloj.AhoraUtc.UtcDateTime, ct);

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

    /// <summary>
    /// Extrae únicamente <c>pagoId</c> y <c>metodo</c> para decisiones de pago y descarta el resto del JSON crudo.
    /// </summary>
    private static (Guid? PagoId, string? Metodo) ExtraerDatosPago(string? tipoDecision, string? datosResumenJson)
    {
        var tipo = (tipoDecision ?? string.Empty).Trim();
        if (!string.Equals(tipo, "PAGO_REGISTRADO", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(tipo, "PAGO_CONFIRMADO", StringComparison.OrdinalIgnoreCase))
        {
            return (null, null);
        }

        if (string.IsNullOrWhiteSpace(datosResumenJson))
        {
            return (null, null);
        }

        try
        {
            using var doc = JsonDocument.Parse(datosResumenJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (null, null);
            }

            Guid? pagoId = null;
            string? metodo = null;

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                if (string.Equals(prop.Name, "pagoId", StringComparison.OrdinalIgnoreCase)
                    && prop.Value.ValueKind == JsonValueKind.String
                    && Guid.TryParse(prop.Value.GetString(), out var parsed)
                    && parsed != Guid.Empty)
                {
                    pagoId = parsed;
                }
                else if (string.Equals(prop.Name, "metodo", StringComparison.OrdinalIgnoreCase)
                         && prop.Value.ValueKind == JsonValueKind.String)
                {
                    var valor = prop.Value.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(valor))
                    {
                        metodo = valor;
                    }
                }
            }

            return (pagoId, metodo);
        }
        catch (JsonException)
        {
            return (null, null);
        }
    }
}
