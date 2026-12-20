using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S5.SeguimientoAcademico.Application.CasosDeUso.LotesReportes;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Mensajeria;

/// <summary>
/// Consumo idempotente de <c>LoteAcademicoRecibido.v1</c> (HU-24.3, design.md §2). La marca de Inbox se escribe después
/// de procesar: si el proceso se interrumpe, el mensaje vuelve y continúa con las filas pendientes.
/// </summary>
public sealed class ProcesadorLotesAcademicos(SeguimientoDbContext db, ISender sender, IRelojNegocio reloj)
{
    public const string NombreConsumidor = "s5.lotes-academicos";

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

        if (eventType.Trim() != RecibirLoteReportesHandler.NombreEvento)
        {
            return ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
        }

        if (await db.InboxMessages.AsNoTracking().AnyAsync(x => x.ConsumerName == NombreConsumidor && x.EventId == eventId, ct))
        {
            return ResultadoConsumoEvento.DUPLICADO_OMITIDO;
        }

        var evento = ProyectorReferenciasSeguimiento.Deserializar<LoteAcademicoRecibidoV1>(payloadJson);
        await sender.Send(new ProcesarLoteReportesCommand(evento.UniversidadId, evento.LoteId), ct);

        await db.InboxMessages.AddAsync(InboxMessage.Crear(NombreConsumidor, eventId, eventType, reloj.AhoraUtc), ct);
        await db.SaveChangesAsync(ct);
        return ResultadoConsumoEvento.PROCESADO;
    }
}
