using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;

/// <summary>
/// Colecciones del modelo de lectura del consolidado institucional (design D2) y sus índices.
/// </summary>
public sealed class ColeccionesConsolidado
{
    public const string Periodos = "ci_periodos";
    public const string Postulaciones = "ci_postulaciones";
    public const string Becas = "ci_becas";
    public const string Pagos = "ci_pagos";
    public const string Aportes = "ci_aportes";
    public const string Inbox = "ci_inbox";
    public const string Solicitudes = "consolidado_institucional";

    public ColeccionesConsolidado(IMongoDatabase baseDatos)
    {
        BaseDatos = baseDatos;
        PeriodosCol = baseDatos.GetCollection<PeriodoDocumento>(Periodos);
        PostulacionesCol = baseDatos.GetCollection<PostulacionDocumento>(Postulaciones);
        BecasCol = baseDatos.GetCollection<BecaDocumento>(Becas);
        PagosCol = baseDatos.GetCollection<PagoDocumento>(Pagos);
        AportesCol = baseDatos.GetCollection<AporteDocumento>(Aportes);
        InboxCol = baseDatos.GetCollection<InboxDocumento>(Inbox);
        SolicitudesCol = baseDatos.GetCollection<SolicitudInstitucionalDocumento>(Solicitudes);
    }

    public IMongoDatabase BaseDatos { get; }
    public IMongoCollection<PeriodoDocumento> PeriodosCol { get; }
    public IMongoCollection<PostulacionDocumento> PostulacionesCol { get; }
    public IMongoCollection<BecaDocumento> BecasCol { get; }
    public IMongoCollection<PagoDocumento> PagosCol { get; }
    public IMongoCollection<AporteDocumento> AportesCol { get; }
    public IMongoCollection<InboxDocumento> InboxCol { get; }
    public IMongoCollection<SolicitudInstitucionalDocumento> SolicitudesCol { get; }

    /// <summary>Crea los índices (idempotente: MongoDB no duplica un índice con la misma definición).</summary>
    public async Task AsegurarIndicesAsync(CancellationToken ct = default)
    {
        await PostulacionesCol.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<PostulacionDocumento>(Builders<PostulacionDocumento>.IndexKeys.Ascending(d => d.CodigoPeriodo)),
            new CreateIndexModel<PostulacionDocumento>(Builders<PostulacionDocumento>.IndexKeys.Ascending(d => d.UniversidadId)),
            new CreateIndexModel<PostulacionDocumento>(Builders<PostulacionDocumento>.IndexKeys.Ascending(d => d.CarreraNormalizada)),
            new CreateIndexModel<PostulacionDocumento>(Builders<PostulacionDocumento>.IndexKeys.Ascending(d => d.ProgramaId))
        ], ct);

        await BecasCol.Indexes.CreateOneAsync(
            new CreateIndexModel<BecaDocumento>(Builders<BecaDocumento>.IndexKeys.Ascending(d => d.PostulacionId)),
            cancellationToken: ct);

        await PagosCol.Indexes.CreateOneAsync(
            new CreateIndexModel<PagoDocumento>(Builders<PagoDocumento>.IndexKeys.Ascending(d => d.CodigoPeriodo)),
            cancellationToken: ct);

        await AportesCol.Indexes.CreateOneAsync(
            new CreateIndexModel<AporteDocumento>(Builders<AporteDocumento>.IndexKeys.Ascending(d => d.CodigoPeriodo)),
            cancellationToken: ct);

        await SolicitudesCol.Indexes.CreateOneAsync(
            new CreateIndexModel<SolicitudInstitucionalDocumento>(Builders<SolicitudInstitucionalDocumento>.IndexKeys.Ascending(d => d.Estado)),
            cancellationToken: ct);
    }
}
