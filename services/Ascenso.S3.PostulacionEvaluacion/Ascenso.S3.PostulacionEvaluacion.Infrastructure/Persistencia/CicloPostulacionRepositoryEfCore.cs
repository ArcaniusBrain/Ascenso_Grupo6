using System.Text.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;

public sealed class CicloPostulacionRepositoryEfCore : ICicloPostulacionRepository
{
    private readonly PostulacionEvaluacionDbContext _db;

    public CicloPostulacionRepositoryEfCore(PostulacionEvaluacionDbContext db) => _db = db;

    public Task<CicloPostulacion?> ObtenerPorIdAsync(Guid cicloId, CancellationToken ct = default) =>
        _db.CiclosPostulacion.FirstOrDefaultAsync(c => c.Id == cicloId, ct);

    public async Task<IReadOnlyList<CicloPostulacion>> ListarAsync(
        Guid? programaId = null,
        string? codigoPeriodo = null,
        bool soloPublicados = false,
        IReadOnlyCollection<Guid>? programasPermitidos = null,
        CancellationToken ct = default)
    {
        IQueryable<CicloPostulacion> query = _db.CiclosPostulacion.AsNoTracking();

        if (soloPublicados)
        {
            query = query.Where(c => c.Publicado);
        }

        if (programaId.HasValue)
        {
            query = query.Where(c => c.ProgramaId == programaId.Value);
        }

        if (!string.IsNullOrWhiteSpace(codigoPeriodo))
        {
            var periodo = new CodigoPeriodo(codigoPeriodo);
            query = query.Where(c => c.CodigoPeriodo == periodo);
        }

        if (programasPermitidos is not null)
        {
            var idsPermitidos = programasPermitidos.ToArray();
            query = query.Where(c => idsPermitidos.Contains(c.ProgramaId));
        }

        return await query
            .OrderByDescending(c => c.FechaApertura)
            .ThenBy(c => c.Id)
            .ToListAsync(ct);
    }

    public async Task AgregarAsync(CicloPostulacion ciclo, CancellationToken ct = default)
    {
        await _db.CiclosPostulacion.AddAsync(ciclo, ct);
    }

    public Task<int> GuardarCambiosAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);
}

public sealed class EscritorOutboxPostulacionEvaluacionEfCore : IEscritorOutboxPostulacionEvaluacion
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PostulacionEvaluacionDbContext _db;

    public EscritorOutboxPostulacionEvaluacionEfCore(PostulacionEvaluacionDbContext db) => _db = db;

    public async Task RegistrarEventoAsync<TEvento>(
        Guid eventId,
        string eventType,
        int schemaVersion,
        TEvento payload,
        Guid correlationId,
        Guid causationId,
        DateTimeOffset occurredAtUtc,
        CancellationToken ct = default)
    {
        var payloadJson = JsonSerializer.Serialize(payload, JsonOptions);
        var mensaje = OutboxMessage.Crear(
            eventId,
            eventType,
            schemaVersion,
            payloadJson,
            correlationId,
            causationId,
            occurredAtUtc);

        await _db.OutboxMessages.AddAsync(mensaje, ct);
    }
}
