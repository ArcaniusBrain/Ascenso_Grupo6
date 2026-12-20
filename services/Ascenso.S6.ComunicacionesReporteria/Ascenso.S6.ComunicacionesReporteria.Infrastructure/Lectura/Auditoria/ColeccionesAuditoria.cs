using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;

/// <summary>
/// Colecciones MongoDB dedicadas a la exportación de auditoría (RF-36, design D2) y sus índices.
/// </summary>
public sealed class ColeccionesAuditoria
{
    public const string Decisiones = "aud_decisiones";
    public const string Exportaciones = "aud_exportaciones";
    public const string ArchivosExportacion = "aud_archivos_exportacion";
    public const string Inbox = "aud_inbox";

    public ColeccionesAuditoria(IMongoDatabase baseDatos)
    {
        BaseDatos = baseDatos;
        DecisionesCol = baseDatos.GetCollection<DecisionAuditoriaDocumento>(Decisiones);
        ExportacionesCol = baseDatos.GetCollection<ExportacionAuditoriaDocumento>(Exportaciones);
        ArchivosCol = baseDatos.GetCollection<ArchivoExportacionAuditoriaDocumento>(ArchivosExportacion);
        InboxCol = baseDatos.GetCollection<InboxAuditoriaDocumento>(Inbox);
    }

    public IMongoDatabase BaseDatos { get; }
    public IMongoCollection<DecisionAuditoriaDocumento> DecisionesCol { get; }
    public IMongoCollection<ExportacionAuditoriaDocumento> ExportacionesCol { get; }
    public IMongoCollection<ArchivoExportacionAuditoriaDocumento> ArchivosCol { get; }
    public IMongoCollection<InboxAuditoriaDocumento> InboxCol { get; }

    /// <summary>Crea los índices de forma idempotente al arrancar S6.</summary>
    public async Task AsegurarIndicesAsync(CancellationToken ct = default)
    {
        await DecisionesCol.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<DecisionAuditoriaDocumento>(
                Builders<DecisionAuditoriaDocumento>.IndexKeys
                    .Ascending(d => d.ProgramaId)
                    .Ascending(d => d.OcurridoEnUtc)),
            new CreateIndexModel<DecisionAuditoriaDocumento>(
                Builders<DecisionAuditoriaDocumento>.IndexKeys.Ascending(d => d.OcurridoEnUtc)),
            new CreateIndexModel<DecisionAuditoriaDocumento>(
                Builders<DecisionAuditoriaDocumento>.IndexKeys.Ascending(d => d.PagoIdExtraido))
        ], ct);

        await ExportacionesCol.Indexes.CreateOneAsync(
            new CreateIndexModel<ExportacionAuditoriaDocumento>(
                Builders<ExportacionAuditoriaDocumento>.IndexKeys.Ascending(e => e.Estado)),
            cancellationToken: ct);
    }
}
