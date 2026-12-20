using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;

/// <summary>
/// Colecciones del modelo de lectura <c>estado_financiero</c> en MongoDB (RF-23, design D2) y sus índices.
/// </summary>
public sealed class ColeccionesEstadoFinanciero
{
    public const string Aportes = "ef_aportes";
    public const string Ofertas = "ef_ofertas";
    public const string Becas = "ef_becas";
    public const string Renovaciones = "ef_renovaciones";
    public const string Pagos = "ef_pagos";
    public const string Snapshots = "ef_snapshots";
    public const string Exportaciones = "ef_exportaciones";
    public const string ArchivosExportacion = "ef_archivos_exportacion";
    public const string Inbox = "ef_inbox";

    public ColeccionesEstadoFinanciero(IMongoDatabase baseDatos)
    {
        BaseDatos = baseDatos;
        AportesCol = baseDatos.GetCollection<AporteFinancieroDocumento>(Aportes);
        OfertasCol = baseDatos.GetCollection<OfertaFinancieraDocumento>(Ofertas);
        BecasCol = baseDatos.GetCollection<BecaFinancieraDocumento>(Becas);
        RenovacionesCol = baseDatos.GetCollection<RenovacionFinancieraDocumento>(Renovaciones);
        PagosCol = baseDatos.GetCollection<PagoFinancieroDocumento>(Pagos);
        SnapshotsCol = baseDatos.GetCollection<SnapshotFinancieroDocumento>(Snapshots);
        ExportacionesCol = baseDatos.GetCollection<ExportacionFinancieraDocumento>(Exportaciones);
        ArchivosCol = baseDatos.GetCollection<ArchivoExportacionFinancieraDocumento>(ArchivosExportacion);
        InboxCol = baseDatos.GetCollection<InboxEstadoFinancieroDocumento>(Inbox);
    }

    public IMongoDatabase BaseDatos { get; }
    public IMongoCollection<AporteFinancieroDocumento> AportesCol { get; }
    public IMongoCollection<OfertaFinancieraDocumento> OfertasCol { get; }
    public IMongoCollection<BecaFinancieraDocumento> BecasCol { get; }
    public IMongoCollection<RenovacionFinancieraDocumento> RenovacionesCol { get; }
    public IMongoCollection<PagoFinancieroDocumento> PagosCol { get; }
    public IMongoCollection<SnapshotFinancieroDocumento> SnapshotsCol { get; }
    public IMongoCollection<ExportacionFinancieraDocumento> ExportacionesCol { get; }
    public IMongoCollection<ArchivoExportacionFinancieraDocumento> ArchivosCol { get; }
    public IMongoCollection<InboxEstadoFinancieroDocumento> InboxCol { get; }

    /// <summary>Crea los índices (idempotente: MongoDB no duplica un índice con la misma definición).</summary>
    public async Task AsegurarIndicesAsync(CancellationToken ct = default)
    {
        await AportesCol.Indexes.CreateOneAsync(
            new CreateIndexModel<AporteFinancieroDocumento>(Builders<AporteFinancieroDocumento>.IndexKeys.Ascending(d => d.ProgramaId)),
            cancellationToken: ct);

        await OfertasCol.Indexes.CreateOneAsync(
            new CreateIndexModel<OfertaFinancieraDocumento>(Builders<OfertaFinancieraDocumento>.IndexKeys.Ascending(d => d.ProgramaId)),
            cancellationToken: ct);

        await BecasCol.Indexes.CreateOneAsync(
            new CreateIndexModel<BecaFinancieraDocumento>(Builders<BecaFinancieraDocumento>.IndexKeys.Ascending(d => d.ProgramaId)),
            cancellationToken: ct);

        await RenovacionesCol.Indexes.CreateOneAsync(
            new CreateIndexModel<RenovacionFinancieraDocumento>(Builders<RenovacionFinancieraDocumento>.IndexKeys.Ascending(d => d.ProgramaId)),
            cancellationToken: ct);

        await PagosCol.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<PagoFinancieroDocumento>(Builders<PagoFinancieroDocumento>.IndexKeys.Ascending(d => d.ProgramaId)),
            new CreateIndexModel<PagoFinancieroDocumento>(Builders<PagoFinancieroDocumento>.IndexKeys.Ascending(d => d.BecaId))
        ], ct);

        await SnapshotsCol.Indexes.CreateOneAsync(
            new CreateIndexModel<SnapshotFinancieroDocumento>(Builders<SnapshotFinancieroDocumento>.IndexKeys.Ascending(d => d.ProgramaId)),
            cancellationToken: ct);

        await ExportacionesCol.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<ExportacionFinancieraDocumento>(Builders<ExportacionFinancieraDocumento>.IndexKeys.Ascending(d => d.ProgramaId)),
            new CreateIndexModel<ExportacionFinancieraDocumento>(Builders<ExportacionFinancieraDocumento>.IndexKeys.Ascending(d => d.Estado))
        ], ct);
    }
}
