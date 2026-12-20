using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;
using Ascenso.SharedKernel.Tiempo;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;

/// <summary>
/// Adaptador MongoDB para exportación de auditoría (RF-36, HU-36.1, design D2–D4).
/// <c>aud_decisiones</c> es estrictamente append-only; los puertos de consulta nunca modifican ni borran registros.
/// </summary>
public sealed class ProyeccionAuditoriaMongo
    : IConsultaAuditoriaDecisiones,
      IProyeccionAuditoriaFondos,
      IRepositorioExportacionesAuditoria,
      IAlmacenamientoExportacionAuditoria,
      IEscritorProyeccionAuditoria
{
    private const int CodigoClaveDuplicada = 11000;

    private readonly ColeccionesAuditoria _aud;
    private readonly ColeccionesEstadoFinanciero _ef;
    private readonly IProyeccionEstadoFinanciero _proyeccionEf;
    private readonly IRelojNegocio _reloj;

    public ProyeccionAuditoriaMongo(
        ColeccionesAuditoria aud,
        ColeccionesEstadoFinanciero ef,
        IProyeccionEstadoFinanciero proyeccionEf,
        IRelojNegocio reloj)
    {
        _aud = aud;
        _ef = ef;
        _proyeccionEf = proyeccionEf;
        _reloj = reloj;
    }

    // ── Consulta de solo lectura de decisiones (RF-36, HU-36.1) ──

    public async Task<IReadOnlyList<DecisionAuditoriaEntrada>> ConsultarDecisionesAsync(
        Guid? programaId,
        CancellationToken ct = default)
    {
        var filtro = programaId.HasValue
            ? Builders<DecisionAuditoriaDocumento>.Filter.Eq(d => d.ProgramaId, programaId.Value.ToString())
            : Builders<DecisionAuditoriaDocumento>.Filter.Empty;

        var docs = await _aud.DecisionesCol
            .Find(filtro)
            .Sort(Builders<DecisionAuditoriaDocumento>.Sort
                .Ascending(d => d.OcurridoEnUtc)
                .Ascending(d => d.RegistroDecisionId))
            .ToListAsync(ct);

        return docs.Select(d => new DecisionAuditoriaEntrada(
            Guid.Parse(d.RegistroDecisionId),
            d.TipoDecision,
            d.TipoSujeto,
            d.SujetoId,
            string.IsNullOrWhiteSpace(d.ProgramaId) ? null : Guid.Parse(d.ProgramaId),
            string.IsNullOrWhiteSpace(d.ActorUsuarioId) ? null : Guid.Parse(d.ActorUsuarioId),
            d.ActorRol,
            d.ActorEsSistema,
            new DateTimeOffset(DateTime.SpecifyKind(d.OcurridoEnUtc, DateTimeKind.Utc)),
            d.Justificacion,
            d.EstadoAnterior,
            d.EstadoNuevo,
            d.ServicioOrigen)).ToList();
    }

    public Task<bool> ExistenDecisionesAsync(Guid? programaId, CancellationToken ct = default)
    {
        var filtro = programaId.HasValue
            ? Builders<DecisionAuditoriaDocumento>.Filter.Eq(d => d.ProgramaId, programaId.Value.ToString())
            : Builders<DecisionAuditoriaDocumento>.Filter.Empty;

        return _aud.DecisionesCol.Find(filtro).AnyAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> ObtenerMetodosPorPagoAsync(
        IReadOnlyCollection<Guid> pagoIds,
        CancellationToken ct = default)
    {
        if (pagoIds.Count == 0)
        {
            return new Dictionary<Guid, string>();
        }

        var ids = pagoIds.Select(p => p.ToString()).Distinct().ToList();
        var filtro = Builders<DecisionAuditoriaDocumento>.Filter.And(
            Builders<DecisionAuditoriaDocumento>.Filter.In(d => d.PagoIdExtraido, ids),
            Builders<DecisionAuditoriaDocumento>.Filter.Ne(d => d.MetodoPagoExtraido, null));

        var docs = await _aud.DecisionesCol
            .Find(filtro)
            .Project(d => new { d.PagoIdExtraido, d.TipoDecision, d.MetodoPagoExtraido })
            .ToListAsync(ct);

        var resultado = new Dictionary<Guid, string>();
        // Priorizar PAGO_CONFIRMADO sobre PAGO_REGISTRADO cuando ambos traen método.
        foreach (var doc in docs.OrderBy(d => string.Equals(d.TipoDecision, "PAGO_CONFIRMADO", StringComparison.OrdinalIgnoreCase) ? 1 : 0))
        {
            if (Guid.TryParse(doc.PagoIdExtraido, out var pagoId) && !string.IsNullOrWhiteSpace(doc.MetodoPagoExtraido))
            {
                resultado[pagoId] = doc.MetodoPagoExtraido.Trim();
            }
        }

        return resultado;
    }

    // ── Programas conocidos y hechos financieros (reutiliza RF-23) ──

    public async Task<bool> ExisteProgramaAsync(Guid programaId, CancellationToken ct = default)
    {
        var pid = programaId.ToString();

        if (await _ef.AportesCol.Find(a => a.ProgramaId == pid).AnyAsync(ct)) return true;
        if (await _ef.OfertasCol.Find(o => o.ProgramaId == pid).AnyAsync(ct)) return true;
        if (await _ef.BecasCol.Find(b => b.ProgramaId == pid).AnyAsync(ct)) return true;
        if (await _ef.RenovacionesCol.Find(r => r.ProgramaId == pid).AnyAsync(ct)) return true;
        if (await _ef.PagosCol.Find(p => p.ProgramaId == pid).AnyAsync(ct)) return true;
        if (await _aud.DecisionesCol.Find(d => d.ProgramaId == pid).AnyAsync(ct)) return true;

        return false;
    }

    public async Task<IReadOnlyList<Guid>> ListarProgramasConocidosAsync(CancellationToken ct = default)
    {
        var aportesTask = _ef.AportesCol.Distinct<string>("programaId", FilterDefinition<AporteFinancieroDocumento>.Empty, cancellationToken: ct).ToListAsync(ct);
        var ofertasTask = _ef.OfertasCol.Distinct<string>("programaId", FilterDefinition<OfertaFinancieraDocumento>.Empty, cancellationToken: ct).ToListAsync(ct);
        var becasTask = _ef.BecasCol.Distinct<string>("programaId", FilterDefinition<BecaFinancieraDocumento>.Empty, cancellationToken: ct).ToListAsync(ct);
        var renovacionesTask = _ef.RenovacionesCol.Distinct<string>("programaId", FilterDefinition<RenovacionFinancieraDocumento>.Empty, cancellationToken: ct).ToListAsync(ct);
        var pagosTask = _ef.PagosCol.Distinct<string>("programaId", Builders<PagoFinancieroDocumento>.Filter.Ne(p => p.ProgramaId, null), cancellationToken: ct).ToListAsync(ct);
        var decisionesTask = _aud.DecisionesCol.Distinct<string>("programaId", Builders<DecisionAuditoriaDocumento>.Filter.Ne(d => d.ProgramaId, null), cancellationToken: ct).ToListAsync(ct);

        await Task.WhenAll(aportesTask, ofertasTask, becasTask, renovacionesTask, pagosTask, decisionesTask);

        return (await aportesTask)
            .Concat(await ofertasTask)
            .Concat(await becasTask)
            .Concat(await renovacionesTask)
            .Concat(await pagosTask)
            .Concat(await decisionesTask)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => Guid.TryParse(s, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .OrderBy(id => id)
            .ToList();
    }

    public Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default) =>
        _proyeccionEf.CargarHechosProgramaAsync(programaId, ct);

    // ── Exportaciones y archivos (desacoplado de Firebase Storage D3) ──

    public Task GuardarExportacionAsync(ExportacionAuditoria exportacion, CancellationToken ct = default)
    {
        var doc = new ExportacionAuditoriaDocumento
        {
            ExportacionId = exportacion.ExportacionId.ToString(),
            Tipo = exportacion.Tipo.ToString(),
            ProgramaId = exportacion.ProgramaId?.ToString(),
            Formato = exportacion.Formato.ToString(),
            Estado = exportacion.Estado.ToString(),
            MensajeEstado = exportacion.MensajeEstado,
            NombreArchivo = exportacion.NombreArchivo,
            ContentType = exportacion.ContentType,
            TamanoBytes = exportacion.TamanoBytes,
            SolicitadoPorUsuarioId = exportacion.SolicitadoPorUsuarioId.ToString(),
            SolicitadoEnUtc = exportacion.SolicitadoEnUtc.UtcDateTime,
            CompletadoEnUtc = exportacion.CompletadoEnUtc?.UtcDateTime
        };

        return _aud.ExportacionesCol.ReplaceOneAsync(
            e => e.ExportacionId == doc.ExportacionId,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    public async Task<ExportacionAuditoria?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default)
    {
        var id = exportacionId.ToString();
        var doc = await _aud.ExportacionesCol.Find(e => e.ExportacionId == id).FirstOrDefaultAsync(ct);
        if (doc is null)
        {
            return null;
        }

        return new ExportacionAuditoria(
            Guid.Parse(doc.ExportacionId),
            Enum.Parse<TipoExportacionAuditoria>(doc.Tipo),
            string.IsNullOrWhiteSpace(doc.ProgramaId) ? null : Guid.Parse(doc.ProgramaId),
            Enum.Parse<FormatoExportacionAuditoria>(doc.Formato),
            Enum.Parse<EstadoExportacionAuditoria>(doc.Estado),
            doc.MensajeEstado,
            doc.NombreArchivo,
            doc.ContentType,
            doc.TamanoBytes,
            Guid.Parse(doc.SolicitadoPorUsuarioId),
            new DateTimeOffset(DateTime.SpecifyKind(doc.SolicitadoEnUtc, DateTimeKind.Utc)),
            doc.CompletadoEnUtc is { } fin ? new DateTimeOffset(DateTime.SpecifyKind(fin, DateTimeKind.Utc)) : null);
    }

    public async Task<IReadOnlyList<Guid>> ListarExportacionesPreparandoAsync(CancellationToken ct = default)
    {
        var estado = EstadoExportacionAuditoria.PREPARANDO.ToString();
        var docs = await _aud.ExportacionesCol
            .Find(e => e.Estado == estado)
            .Project(e => e.ExportacionId)
            .ToListAsync(ct);

        return docs.Select(Guid.Parse).ToList();
    }

    public Task GuardarArchivoAsync(ArchivoExportacionAuditoria archivo, CancellationToken ct = default)
    {
        var doc = new ArchivoExportacionAuditoriaDocumento
        {
            ExportacionId = archivo.ExportacionId.ToString(),
            NombreArchivo = archivo.NombreArchivo,
            ContentType = archivo.ContentType,
            ContenidoBytes = archivo.Contenido,
            CreadoEnUtc = _reloj.AhoraUtc.UtcDateTime
        };

        return _aud.ArchivosCol.ReplaceOneAsync(
            a => a.ExportacionId == doc.ExportacionId,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    public async Task<ArchivoExportacionAuditoria?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default)
    {
        var id = exportacionId.ToString();
        var doc = await _aud.ArchivosCol.Find(a => a.ExportacionId == id).FirstOrDefaultAsync(ct);
        if (doc is null)
        {
            return null;
        }

        return new ArchivoExportacionAuditoria(
            Guid.Parse(doc.ExportacionId),
            doc.NombreArchivo,
            doc.ContentType,
            doc.ContenidoBytes);
    }

    // ── Escritura append-only e Inbox para ProyectorAuditoriaDecisiones ──

    public Task<bool> ExisteInboxAsync(string idInbox, CancellationToken ct = default) =>
        _aud.InboxCol.Find(i => i.Id == idInbox).AnyAsync(ct);

    public async Task RegistrarInboxAsync(
        string idInbox,
        string consumidor,
        Guid eventId,
        string eventType,
        DateTime procesadoEnUtc,
        CancellationToken ct = default)
    {
        try
        {
            await _aud.InboxCol.InsertOneAsync(
                new InboxAuditoriaDocumento
                {
                    Id = idInbox,
                    Consumidor = consumidor,
                    EventId = eventId.ToString(),
                    EventType = eventType,
                    ProcesadoEnUtc = procesadoEnUtc
                },
                cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Code == CodigoClaveDuplicada)
        {
            // Duplicado concurrente; la inserción de la decisión ya fue idempotente.
        }
    }

    public async Task InsertarDecisionSiNoExisteAsync(DecisionAuditoriaDocumento documento, CancellationToken ct = default)
    {
        try
        {
            await _aud.DecisionesCol.InsertOneAsync(documento, cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Code == CodigoClaveDuplicada)
        {
            // Append-only: si el registro ya existe, nunca se sobrescribe ni altera.
        }
    }
}
