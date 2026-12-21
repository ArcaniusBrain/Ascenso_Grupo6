using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Mensajeria;

/// <summary>
/// Recibe <c>PeriodoMarcadoActual.v1</c> de S2 (HU-38.2; activar-becas-renovadas-al-iniciar-periodo) y guarda el inicio
/// de periodo pendiente en <c>s4_becas.inicios_periodo</c>. No recorre becas: el proceso programado
/// <c>ProcesarInicioPeriodoJob</c> las activa por lotes. Inbox e inicio en un solo <c>SaveChanges</c>; si ya hay un
/// inicio pendiente del mismo periodo no crea otro (HU-38.2 E8).
/// </summary>
public sealed class ProcesadorInicioPeriodo(BecaDbContext db, IRelojNegocio reloj)
{
    public const string NombreConsumidor = "s4.inicio-periodo";
    public const string EventoPeriodoMarcadoActual = "PeriodoMarcadoActual.v1";

    public static bool EsRelevante(string eventType) => eventType.Trim() == EventoPeriodoMarcadoActual;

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

        var tipo = eventType.Trim();
        if (!EsRelevante(tipo))
        {
            return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        var yaProcesado = await db.InboxMessages
            .AsNoTracking()
            .AnyAsync(x => x.ConsumerName == NombreConsumidor && x.EventId == eventId, ct);

        if (yaProcesado)
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        var evento = ProcesadorEventosBeneficios.Deserializar<PeriodoMarcadoActualV1>(payloadJson);
        var ahoraUtc = reloj.AhoraUtc;
        var marcadoEnUtc = LeerOcurridoEn(payloadJson) ?? ahoraUtc;

        var hayPendiente = await db.IniciosPeriodo.AnyAsync(
            i => i.CodigoPeriodo == evento.CodigoPeriodo && i.CompletadoUtc == null && i.ReemplazadoUtc == null,
            ct);

        if (!hayPendiente)
        {
            db.IniciosPeriodo.Add(new InicioPeriodo(Guid.NewGuid(), evento.CodigoPeriodo, marcadoEnUtc, ahoraUtc));
        }

        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, tipo, ahoraUtc), ct);
        await db.SaveChangesAsync(ct);

        return ResultadoConsumoEvento.PROCESADO;
    }

    /// <summary>
    /// <c>occurredAtUtc</c> del sobre <c>IntegrationEventEnvelope</c>: decide cuál periodo se marcó último cuando llegan
    /// dos casi a la vez (design, riesgo del orden de los eventos). Null si el mensaje no trae sobre.
    /// </summary>
    internal static DateTimeOffset? LeerOcurridoEn(string json)
    {
        using var documento = JsonDocument.Parse(json);
        if (documento.RootElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var propiedad in documento.RootElement.EnumerateObject())
        {
            if (string.Equals(propiedad.Name, "occurredAtUtc", StringComparison.OrdinalIgnoreCase) &&
                propiedad.Value.ValueKind == JsonValueKind.String &&
                propiedad.Value.TryGetDateTimeOffset(out var ocurrido))
            {
                return ocurrido;
            }
        }

        return null;
    }
}
