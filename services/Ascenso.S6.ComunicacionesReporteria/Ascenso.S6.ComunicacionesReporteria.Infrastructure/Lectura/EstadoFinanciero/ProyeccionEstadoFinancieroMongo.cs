using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.SharedKernel.Tiempo;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;

/// <summary>
/// Adaptador MongoDB del modelo de lectura <c>estado_financiero</c> (RF-23, HU-23.1, design D2).
/// Todos los métodos de escritura son idempotentes y tolerantes a llegada fuera de orden.
/// </summary>
public sealed class ProyeccionEstadoFinancieroMongo
    : IProyeccionEstadoFinanciero,
      IRepositorioExportacionesFinancieras,
      IAlmacenamientoExportacionFinanciera,
      IEscritorProyeccionEstadoFinanciero
{
    private const int CodigoClaveDuplicada = 11000;
    private readonly ColeccionesEstadoFinanciero _c;
    private readonly IRelojNegocio _reloj;

    public ProyeccionEstadoFinancieroMongo(ColeccionesEstadoFinanciero colecciones, IRelojNegocio reloj)
    {
        _c = colecciones;
        _reloj = reloj;
    }

    // ── Lectura de hechos agregados ──

    public async Task<DatosEstadoFinanciero> CargarHechosProgramaAsync(Guid programaId, CancellationToken ct = default)
    {
        var pid = programaId.ToString();

        var aportesTask = _c.AportesCol.Find(a => a.ProgramaId == pid).ToListAsync(ct);
        var ofertasTask = _c.OfertasCol.Find(o => o.ProgramaId == pid).ToListAsync(ct);
        var becasTask = _c.BecasCol.Find(b => b.ProgramaId == pid).ToListAsync(ct);
        var renovacionesTask = _c.RenovacionesCol.Find(r => r.ProgramaId == pid).ToListAsync(ct);

        await Task.WhenAll(aportesTask, ofertasTask, becasTask, renovacionesTask);

        var becasDocs = await becasTask;
        var becaIds = becasDocs.Select(b => b.BecaId).Distinct().ToList();

        // Incluye pagos asociados por programaId o por becaId (PagoFallido/PagoDevuelto no traen programaId).
        var filtroPagos = becaIds.Count > 0
            ? Builders<PagoFinancieroDocumento>.Filter.Or(
                Builders<PagoFinancieroDocumento>.Filter.Eq(p => p.ProgramaId, pid),
                Builders<PagoFinancieroDocumento>.Filter.In(p => p.BecaId, becaIds))
            : Builders<PagoFinancieroDocumento>.Filter.Eq(p => p.ProgramaId, pid);

        var pagosDocs = await _c.PagosCol.Find(filtroPagos).ToListAsync(ct);

        var aportes = (await aportesTask)
            .Select(a => new HechoAporteFinanciero(
                Guid.Parse(a.AporteId),
                Guid.Parse(a.ProgramaId),
                a.CodigoPeriodo,
                a.Monto,
                a.Moneda))
            .ToList();

        var ofertas = (await ofertasTask)
            .Select(o => new HechoOfertaFinanciera(
                Guid.Parse(o.OfertaId),
                Guid.Parse(o.ProgramaId),
                o.MontoTotalReservado,
                o.MontoTotalAceptado,
                o.Moneda,
                ParsearEstadoOferta(o.EstadoFinal)))
            .ToList();

        var becas = becasDocs
            .Select(b => new HechoBecaFinanciera(
                Guid.Parse(b.BecaId),
                Guid.Parse(b.ProgramaId),
                b.Moneda,
                b.Transiciones
                    .Select(t => new TransicionBecaFinanciera(
                        Guid.Parse(t.EventId),
                        Enum.Parse<EstadoBecaFinanciera>(t.Estado),
                        new DateTimeOffset(DateTime.SpecifyKind(t.OcurridoEnUtc, DateTimeKind.Utc))))
                    .ToList(),
                b.MontoNoDesembolsadoRevocado))
            .ToList();

        var renovaciones = (await renovacionesTask)
            .Select(r => new HechoRenovacionFinanciera(
                Guid.Parse(r.SolicitudRenovacionId),
                Guid.Parse(r.BecaId),
                Guid.Parse(r.ProgramaId),
                r.CodigoPeriodo,
                r.ExcedeDuracionOriginal,
                r.Monto,
                r.Moneda,
                ParsearEstadoRenovacion(r.EstadoFinal)))
            .ToList();

        var pagos = pagosDocs
            .Select(p => new HechoPagoFinanciero(
                Guid.Parse(p.PagoId),
                Guid.Parse(p.BecaId),
                string.IsNullOrWhiteSpace(p.ProgramaId) ? null : Guid.Parse(p.ProgramaId),
                p.Monto,
                p.Moneda,
                p.Confirmado,
                p.Incidencia,
                Guid.TryParse(p.DesembolsoId, out var desembolsoId) ? desembolsoId : null,
                DateOnly.TryParseExact(p.FechaPago, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var fechaPago) ? fechaPago : null,
                string.IsNullOrWhiteSpace(p.Destinatario) ? null : p.Destinatario,
                string.IsNullOrWhiteSpace(p.CodigoPeriodo) ? null : p.CodigoPeriodo))
            .ToList();

        return new DatosEstadoFinanciero(programaId, aportes, ofertas, becas, renovaciones, pagos);
    }

    // ── Snapshots inmutables y exportaciones ──

    public Task GuardarSnapshotAsync(SnapshotEstadoFinanciero snapshot, CancellationToken ct = default)
    {
        var doc = new SnapshotFinancieroDocumento
        {
            SnapshotId = snapshot.SnapshotId.ToString(),
            ProgramaId = snapshot.ProgramaId.ToString(),
            Moneda = snapshot.Resultado.Moneda,
            PresupuestoTotal = snapshot.Resultado.PresupuestoTotal,
            Comprometido = snapshot.Resultado.Comprometido,
            ComprometidoBecas = snapshot.Resultado.ComprometidoBecas,
            ComprometidoOfertasPendientes = snapshot.Resultado.ComprometidoOfertasPendientes,
            ComprometidoRenovacionesPendientes = snapshot.Resultado.ComprometidoRenovacionesPendientes,
            Desembolsado = snapshot.Resultado.Desembolsado,
            Disponible = snapshot.Resultado.Disponible,
            DesgloseBecas = new DesgloseBecasDocumento
            {
                Activas = snapshot.Resultado.DesgloseBecas.Activas,
                Suspendidas = snapshot.Resultado.DesgloseBecas.Suspendidas,
                Inactivas = snapshot.Resultado.DesgloseBecas.Inactivas,
                Revocadas = snapshot.Resultado.DesgloseBecas.Revocadas,
                OfertasPendientesCantidad = snapshot.Resultado.DesgloseBecas.OfertasPendientesCantidad,
                RenovacionesPendientesCantidad = snapshot.Resultado.DesgloseBecas.RenovacionesPendientesCantidad
            },
            SinMovimientos = snapshot.Resultado.SinMovimientos,
            CalculadoEnUtc = snapshot.CalculadoEnUtc.UtcDateTime,
            CreadoPorUsuarioId = snapshot.CreadoPorUsuarioId.ToString()
        };

        return _c.SnapshotsCol.InsertOneAsync(doc, cancellationToken: ct);
    }

    public async Task<SnapshotEstadoFinanciero?> ObtenerSnapshotAsync(Guid snapshotId, CancellationToken ct = default)
    {
        var id = snapshotId.ToString();
        var doc = await _c.SnapshotsCol.Find(s => s.SnapshotId == id).FirstOrDefaultAsync(ct);
        if (doc is null)
        {
            return null;
        }

        var programaId = Guid.Parse(doc.ProgramaId);
        var resultado = new ResultadoEstadoFinanciero(
            programaId,
            doc.Moneda,
            doc.PresupuestoTotal,
            doc.Comprometido,
            doc.ComprometidoBecas,
            doc.ComprometidoOfertasPendientes,
            doc.ComprometidoRenovacionesPendientes,
            doc.Desembolsado,
            doc.Disponible,
            new DesgloseBecasEstado(
                doc.DesgloseBecas.Activas,
                doc.DesgloseBecas.Suspendidas,
                doc.DesgloseBecas.Inactivas,
                doc.DesgloseBecas.Revocadas,
                doc.DesgloseBecas.OfertasPendientesCantidad,
                doc.DesgloseBecas.RenovacionesPendientesCantidad),
            doc.SinMovimientos);

        return new SnapshotEstadoFinanciero(
            Guid.Parse(doc.SnapshotId),
            programaId,
            resultado,
            new DateTimeOffset(DateTime.SpecifyKind(doc.CalculadoEnUtc, DateTimeKind.Utc)),
            Guid.Parse(doc.CreadoPorUsuarioId));
    }

    public Task GuardarExportacionAsync(ExportacionEstadoFinanciero exportacion, CancellationToken ct = default)
    {
        var doc = new ExportacionFinancieraDocumento
        {
            ExportacionId = exportacion.ExportacionId.ToString(),
            ProgramaId = exportacion.ProgramaId.ToString(),
            SnapshotId = exportacion.SnapshotId.ToString(),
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

        return _c.ExportacionesCol.ReplaceOneAsync(
            e => e.ExportacionId == doc.ExportacionId,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    public async Task<ExportacionEstadoFinanciero?> ObtenerExportacionAsync(Guid exportacionId, CancellationToken ct = default)
    {
        var id = exportacionId.ToString();
        var doc = await _c.ExportacionesCol.Find(e => e.ExportacionId == id).FirstOrDefaultAsync(ct);
        if (doc is null)
        {
            return null;
        }

        return new ExportacionEstadoFinanciero(
            Guid.Parse(doc.ExportacionId),
            Guid.Parse(doc.ProgramaId),
            Guid.Parse(doc.SnapshotId),
            Enum.Parse<FormatoExportacionFinanciera>(doc.Formato),
            Enum.Parse<EstadoExportacionFinanciera>(doc.Estado),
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
        var estado = EstadoExportacionFinanciera.PREPARANDO.ToString();
        var docs = await _c.ExportacionesCol
            .Find(e => e.Estado == estado)
            .Project(e => e.ExportacionId)
            .ToListAsync(ct);

        return docs.Select(Guid.Parse).ToList();
    }

    public Task GuardarArchivoAsync(ArchivoExportacionFinanciera archivo, CancellationToken ct = default)
    {
        var doc = new ArchivoExportacionFinancieraDocumento
        {
            ExportacionId = archivo.ExportacionId.ToString(),
            NombreArchivo = archivo.NombreArchivo,
            ContentType = archivo.ContentType,
            ContenidoBytes = archivo.Contenido,
            CreadoEnUtc = _reloj.AhoraUtc.UtcDateTime
        };

        return _c.ArchivosCol.ReplaceOneAsync(
            a => a.ExportacionId == doc.ExportacionId,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    public async Task<ArchivoExportacionFinanciera?> ObtenerArchivoAsync(Guid exportacionId, CancellationToken ct = default)
    {
        var id = exportacionId.ToString();
        var doc = await _c.ArchivosCol.Find(a => a.ExportacionId == id).FirstOrDefaultAsync(ct);
        if (doc is null)
        {
            return null;
        }

        return new ArchivoExportacionFinanciera(
            Guid.Parse(doc.ExportacionId),
            doc.NombreArchivo,
            doc.ContentType,
            doc.ContenidoBytes);
    }

    // ── Escritura idempotente del proyector (design D2) ──

    public Task<bool> ExisteInboxAsync(string idInbox, CancellationToken ct = default) =>
        _c.InboxCol.Find(i => i.Id == idInbox).AnyAsync(ct);

    public async Task RegistrarInboxAsync(string idInbox, string consumidor, Guid eventId, string eventType, DateTime procesadoEnUtc, CancellationToken ct = default)
    {
        try
        {
            await _c.InboxCol.InsertOneAsync(
                new InboxEstadoFinancieroDocumento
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
            // Duplicado concurrente; el efecto ya era idempotente.
        }
    }

    public Task UpsertAporteAsync(Guid aporteId, Guid programaId, string codigoPeriodo, decimal monto, string moneda, DateTime registradoEnUtc, CancellationToken ct = default)
    {
        var doc = new AporteFinancieroDocumento
        {
            AporteId = aporteId.ToString(),
            ProgramaId = programaId.ToString(),
            CodigoPeriodo = codigoPeriodo,
            Monto = monto,
            Moneda = moneda,
            RegistradoEnUtc = registradoEnUtc
        };

        return _c.AportesCol.ReplaceOneAsync(
            a => a.AporteId == doc.AporteId,
            doc,
            new ReplaceOptions { IsUpsert = true },
            ct);
    }

    public Task UpsertOfertaEmitidaAsync(Guid ofertaId, Guid programaId, decimal montoTotalReservado, string moneda, DateTime ocurridoEnUtc, CancellationToken ct = default)
    {
        var id = ofertaId.ToString();
        // SetOnInsert para estadoFinal garantiza que un evento OfertaEmitida tardío nunca revierte ACEPTADA/RECHAZADA/EXPIRADA.
        var update = Builders<OfertaFinancieraDocumento>.Update
            .Set(o => o.ProgramaId, programaId.ToString())
            .Set(o => o.MontoTotalReservado, montoTotalReservado)
            .Set(o => o.Moneda, moneda)
            .SetOnInsert(o => o.EstadoFinal, null)
            .SetOnInsert(o => o.OcurridoEnUtc, ocurridoEnUtc);

        return _c.OfertasCol.UpdateOneAsync(o => o.OfertaId == id, update, new UpdateOptions { IsUpsert = true }, ct);
    }

    public Task MarcarOfertaFinalAsync(Guid ofertaId, Guid programaId, EstadoOfertaFinanciera estadoFinal, decimal montoTotal, string moneda, DateTime ocurridoEnUtc, CancellationToken ct = default)
    {
        var id = ofertaId.ToString();
        var update = Builders<OfertaFinancieraDocumento>.Update
            .Set(o => o.ProgramaId, programaId.ToString())
            .Set(o => o.Moneda, moneda)
            .Set(o => o.EstadoFinal, estadoFinal.ToString())
            .Set(o => o.OcurridoEnUtc, ocurridoEnUtc)
            .SetOnInsert(o => o.MontoTotalReservado, montoTotal);

        if (estadoFinal == EstadoOfertaFinanciera.ACEPTADA)
        {
            update = update.Set(o => o.MontoTotalAceptado, montoTotal);
        }

        return _c.OfertasCol.UpdateOneAsync(o => o.OfertaId == id, update, new UpdateOptions { IsUpsert = true }, ct);
    }

    public async Task AgregarTransicionBecaAsync(Guid becaId, Guid programaId, Guid eventId, EstadoBecaFinanciera estado, DateTime ocurridoEnUtc, decimal? montoNoDesembolsadoRevocado, string? moneda, CancellationToken ct = default)
    {
        var id = becaId.ToString();
        var datos = Builders<BecaFinancieraDocumento>.Update
            .Set(b => b.ProgramaId, programaId.ToString())
            .SetOnInsert(b => b.Transiciones, []);

        if (!string.IsNullOrWhiteSpace(moneda))
        {
            datos = datos.Set(b => b.Moneda, moneda);
        }

        if (montoNoDesembolsadoRevocado.HasValue)
        {
            datos = datos.Set(b => b.MontoNoDesembolsadoRevocado, montoNoDesembolsadoRevocado.Value);
        }

        await _c.BecasCol.UpdateOneAsync(b => b.BecaId == id, datos, new UpdateOptions { IsUpsert = true }, ct);

        var transicion = new TransicionBecaFinancieraDocumento
        {
            EventId = eventId.ToString(),
            Estado = estado.ToString(),
            OcurridoEnUtc = ocurridoEnUtc
        };

        var filtro = Builders<BecaFinancieraDocumento>.Filter.And(
            Builders<BecaFinancieraDocumento>.Filter.Eq(b => b.BecaId, id),
            Builders<BecaFinancieraDocumento>.Filter.Not(
                Builders<BecaFinancieraDocumento>.Filter.ElemMatch(b => b.Transiciones, t => t.EventId == transicion.EventId)));

        await _c.BecasCol.UpdateOneAsync(
            filtro,
            Builders<BecaFinancieraDocumento>.Update.Push(b => b.Transiciones, transicion),
            cancellationToken: ct);
    }

    public Task UpsertRenovacionSolicitadaAsync(Guid solicitudRenovacionId, Guid becaId, Guid programaId, string codigoPeriodo, bool excedeDuracionOriginal, decimal monto, string moneda, CancellationToken ct = default)
    {
        var id = solicitudRenovacionId.ToString();
        // SetOnInsert para estadoFinal evita revertir una renovación ya aprobada o rechazada.
        var update = Builders<RenovacionFinancieraDocumento>.Update
            .Set(r => r.BecaId, becaId.ToString())
            .Set(r => r.ProgramaId, programaId.ToString())
            .Set(r => r.CodigoPeriodo, codigoPeriodo)
            .Set(r => r.ExcedeDuracionOriginal, excedeDuracionOriginal)
            .Set(r => r.Monto, monto)
            .Set(r => r.Moneda, moneda)
            .SetOnInsert(r => r.EstadoFinal, null);

        return _c.RenovacionesCol.UpdateOneAsync(r => r.SolicitudRenovacionId == id, update, new UpdateOptions { IsUpsert = true }, ct);
    }

    public Task MarcarRenovacionFinalAsync(Guid solicitudRenovacionId, Guid becaId, Guid programaId, string codigoPeriodo, bool excedeDuracionOriginal, decimal monto, string moneda, EstadoRenovacionFinanciera estadoFinal, CancellationToken ct = default)
    {
        var id = solicitudRenovacionId.ToString();
        var update = Builders<RenovacionFinancieraDocumento>.Update
            .Set(r => r.BecaId, becaId.ToString())
            .Set(r => r.ProgramaId, programaId.ToString())
            .Set(r => r.CodigoPeriodo, codigoPeriodo)
            .Set(r => r.ExcedeDuracionOriginal, excedeDuracionOriginal)
            .Set(r => r.Monto, monto)
            .Set(r => r.Moneda, moneda)
            .Set(r => r.EstadoFinal, estadoFinal.ToString());

        return _c.RenovacionesCol.UpdateOneAsync(r => r.SolicitudRenovacionId == id, update, new UpdateOptions { IsUpsert = true }, ct);
    }

    public Task UpsertPagoConfirmadoAsync(
        Guid pagoId,
        Guid becaId,
        Guid programaId,
        decimal monto,
        string moneda,
        CancellationToken ct = default,
        Guid? desembolsoId = null,
        DateOnly? fechaPago = null,
        string? destinatario = null,
        string? codigoPeriodo = null)
    {
        var id = pagoId.ToString();
        // No toca Incidencia: si PagoFallido/PagoDevuelto llegó antes, la incidencia se preserva.
        var update = Builders<PagoFinancieroDocumento>.Update
            .Set(p => p.BecaId, becaId.ToString())
            .Set(p => p.ProgramaId, programaId.ToString())
            .Set(p => p.Monto, monto)
            .Set(p => p.Moneda, moneda)
            .Set(p => p.Confirmado, true);

        if (desembolsoId.HasValue && desembolsoId.Value != Guid.Empty)
        {
            update = update.Set(p => p.DesembolsoId, desembolsoId.Value.ToString());
        }

        if (fechaPago.HasValue)
        {
            update = update.Set(p => p.FechaPago, fechaPago.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        }

        if (!string.IsNullOrWhiteSpace(destinatario))
        {
            update = update.Set(p => p.Destinatario, destinatario.Trim());
        }

        if (!string.IsNullOrWhiteSpace(codigoPeriodo))
        {
            update = update.Set(p => p.CodigoPeriodo, codigoPeriodo.Trim());
        }

        return _c.PagosCol.UpdateOneAsync(p => p.PagoId == id, update, new UpdateOptions { IsUpsert = true }, ct);
    }

    public Task MarcarIncidenciaPagoAsync(Guid pagoId, Guid becaId, string incidencia, CancellationToken ct = default)
    {
        var id = pagoId.ToString();
        var update = Builders<PagoFinancieroDocumento>.Update
            .Set(p => p.BecaId, becaId.ToString())
            .Set(p => p.Incidencia, incidencia)
            .SetOnInsert(p => p.Confirmado, false)
            .SetOnInsert(p => p.Monto, 0m)
            .SetOnInsert(p => p.Moneda, CalculadoraEstadoFinanciero.MonedaPorDefecto);

        return _c.PagosCol.UpdateOneAsync(p => p.PagoId == id, update, new UpdateOptions { IsUpsert = true }, ct);
    }

    private static EstadoOfertaFinanciera ParsearEstadoOferta(string? estadoFinal) =>
        string.IsNullOrWhiteSpace(estadoFinal)
            ? EstadoOfertaFinanciera.PENDIENTE
            : Enum.Parse<EstadoOfertaFinanciera>(estadoFinal);

    private static EstadoRenovacionFinanciera ParsearEstadoRenovacion(string? estadoFinal) =>
        string.IsNullOrWhiteSpace(estadoFinal)
            ? EstadoRenovacionFinanciera.PENDIENTE
            : Enum.Parse<EstadoRenovacionFinanciera>(estadoFinal);
}
