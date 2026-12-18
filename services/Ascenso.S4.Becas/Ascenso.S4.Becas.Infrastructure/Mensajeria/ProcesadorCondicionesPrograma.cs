using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Mensajeria;

/// <summary>
/// Proyecta en <c>s4_becas.referencia_pausa_programas</c> la duración máxima de pausa que S2 publica en
/// <c>CondicionesPermanenciaConfiguradas.v1</c> (HU-11.2 → RF-27; design.md §2). Mismo patrón Inbox que
/// <see cref="ProcesadorReferenciasConsecuencias"/>: la marca y la proyección se confirman en un solo
/// <c>SaveChanges</c>. Solo usa <c>DuracionMaxPausaMeses</c>; las demás condiciones son de RF-15 (Leonel) y de S5.
/// Llega por la misma cola del consumidor de S4 (<see cref="ConsumidorEventosBecaRabbitMqWorker"/>).
/// </summary>
public sealed class ProcesadorCondicionesPrograma(BecaDbContext db, IRelojNegocio reloj)
{
    public const string NombreConsumidor = "s4.referencia-pausa-programas";
    public const string EventoCondicionesPermanencia = "CondicionesPermanenciaConfiguradas.v1";

    public static bool EsRelevante(string eventType) => eventType.Trim() == EventoCondicionesPermanencia;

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

        var evento = ProcesadorEventosBeneficios.Deserializar<CondicionesPermanenciaConfiguradasV1>(payloadJson);
        var actual = await db.ReferenciasPausaProgramas.FirstOrDefaultAsync(r => r.ProgramaId == evento.ProgramaId, ct);

        if (actual is null)
        {
            db.ReferenciasPausaProgramas.Add(
                new ReferenciaPausaPrograma(evento.ProgramaId, evento.DuracionMaxPausaMeses, evento.ActualizadoEnUtc));
        }
        else
        {
            // Una foto igual o más vieja que la proyectada se ignora (regla del contrato).
            actual.Actualizar(evento.DuracionMaxPausaMeses, evento.ActualizadoEnUtc);
        }

        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, tipo, reloj.AhoraUtc), ct);
        await db.SaveChangesAsync(ct);

        return ResultadoConsumoEvento.PROCESADO;
    }
}
