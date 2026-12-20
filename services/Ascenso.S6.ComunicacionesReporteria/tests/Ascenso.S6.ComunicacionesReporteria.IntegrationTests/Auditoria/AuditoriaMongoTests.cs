using System.Text;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using Ascenso.SharedKernel.Tiempo;
using MongoDB.Driver;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Auditoria;

/// <summary>
/// Pruebas del adaptador MongoDB de auditoría sobre Testcontainers (RF-36, HU-36.1). Requiere Docker.
/// </summary>
[Collection(ColeccionMongoLectura.Nombre)]
public sealed class AuditoriaMongoTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 10, 5, 12, 0, 0, TimeSpan.Zero);

    private readonly ColeccionesAuditoria _aud;
    private readonly ColeccionesEstadoFinanciero _ef;
    private readonly ProyeccionEstadoFinancieroMongo _mongoEf;
    private readonly ProyeccionAuditoriaMongo _mongoAud;
    private readonly ProyectorEstadoFinanciero _proyectorEf;
    private readonly ProyectorAuditoriaDecisiones _proyectorAud;

    public AuditoriaMongoTests(MongoLecturaFixture fixture)
    {
        var db = fixture.CrearBaseAislada("aud");
        var reloj = new RelojSistemaCaracas();
        _ef = new ColeccionesEstadoFinanciero(db);
        _aud = new ColeccionesAuditoria(db);
        _mongoEf = new ProyeccionEstadoFinancieroMongo(_ef, reloj);
        _mongoAud = new ProyeccionAuditoriaMongo(_aud, _ef, _mongoEf, reloj);
        _proyectorEf = new ProyectorEstadoFinanciero(_mongoEf, reloj);
        _proyectorAud = new ProyectorAuditoriaDecisiones(_mongoAud, reloj);
    }

    [Fact]
    public async Task IndicesAuditoria_SeCreanDeFormaIdempotente()
    {
        await _aud.AsegurarIndicesAsync();
        await _aud.AsegurarIndicesAsync();

        var nombresDecisiones = (await (await _aud.DecisionesCol.Indexes.ListAsync()).ToListAsync())
            .Select(i => i["name"].AsString).ToList();
        Assert.Contains("programaId_1_ocurridoEnUtc_1", nombresDecisiones);
        Assert.Contains("ocurridoEnUtc_1", nombresDecisiones);
        Assert.Contains("pagoIdExtraido_1", nombresDecisiones);

        var nombresExportaciones = (await (await _aud.ExportacionesCol.Indexes.ListAsync()).ToListAsync())
            .Select(i => i["name"].AsString).ToList();
        Assert.Contains("estado_1", nombresExportaciones);
    }

    [Fact]
    public async Task MongoAuditoria_AppendOnly_EfPagosAmpliado_Y_CorrelacionMetodo()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var desembolsoId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();

        await _proyectorEf.ProcesarEventoAsync(
            Guid.NewGuid(),
            "AporteRegistrado.v1",
            JsonSerializer.Serialize(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "D", programaId, "2026-2", 12_000m, "USD", T0), Web),
            T0);

        await _proyectorEf.ProcesarEventoAsync(
            Guid.NewGuid(),
            "PagoConfirmado.v1",
            JsonSerializer.Serialize(new PagoConfirmadoV1(becaId, programaId, desembolsoId, pagoId, 1_500m, "USD", "BECARIO", new DateOnly(2026, 10, 6), "2026-2"), Web),
            T0.AddHours(1));

        var decId = Guid.NewGuid();
        var decisionJson = JsonSerializer.Serialize(new DecisionRegistradaV1(
            decId, "PAGO_REGISTRADO", "BECA", becaId.ToString("D"), programaId, Guid.NewGuid(),
            Guid.NewGuid(), "FINANZAS", false, T0.AddMinutes(30), "Pago realizado", "Registrado", "Confirmado", "S4",
            JsonSerializer.Serialize(new { pagoId, metodo = "Transferencia" }, Web)), Web);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await _proyectorAud.ProcesarEventoAsync(decId, "DecisionRegistradaV1", decisionJson));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await _proyectorAud.ProcesarEventoAsync(decId, "DecisionRegistradaV1", decisionJson));

        Assert.True(await _mongoAud.ExisteProgramaAsync(programaId));
        Assert.Contains(programaId, await _mongoAud.ListarProgramasConocidosAsync());
        Assert.True(await _mongoAud.ExistenDecisionesAsync(programaId));

        var hechos = await _mongoAud.CargarHechosProgramaAsync(programaId);
        var pago = Assert.Single(hechos.Pagos);
        Assert.Equal(desembolsoId, pago.DesembolsoId);
        Assert.Equal(new DateOnly(2026, 10, 6), pago.FechaPago);
        Assert.Equal("BECARIO", pago.Destinatario);
        Assert.Equal("2026-2", pago.CodigoPeriodo);

        var metodos = await _mongoAud.ObtenerMetodosPorPagoAsync([pagoId]);
        Assert.Equal("Transferencia", metodos[pagoId]);

        // Exportación y archivo persistidos en MongoDB
        var exp = new ExportacionAuditoria(
            Guid.NewGuid(), TipoExportacionAuditoria.USO_FONDOS, programaId, FormatoExportacionAuditoria.CSV,
            EstadoExportacionAuditoria.PREPARANDO, MensajesAuditoria.ExportacionEnCurso,
            null, null, null, Guid.NewGuid(), T0, null);
        await _mongoAud.GuardarExportacionAsync(exp);
        Assert.Contains(exp.ExportacionId, await _mongoAud.ListarExportacionesPreparandoAsync());

        var bytes = Encoding.UTF8.GetBytes("auditoria");
        await _mongoAud.GuardarArchivoAsync(new ArchivoExportacionAuditoria(exp.ExportacionId, "aud.csv", "text/csv; charset=utf-8", bytes));
        Assert.Equal(bytes, (await _mongoAud.ObtenerArchivoAsync(exp.ExportacionId))!.Contenido);
    }
}
