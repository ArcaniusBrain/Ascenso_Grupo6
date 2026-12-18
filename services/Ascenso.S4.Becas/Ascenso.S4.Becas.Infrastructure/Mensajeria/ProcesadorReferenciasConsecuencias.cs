using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Mensajeria;

/// <summary>
/// Proyecta en s4_becas la política de consecuencias de S2 y los casos "No cumple" de S5 (RF-25, HU-25.2;
/// design.md §4). Mismo patrón Inbox que <see cref="ProcesadorEventosBeneficios"/>: la marca y la proyección se
/// confirman en un solo <c>SaveChanges</c>. Son proyecciones (ACL), no agregados: no generan RegistroDecision.
/// </summary>
public sealed class ProcesadorReferenciasConsecuencias(BecaDbContext db, IRelojNegocio reloj)
{
    public const string NombreConsumidor = "s4.referencias-consecuencias";
    public const string EventoPoliticaConsecuencias = "PoliticaConsecuenciasConfigurada.v1";
    public const string EventoIncumplimientoDetectado = "IncumplimientoDetectado.v1";

    public static bool EsRelevante(string eventType) =>
        eventType.Trim() is EventoPoliticaConsecuencias or EventoIncumplimientoDetectado;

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

        if (tipo == EventoPoliticaConsecuencias)
        {
            await ProyectarPoliticaAsync(ProcesadorEventosBeneficios.Deserializar<PoliticaConsecuenciasConfiguradaV1>(payloadJson), ct);
        }
        else
        {
            await ProyectarCasoAsync(ProcesadorEventosBeneficios.Deserializar<IncumplimientoDetectadoV1>(payloadJson), ct);
        }

        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, tipo, reloj.AhoraUtc), ct);
        await db.SaveChangesAsync(ct);

        return ResultadoConsumoEvento.PROCESADO;
    }

    /// <summary>Upsert de la foto completa; una foto igual o más vieja que la proyectada se ignora.</summary>
    private async Task ProyectarPoliticaAsync(PoliticaConsecuenciasConfiguradaV1 evento, CancellationToken ct)
    {
        var actual = await db.PoliticasConsecuencias.FirstOrDefaultAsync(p => p.ProgramaId == evento.ProgramaId, ct);
        var contempladas = evento.Contempladas ?? [];

        if (actual is null)
        {
            db.PoliticasConsecuencias.Add(
                new ReferenciaPoliticaConsecuencias(evento.ProgramaId, contempladas, evento.ActualizadoEnUtc));
            return;
        }

        actual.Actualizar(contempladas, evento.ActualizadoEnUtc);
    }

    /// <summary>Inserción idempotente: si el caso ya está proyectado no se reescribe.</summary>
    private async Task ProyectarCasoAsync(IncumplimientoDetectadoV1 evento, CancellationToken ct)
    {
        var existe = await db.CasosIncumplimiento
            .AnyAsync(c => c.EvaluacionCumplimientoId == evento.EvaluacionCumplimientoId, ct);

        if (existe)
        {
            return;
        }

        db.CasosIncumplimiento.Add(new CasoIncumplimientoLocal(
            evento.EvaluacionCumplimientoId,
            evento.ReporteId,
            evento.BecaId,
            evento.CodigoPeriodo,
            evento.CondicionesIncumplidas ?? [],
            reloj.AhoraUtc));
    }
}
