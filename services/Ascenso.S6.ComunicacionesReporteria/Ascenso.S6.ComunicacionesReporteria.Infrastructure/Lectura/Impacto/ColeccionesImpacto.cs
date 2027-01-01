using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Impacto;

/// <summary>
/// Colecciones del modelo de lectura <c>reportes_impacto</c> en MongoDB (RF-33, ADR-07) y sus índices.
/// </summary>
public sealed class ColeccionesImpacto
{
    public const string Periodos = "imp_periodos";
    public const string Aportes = "imp_aportes";
    public const string Becarios = "imp_becarios";
    public const string Desembolsos = "imp_desembolsos";
    public const string ReportesAcademicos = "imp_reportes_academicos";
    public const string Inbox = "imp_inbox";

    public ColeccionesImpacto(IMongoDatabase baseDatos)
    {
        BaseDatos = baseDatos;
        PeriodosCol = baseDatos.GetCollection<PeriodoImpactoDocumento>(Periodos);
        AportesCol = baseDatos.GetCollection<AporteImpactoDocumento>(Aportes);
        BecariosCol = baseDatos.GetCollection<BecarioImpactoDocumento>(Becarios);
        DesembolsosCol = baseDatos.GetCollection<DesembolsoImpactoDocumento>(Desembolsos);
        ReportesAcademicosCol = baseDatos.GetCollection<ReporteAcademicoImpactoDocumento>(ReportesAcademicos);
        InboxCol = baseDatos.GetCollection<InboxImpactoDocumento>(Inbox);
    }

    public IMongoDatabase BaseDatos { get; }
    public IMongoCollection<PeriodoImpactoDocumento> PeriodosCol { get; }
    public IMongoCollection<AporteImpactoDocumento> AportesCol { get; }
    public IMongoCollection<BecarioImpactoDocumento> BecariosCol { get; }
    public IMongoCollection<DesembolsoImpactoDocumento> DesembolsosCol { get; }
    public IMongoCollection<ReporteAcademicoImpactoDocumento> ReportesAcademicosCol { get; }
    public IMongoCollection<InboxImpactoDocumento> InboxCol { get; }

    /// <summary>Crea los índices de lectura (idempotente).</summary>
    public async Task AsegurarIndicesAsync(CancellationToken ct = default)
    {
        await AportesCol.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<AporteImpactoDocumento>(
                Builders<AporteImpactoDocumento>.IndexKeys
                    .Ascending(d => d.DonanteId)
                    .Ascending(d => d.CodigoPeriodo)),
            new CreateIndexModel<AporteImpactoDocumento>(
                Builders<AporteImpactoDocumento>.IndexKeys.Ascending(d => d.ProgramaId))
        ], ct);

        await BecariosCol.Indexes.CreateOneAsync(
            new CreateIndexModel<BecarioImpactoDocumento>(
                Builders<BecarioImpactoDocumento>.IndexKeys.Ascending(d => d.ProgramaId)),
            cancellationToken: ct);

        await DesembolsosCol.Indexes.CreateOneAsync(
            new CreateIndexModel<DesembolsoImpactoDocumento>(
                Builders<DesembolsoImpactoDocumento>.IndexKeys
                    .Ascending(d => d.ProgramaId)
                    .Ascending(d => d.CodigoPeriodo)),
            cancellationToken: ct);

        await ReportesAcademicosCol.Indexes.CreateOneAsync(
            new CreateIndexModel<ReporteAcademicoImpactoDocumento>(
                Builders<ReporteAcademicoImpactoDocumento>.IndexKeys
                    .Ascending(d => d.ProgramaId)
                    .Ascending(d => d.CodigoPeriodo)),
            cancellationToken: ct);
    }
}
