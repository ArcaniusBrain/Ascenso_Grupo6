using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Mensajeria;

/// <summary>
/// Proyecta en <c>s4_becas.costos_matricula_vigentes</c> el costo de matrícula vigente que S2 publica en
/// <c>CostoMatriculaVigente.v1</c> (HU-14.2 → HU-16.1, C2). Mismo patrón Inbox que
/// <see cref="ProcesadorCondicionesPrograma"/>: la marca y la proyección se confirman en un solo
/// <c>SaveChanges</c>. Conserva siempre la versión más reciente (por <c>VersionRegistro</c> y luego
/// <c>VigenteDesdeUtc</c>), en paridad con <c>UniversidadAliada.CostoVigente</c> en S2.
/// </summary>
public sealed class ProcesadorCostoMatricula(BecaDbContext db, IRelojNegocio reloj)
{
    public const string NombreConsumidor = "s4.costos-matricula";
    public const string EventoCostoMatriculaVigente = "CostoMatriculaVigente.v1";

    public static bool EsRelevante(string eventType) => eventType.Trim() == EventoCostoMatriculaVigente;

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

        var evento = ProcesadorEventosBeneficios.Deserializar<CostoMatriculaVigenteV1>(payloadJson);
        var moneda = string.IsNullOrWhiteSpace(evento.Moneda) ? "USD" : evento.Moneda.Trim().ToUpperInvariant();
        var actual = await db.CostosMatriculaVigentes.FirstOrDefaultAsync(
            c => c.UniversidadId == evento.UniversidadId && c.CodigoPeriodo == evento.CodigoPeriodo,
            ct);

        if (actual is null)
        {
            db.CostosMatriculaVigentes.Add(new ReferenciaCostoMatricula(
                evento.UniversidadId,
                evento.CodigoPeriodo,
                evento.Monto,
                moneda,
                evento.VigenteDesdeUtc,
                evento.VersionRegistro));
        }
        else
        {
            actual.Actualizar(evento.Monto, moneda, evento.VersionRegistro, evento.VigenteDesdeUtc);
        }

        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, tipo, reloj.AhoraUtc), ct);
        await db.SaveChangesAsync(ct);

        return ResultadoConsumoEvento.PROCESADO;
    }
}
