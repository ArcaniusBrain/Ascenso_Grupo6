using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.DobleBeneficio;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Mensajeria;

public enum ResultadoConsumoEvento
{
    PROCESADO = 1,
    DUPLICADO_OMITIDO = 2,
    EVENTO_NO_RELEVANTE = 3
}

/// <summary>
/// Procesa los eventos de <c>Beca</c> que afectan a <see cref="BeneficiosPersona"/> (DDD_v3.3, tabla de eventos de
/// dominio; ADR-13). Registra el <see cref="InboxMessage"/> en el mismo <see cref="BecaDbContext"/> que usa el handler,
/// de modo que el agregado y la marca de Inbox se confirman en una sola transacción (design.md, decisión 5).
/// </summary>
public sealed class ProcesadorEventosBeneficios(BecaDbContext db, ISender sender, IRelojNegocio reloj)
{
    public const string NombreConsumidor = "s4.beneficios-persona";
    public const string EventoBecaRevocada = "BecaRevocada.v1";

    /// <summary>
    /// Beca Inactiva por cierre de la ventana de renovación (RF-26) o por pausa vencida (RF-27, HU-27.2): deja de contar
    /// para el doble beneficio (C3, S6).
    /// </summary>
    public const string EventoBecaInactivada = "BecaInactivada.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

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
        if (tipo != EventoBecaRevocada && tipo != EventoBecaInactivada)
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

        // RF-22: BecaRevocada.v1; RF-26: BecaInactivada.v1 (una beca Inactiva no cuenta como activa, C3).
        var (becaId, postulanteId, nuevoEstado) = tipo == EventoBecaRevocada
            ? DatosRevocada(Deserializar<BecaRevocadaV1>(payloadJson))
            : DatosInactivada(Deserializar<BecaInactivadaV1>(payloadJson));

        // La marca queda pendiente en el contexto: la confirma el SaveChanges del handler junto con el agregado.
        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, tipo, reloj.AhoraUtc), ct);

        await sender.Send(
            new ExcluirBecaDelDobleBeneficioCommand(becaId, postulanteId, nuevoEstado),
            ct);

        // Si el handler no confirmó (persona sin beneficios registrados), se guarda solo la marca de Inbox.
        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(ct);
        }

        return ResultadoConsumoEvento.PROCESADO;
    }

    private static (Guid BecaId, Guid PostulanteId, EstadoBeca Estado) DatosRevocada(BecaRevocadaV1 evento) =>
        (evento.BecaId, evento.PostulanteId, EstadoBeca.Revocada);

    private static (Guid BecaId, Guid PostulanteId, EstadoBeca Estado) DatosInactivada(BecaInactivadaV1 evento) =>
        (evento.BecaId, evento.PostulanteId, EstadoBeca.Inactiva);

    /// <summary>Lee el payload directo o el campo <c>payload</c> del sobre <c>IntegrationEventEnvelope</c>.</summary>
    public static T Deserializar<T>(string json)
    {
        using var documento = JsonDocument.Parse(json);
        var raiz = documento.RootElement;

        if (raiz.ValueKind == JsonValueKind.Object)
        {
            foreach (var propiedad in raiz.EnumerateObject())
            {
                if (string.Equals(propiedad.Name, "payload", StringComparison.OrdinalIgnoreCase) &&
                    propiedad.Value.ValueKind == JsonValueKind.Object)
                {
                    return propiedad.Value.Deserialize<T>(JsonOptions)
                        ?? throw new InvalidOperationException($"No se pudo deserializar {typeof(T).Name}.");
                }
            }
        }

        return raiz.Deserialize<T>(JsonOptions)
            ?? throw new InvalidOperationException($"No se pudo deserializar {typeof(T).Name}.");
    }
}
