using System.Text;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using Ascenso.SharedKernel.Tiempo;
using MongoDB.Driver;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;

/// <summary>
/// Pruebas del adaptador MongoDB de <c>estado_financiero</c> sobre Testcontainers (RF-23, HU-23.1).
/// Requiere Docker.
/// </summary>
[Collection(ColeccionMongoLectura.Nombre)]
public sealed class EstadoFinancieroMongoTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly ColeccionesEstadoFinanciero _c;
    private readonly ProyeccionEstadoFinancieroMongo _mongo;
    private readonly ProyectorEstadoFinanciero _proyector;

    public EstadoFinancieroMongoTests(MongoLecturaFixture fixture)
    {
        _c = new ColeccionesEstadoFinanciero(fixture.CrearBaseAislada("ef"));
        var reloj = new RelojSistemaCaracas();
        _mongo = new ProyeccionEstadoFinancieroMongo(_c, reloj);
        _proyector = new ProyectorEstadoFinanciero(_mongo, reloj);
    }

    [Fact]
    public async Task Indices_SeCreanAlArrancarYSonIdempotentes()
    {
        await _c.AsegurarIndicesAsync();
        await _c.AsegurarIndicesAsync();

        var indices = await (await _c.ExportacionesCol.Indexes.ListAsync()).ToListAsync();
        var nombres = indices.Select(i => i["name"].AsString).ToList();

        Assert.Contains("programaId_1", nombres);
        Assert.Contains("estado_1", nombres);
    }

    [Fact]
    public async Task SnapshotsExportacionesYArchivos_SePersistenConDecimal128()
    {
        var programaId = Guid.NewGuid();
        var resultado = new ResultadoEstadoFinanciero(
            programaId, "USD", 100_000.25m, 20_000.10m, 15_000.05m, 2_000.05m, 3_000.00m, 40_000.15m, 40_000.00m,
            new DesgloseBecasEstado(3, 1, 1, 0, 1, 1), false);
        var snapshot = new SnapshotEstadoFinanciero(Guid.NewGuid(), programaId, resultado, T0, Guid.NewGuid());

        await _mongo.GuardarSnapshotAsync(snapshot);
        var leido = await _mongo.ObtenerSnapshotAsync(snapshot.SnapshotId);
        Assert.NotNull(leido);
        Assert.Equal(100_000.25m, leido!.Resultado.PresupuestoTotal);
        Assert.Equal(40_000.15m, leido.Resultado.Desembolsado);

        var exp = new ExportacionEstadoFinanciero(
            Guid.NewGuid(), programaId, snapshot.SnapshotId, FormatoExportacionFinanciera.CSV,
            EstadoExportacionFinanciera.PREPARANDO, MensajesEstadoFinanciero.ExportacionEnCurso,
            null, null, null, snapshot.CreadoPorUsuarioId, T0, null);
        await _mongo.GuardarExportacionAsync(exp);

        Assert.Contains(exp.ExportacionId, await _mongo.ListarExportacionesPreparandoAsync());

        var bytes = Encoding.UTF8.GetBytes("ok");
        await _mongo.GuardarArchivoAsync(new ArchivoExportacionFinanciera(exp.ExportacionId, "estado.csv", "text/csv; charset=utf-8", bytes));
        var archivoLeido = await _mongo.ObtenerArchivoAsync(exp.ExportacionId);
        Assert.Equal(bytes, archivoLeido!.Contenido);
    }

    [Fact]
    public async Task ProyectorMongo_IdempotenteYToleranteADesorden()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();
        var ofertaId = Guid.NewGuid();

        var aporteId = Guid.NewGuid();
        var jsonAporte = JsonSerializer.Serialize(new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "D", programaId, "2026-2", 10_000m, "USD", T0), Web);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await _proyector.ProcesarEventoAsync(aporteId, "AporteRegistrado.v1", jsonAporte, T0));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await _proyector.ProcesarEventoAsync(aporteId, "AporteRegistrado.v1", jsonAporte, T0));

        await _proyector.ProcesarEventoAsync(Guid.NewGuid(), "OfertaRechazada.v1",
            JsonSerializer.Serialize(new OfertaRechazadaV1(ofertaId, Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), 2_000m, "USD"), Web), T0);
        await _proyector.ProcesarEventoAsync(Guid.NewGuid(), "OfertaEmitida.v1",
            JsonSerializer.Serialize(new OfertaEmitidaV1(ofertaId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId, Guid.NewGuid(), "2026-2", 2_000m, 1, "USD", new DateOnly(2026, 9, 30)), Web), T0);

        await _proyector.ProcesarEventoAsync(Guid.NewGuid(), "PagoFallido.v1",
            JsonSerializer.Serialize(new PagoFallidoV1(becaId, Guid.NewGuid(), pagoId, "Fallo"), Web), T0);
        await _proyector.ProcesarEventoAsync(Guid.NewGuid(), "PagoConfirmado.v1",
            JsonSerializer.Serialize(new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), pagoId, 500m, "USD", "BECARIO", new DateOnly(2026, 9, 5)), Web), T0);

        var r = CalculadoraEstadoFinanciero.Calcular(await _mongo.CargarHechosProgramaAsync(programaId));
        Assert.Equal(10_000m, r.PresupuestoTotal);
        Assert.Equal(0m, r.ComprometidoOfertasPendientes);
        Assert.Equal(0m, r.Desembolsado);
        Assert.Equal(10_000m, r.Disponible);
    }

    [Fact]
    public async Task ProyectorMongo_TransicionesBeca_InicializaYDeduplicaPorEventId()
    {
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var eventActivacion = Guid.NewGuid();
        var jsonActivacion = JsonSerializer.Serialize(new BecaActivadaV1(becaId, Guid.NewGuid(), programaId, "2026-2"), Web);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await _proyector.ProcesarEventoAsync(eventActivacion, "BecaActivada.v1", jsonActivacion, T0));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await _proyector.ProcesarEventoAsync(eventActivacion, "BecaActivada.v1", jsonActivacion, T0));

        await _proyector.ProcesarEventoAsync(Guid.NewGuid(), "BecaRevocada.v1",
            JsonSerializer.Serialize(new BecaRevocadaV1(becaId, Guid.NewGuid(), programaId, 1_500m, "USD"), Web), T0.AddDays(3));

        var doc = await _c.BecasCol.Find(b => b.BecaId == becaId.ToString()).FirstOrDefaultAsync();
        Assert.NotNull(doc);
        Assert.Equal(2, doc!.Transiciones.Count);
        Assert.Equal(1_500m, doc.MontoNoDesembolsadoRevocado);

        var r = CalculadoraEstadoFinanciero.Calcular(await _mongo.CargarHechosProgramaAsync(programaId));
        Assert.Equal(1, r.DesgloseBecas.Revocadas);
        Assert.Equal(0, r.DesgloseBecas.Activas);
    }
}
