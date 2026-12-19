using System.Text.Json;
using Ascenso.Contracts;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Domain.Repositorios;
using Ascenso.SharedKernel.Trazabilidad;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S4.Becas.Infrastructure.Persistencia;

/// <summary>Repositorio EF Core del agregado <see cref="Beca"/> con tramos, suspensiones y solicitudes de pausa (RF-21, RF-27).</summary>
public sealed class BecaRepositoryEfCore(BecaDbContext db) : IBecaRepository
{
    public Task<Beca?> ObtenerPorIdAsync(Guid becaId, CancellationToken ct = default) =>
        db.Becas
            .Include(b => b.Tramos)
            .Include(b => b.Suspensiones)
            .Include(b => b.SolicitudesRenovacion)
            .Include(b => b.ExcepcionesRenovacion)
            .Include(b => b.Desembolsos)
                .ThenInclude(d => d.Pagos)
            .Include(b => b.ConsecuenciasPermanencia)
            .Include(b => b.SolicitudesPausa)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Id == becaId, ct);

    public Task<Beca?> ObtenerPorDesembolsoIdAsync(Guid desembolsoId, CancellationToken ct = default) =>
        db.Becas
            .Include(b => b.Tramos)
            .Include(b => b.Suspensiones)
            .Include(b => b.SolicitudesRenovacion)
            .Include(b => b.ExcepcionesRenovacion)
            .Include(b => b.Desembolsos)
                .ThenInclude(d => d.Pagos)
            .Include(b => b.ConsecuenciasPermanencia)
            .Include(b => b.SolicitudesPausa)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.Desembolsos.Any(d => d.Id == desembolsoId), ct);

    public Task<Beca?> ObtenerPorReservaRenovacionAsync(Guid reservaId, CancellationToken ct = default) =>
        db.Becas
            .Include(b => b.Tramos)
            .Include(b => b.Suspensiones)
            .Include(b => b.SolicitudesRenovacion)
            .Include(b => b.ExcepcionesRenovacion)
            .Include(b => b.Desembolsos)
                .ThenInclude(d => d.Pagos)
            .Include(b => b.ConsecuenciasPermanencia)
            .Include(b => b.SolicitudesPausa)
            .AsSplitQuery()
            .FirstOrDefaultAsync(b => b.SolicitudesRenovacion.Any(s => s.ReservaId == reservaId), ct);

    public async Task<IReadOnlyList<Guid>> ListarIdsConRevisionAlcanzadaAsync(DateOnly hoyCaracas, CancellationToken ct = default)
    {
        var ids = await (
            from s in db.Set<Suspension>().AsNoTracking()
            join b in db.Becas.AsNoTracking() on EF.Property<Guid>(s, "beca_id") equals b.Id
            where s.FinUtc == null &&
                  s.AvisoRevisionEnviadoUtc == null &&
                  s.Tipo == TipoSuspension.Suspension &&
                  s.FechaRevision != null &&
                  s.FechaRevision <= hoyCaracas &&
                  b.Estado == EstadoBeca.Suspendida
            select b.Id)
            .Distinct()
            .ToListAsync(ct);

        return ids;
    }

    public Task<bool> ExisteRevocacionConOperacionAsync(Guid becaId, Guid operationId, CancellationToken ct = default) =>
        ExisteDecisionConOperacionAsync(TipoDecision.REVOCACION, TipoSujeto.BECA, becaId, operationId, ct);

    public Task<bool> ExisteDecisionConOperacionAsync(
        TipoDecision tipo,
        TipoSujeto tipoSujeto,
        Guid sujetoId,
        Guid operationId,
        CancellationToken ct = default)
    {
        var idTexto = sujetoId.ToString("D");
        return db.RegistrosDecision
            .AsNoTracking()
            .AnyAsync(
                r => r.Tipo == tipo &&
                     r.Sujeto.Tipo == tipoSujeto &&
                     r.Sujeto.Id == idTexto &&
                     r.CorrelationId == operationId,
                ct);
    }
}

/// <summary>Cédula de la proyección local de personas de S4 (sin datos socioeconómicos).</summary>
public sealed class ReferenciaPersonasBecaEfCore(BecaDbContext db) : IReferenciaPersonasBeca
{
    public Task<string?> ObtenerCedulaAsync(Guid personaId, CancellationToken ct = default) =>
        db.ReferenciasPersonas
            .AsNoTracking()
            .Where(p => p.PersonaId == personaId)
            .Select(p => (string?)p.Cedula)
            .FirstOrDefaultAsync(ct);
}

/// <summary>
/// Unidad de trabajo de S4: confirma en una transacción local la beca (con su <c>Version</c>), el
/// <see cref="RegistroDecision"/> y los mensajes de Outbox (ADR-12, ADR-13, D-6) mediante
/// <see cref="UnidadAtomicaDecisiones"/>. Traduce el conflicto de versión a <see cref="ExcepcionConflictoConcurrencia"/>.
/// </summary>
public sealed class UnidadTrabajoBecasEfCore(BecaDbContext db) : IUnidadTrabajoBecas
{
    public const string Productor = "S4";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task ConfirmarDecisionAsync(
        RegistroDecision registro,
        IReadOnlyCollection<EventoIntegracionSaliente> eventos,
        CancellationToken ct = default)
    {
        try
        {
            await UnidadAtomicaDecisiones.ConfirmarAsync(
                db,
                _ => Task.FromResult(registro),
                eventos.Select(CrearMensaje).ToList(),
                ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ExcepcionConflictoConcurrencia(ex);
        }
    }

    public async Task ConfirmarAsync(IReadOnlyCollection<EventoIntegracionSaliente> eventos, CancellationToken ct = default)
    {
        var transaccionPropia = db.Database.IsRelational() && db.Database.CurrentTransaction is null;
        await using var transaccion = transaccionPropia ? await db.Database.BeginTransactionAsync(ct) : null;

        try
        {
            db.OutboxMessages.AddRange(eventos.Select(CrearMensaje));
            await db.SaveChangesAsync(ct);

            if (transaccion is not null)
            {
                await transaccion.CommitAsync(ct);
            }
        }
        catch (DbUpdateConcurrencyException ex)
        {
            if (transaccion is not null)
            {
                await transaccion.RollbackAsync(ct);
            }

            db.ChangeTracker.Clear();
            throw new ExcepcionConflictoConcurrencia(ex);
        }
        catch
        {
            if (transaccion is not null)
            {
                await transaccion.RollbackAsync(ct);
            }

            db.ChangeTracker.Clear();
            throw;
        }
    }

    /// <summary>Envuelve el evento en el sobre común de <c>Ascenso.Contracts</c> (contracts/EVENTOS_E_INTERFACES.md).</summary>
    public static OutboxMessage CrearMensaje(EventoIntegracionSaliente evento)
    {
        var eventId = Guid.NewGuid();
        var sobre = new IntegrationEventEnvelope<object>(
            eventId,
            evento.EventType,
            evento.SchemaVersion,
            evento.AggregateId,
            evento.OccurredAtUtc,
            Productor,
            evento.CorrelationId,
            evento.CorrelationId,
            evento.Payload);

        return OutboxMessage.Crear(
            eventId,
            evento.EventType,
            evento.SchemaVersion,
            JsonSerializer.Serialize(sobre, JsonOptions),
            evento.CorrelationId,
            evento.CorrelationId,
            evento.OccurredAtUtc);
    }
}
