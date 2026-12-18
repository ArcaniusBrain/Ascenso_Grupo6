using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Mensajeria;

/// <summary>
/// Proyecta en <c>s4_becas.referencia_cumplimiento_becas</c> la última evaluación de cumplimiento de cada beca a partir de
/// <c>CumplimientoEvaluado.v1</c> de S5 (RF-26, HU-26.2; design.md §1 de resolver-solicitud-renovacion). Upsert por
/// beca que descarta evaluaciones más antiguas; Inbox y proyección en un solo <c>SaveChanges</c>. Es una proyección
/// (ACL), no un agregado: no genera RegistroDecision.
/// </summary>
public sealed class ProyectorCumplimientoBecas(BecaDbContext db, IRelojNegocio reloj)
{
    public const string NombreConsumidor = "s4.cumplimiento-becas";
    public const string EventoCumplimientoEvaluado = "CumplimientoEvaluado.v1";

    public static bool EsRelevante(string eventType) => eventType.Trim() == EventoCumplimientoEvaluado;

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

        var evento = ProcesadorEventosBeneficios.Deserializar<CumplimientoEvaluadoV1>(payloadJson);
        var actual = await db.CumplimientosBecas.FirstOrDefaultAsync(c => c.BecaId == evento.BecaId, ct);

        if (actual is null)
        {
            db.CumplimientosBecas.Add(new ReferenciaCumplimientoBeca(
                evento.BecaId,
                evento.EvaluacionCumplimientoId,
                evento.CodigoPeriodo,
                evento.Resultado,
                evento.EvaluadoUtc));
        }
        else
        {
            // Los eventos pueden llegar desordenados (garantía 4 de EVENTOS_E_INTERFACES.md): gana la más reciente.
            actual.Actualizar(evento.EvaluacionCumplimientoId, evento.CodigoPeriodo, evento.Resultado, evento.EvaluadoUtc);
        }

        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, tipo, reloj.AhoraUtc), ct);
        await db.SaveChangesAsync(ct);

        return ResultadoConsumoEvento.PROCESADO;
    }
}
