using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Impacto;

/// <summary>
/// Adaptador MongoDB del modelo de lectura CQRS de reportes de impacto a donantes (RF-33, ADR-07).
/// Todas las escrituras son idempotentes y tolerantes a llegada fuera de orden de <c>PagoFallido.v1</c> / <c>PagoDevuelto.v1</c>.
/// </summary>
public sealed class ProyeccionImpactoMongo : IRepositorioProyeccionImpacto, IAlmacenProyeccionImpacto
{
    private const int CodigoClaveDuplicada = 11000;
    private readonly ColeccionesImpacto _c;

    public ProyeccionImpactoMongo(ColeccionesImpacto colecciones)
    {
        _c = colecciones;
    }

    // ── Consultas CQRS (IRepositorioProyeccionImpacto) ──

    public Task<bool> ExistePeriodoEnCalendarioAsync(string codigoPeriodo, CancellationToken ct = default)
    {
        var codigo = codigoPeriodo.Trim();
        return _c.PeriodosCol.Find(p => p.CodigoPeriodo == codigo).AnyAsync(ct);
    }

    public async Task<IReadOnlyList<AporteDonanteProyectado>> ObtenerAportesDonanteEnPeriodoAsync(
        Guid donanteId,
        string codigoPeriodo,
        CancellationToken ct = default)
    {
        var did = donanteId.ToString();
        var periodo = codigoPeriodo.Trim();
        var docs = await _c.AportesCol
            .Find(a => a.DonanteId == did && a.CodigoPeriodo == periodo)
            .ToListAsync(ct);

        return docs
            .Select(a => new AporteDonanteProyectado(
                Guid.Parse(a.DonanteId),
                a.NombreDonante,
                Guid.Parse(a.ProgramaId),
                a.NombrePrograma,
                a.CodigoPeriodo,
                a.MontoAportado,
                a.Moneda))
            .ToList();
    }

    public async Task<IReadOnlyList<BecarioProyectadoEntrada>> ObtenerBecariosDeProgramasAsync(
        IReadOnlyCollection<Guid> programaIds,
        CancellationToken ct = default)
    {
        if (programaIds.Count == 0)
        {
            return [];
        }

        var pids = programaIds.Select(id => id.ToString()).Distinct().ToList();
        var filtro = Builders<BecarioImpactoDocumento>.Filter.In(b => b.ProgramaId, pids);
        var docs = await _c.BecariosCol.Find(filtro).ToListAsync(ct);

        return docs
            .Select(b => new BecarioProyectadoEntrada(
                Guid.Parse(b.BecarioId),
                Guid.Parse(b.ProgramaId),
                b.NombreCompleto,
                b.Cedula,
                b.Universidad,
                b.Carrera,
                IngresoFamiliarSensible: null,
                ComposicionFamiliarSensible: null))
            .ToList();
    }

    public async Task<IReadOnlyList<DesembolsoProyectadoEntrada>> ObtenerDesembolsosEnPeriodoAsync(
        IReadOnlyCollection<Guid> programaIds,
        string codigoPeriodo,
        CancellationToken ct = default)
    {
        if (programaIds.Count == 0)
        {
            return [];
        }

        var pids = programaIds.Select(id => id.ToString()).Distinct().ToList();
        var periodo = codigoPeriodo.Trim();
        var filtro = Builders<DesembolsoImpactoDocumento>.Filter.And(
            Builders<DesembolsoImpactoDocumento>.Filter.In(d => d.ProgramaId, pids),
            Builders<DesembolsoImpactoDocumento>.Filter.Eq(d => d.CodigoPeriodo, periodo));

        var docs = await _c.DesembolsosCol.Find(filtro).ToListAsync(ct);

        return docs
            .Select(d => new DesembolsoProyectadoEntrada(
                Guid.Parse(d.ProgramaId),
                d.CodigoPeriodo,
                d.Monto,
                d.Moneda,
                Enum.Parse<EstadoDesembolsoProyectado>(d.Estado)))
            .ToList();
    }

    public async Task<IReadOnlyList<ReporteAcademicoProyectadoEntrada>> ObtenerReportesAcademicosEnPeriodoAsync(
        IReadOnlyCollection<Guid> programaIds,
        string codigoPeriodo,
        CancellationToken ct = default)
    {
        if (programaIds.Count == 0)
        {
            return [];
        }

        var pids = programaIds.Select(id => id.ToString()).Distinct().ToList();
        var periodo = codigoPeriodo.Trim();
        var filtro = Builders<ReporteAcademicoImpactoDocumento>.Filter.And(
            Builders<ReporteAcademicoImpactoDocumento>.Filter.In(r => r.ProgramaId, pids),
            Builders<ReporteAcademicoImpactoDocumento>.Filter.Eq(r => r.CodigoPeriodo, periodo));

        var docs = await _c.ReportesAcademicosCol.Find(filtro).ToListAsync(ct);

        return docs
            .Select(r => new ReporteAcademicoProyectadoEntrada(
                Guid.Parse(r.BecarioId),
                Guid.Parse(r.ProgramaId),
                r.CodigoPeriodo,
                r.Promedio,
                r.MateriasAprobadas,
                r.MateriasReprobadas,
                Enum.Parse<OrigenReporteAcademicoProyectado>(r.Origen)))
            .ToList();
    }

    // ── Escrituras idempotentes del proyector (IAlmacenProyeccionImpacto) ──

    public Task<bool> ExisteInboxAsync(string consumidor, Guid eventId, CancellationToken ct = default)
    {
        var idInbox = ConstruirIdInbox(consumidor, eventId);
        return _c.InboxCol.Find(i => i.Id == idInbox).AnyAsync(ct);
    }

    public async Task RegistrarInboxAsync(
        string consumidor,
        Guid eventId,
        string eventType,
        DateTimeOffset procesadoEnUtc,
        CancellationToken ct = default)
    {
        try
        {
            await _c.InboxCol.InsertOneAsync(
                new InboxImpactoDocumento
                {
                    Id = ConstruirIdInbox(consumidor, eventId),
                    Consumidor = consumidor,
                    EventId = eventId.ToString(),
                    EventType = eventType,
                    ProcesadoEnUtc = procesadoEnUtc.UtcDateTime
                },
                cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Code == CodigoClaveDuplicada)
        {
            // Duplicado concurrente; la proyección ya era idempotente.
        }
    }

    public Task AsegurarPeriodoAsync(string codigoPeriodo, CancellationToken ct = default)
    {
        var codigo = codigoPeriodo.Trim();
        if (string.IsNullOrWhiteSpace(codigo))
        {
            return Task.CompletedTask;
        }

        var update = Builders<PeriodoImpactoDocumento>.Update.SetOnInsert(p => p.CodigoPeriodo, codigo);
        return _c.PeriodosCol.UpdateOneAsync(
            p => p.CodigoPeriodo == codigo,
            update,
            new UpdateOptions { IsUpsert = true },
            ct);
    }

    public async Task<string?> ObtenerPeriodoMasRecienteAsync(CancellationToken ct = default)
    {
        var doc = await _c.PeriodosCol
            .Find(FilterDefinition<PeriodoImpactoDocumento>.Empty)
            .SortByDescending(p => p.CodigoPeriodo)
            .FirstOrDefaultAsync(ct);

        return doc?.CodigoPeriodo;
    }

    public async Task UpsertAporteAsync(
        Guid aporteId,
        Guid donanteId,
        string nombreDonante,
        Guid programaId,
        string codigoPeriodo,
        decimal monto,
        string moneda,
        CancellationToken ct = default)
    {
        var aid = aporteId.ToString();
        var pid = programaId.ToString();

        var nombreExistente = await _c.AportesCol
            .Find(a => a.ProgramaId == pid)
            .Project(a => a.NombrePrograma)
            .FirstOrDefaultAsync(ct);

        var nombrePrograma = !string.IsNullOrWhiteSpace(nombreExistente)
            ? nombreExistente
            : $"Programa {pid[..8]}";

        var doc = new AporteImpactoDocumento
        {
            AporteId = aid,
            DonanteId = donanteId.ToString(),
            NombreDonante = nombreDonante,
            ProgramaId = pid,
            NombrePrograma = nombrePrograma,
            CodigoPeriodo = codigoPeriodo.Trim(),
            MontoAportado = monto,
            Moneda = moneda
        };

        await _c.AportesCol.ReplaceOneAsync(
            a => a.AporteId == aid,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    public Task UpsertPagoConfirmadoAsync(
        Guid pagoId,
        Guid programaId,
        string codigoPeriodo,
        decimal monto,
        string moneda,
        CancellationToken ct = default)
    {
        var id = pagoId.ToString();
        // SetOnInsert para Estado asegura que si PagoFallido/PagoDevuelto llegó antes, no se revierte a CONFIRMADO.
        var update = Builders<DesembolsoImpactoDocumento>.Update
            .Set(d => d.ProgramaId, programaId.ToString())
            .Set(d => d.CodigoPeriodo, codigoPeriodo.Trim())
            .Set(d => d.Monto, monto)
            .Set(d => d.Moneda, moneda)
            .SetOnInsert(d => d.Estado, EstadoDesembolsoProyectado.CONFIRMADO.ToString());

        return _c.DesembolsosCol.UpdateOneAsync(
            d => d.PagoId == id,
            update,
            new UpdateOptions { IsUpsert = true },
            ct);
    }

    public Task MarcarIncidenciaPagoAsync(
        Guid pagoId,
        EstadoDesembolsoProyectado estadoIncidencia,
        string? codigoPeriodo = null,
        CancellationToken ct = default)
    {
        var id = pagoId.ToString();
        var update = Builders<DesembolsoImpactoDocumento>.Update
            .Set(d => d.Estado, estadoIncidencia.ToString())
            .SetOnInsert(d => d.ProgramaId, Guid.Empty.ToString())
            .SetOnInsert(d => d.CodigoPeriodo, string.IsNullOrWhiteSpace(codigoPeriodo) ? string.Empty : codigoPeriodo.Trim())
            .SetOnInsert(d => d.Monto, 0m)
            .SetOnInsert(d => d.Moneda, "USD");

        return _c.DesembolsosCol.UpdateOneAsync(
            d => d.PagoId == id,
            update,
            new UpdateOptions { IsUpsert = true },
            ct);
    }

    public Task UpsertBecarioAsync(
        Guid id,
        Guid becarioId,
        Guid programaId,
        string nombreCompleto,
        string cedula,
        string universidad,
        string carrera,
        CancellationToken ct = default)
    {
        var doc = new BecarioImpactoDocumento
        {
            Id = id.ToString(),
            BecarioId = becarioId.ToString(),
            ProgramaId = programaId.ToString(),
            NombreCompleto = nombreCompleto,
            Cedula = cedula,
            Universidad = universidad,
            Carrera = carrera
        };

        return _c.BecariosCol.ReplaceOneAsync(
            b => b.Id == doc.Id,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    public Task UpsertReporteAcademicoAsync(
        Guid id,
        Guid becarioId,
        Guid programaId,
        string codigoPeriodo,
        decimal promedio,
        int materiasAprobadas,
        int materiasReprobadas,
        OrigenReporteAcademicoProyectado origen,
        CancellationToken ct = default)
    {
        var doc = new ReporteAcademicoImpactoDocumento
        {
            Id = id.ToString(),
            BecarioId = becarioId.ToString(),
            ProgramaId = programaId.ToString(),
            CodigoPeriodo = codigoPeriodo.Trim(),
            Promedio = promedio,
            MateriasAprobadas = materiasAprobadas,
            MateriasReprobadas = materiasReprobadas,
            Origen = origen.ToString()
        };

        return _c.ReportesAcademicosCol.ReplaceOneAsync(
            r => r.Id == doc.Id,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    public Task GuardarCambiosSiAplicaAsync(CancellationToken ct = default) => Task.CompletedTask;

    private static string ConstruirIdInbox(string consumidor, Guid eventId) => $"{consumidor}:{eventId:D}";
}
