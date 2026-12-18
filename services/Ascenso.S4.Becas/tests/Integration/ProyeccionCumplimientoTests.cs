using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Mensajeria;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Proyección de <c>CumplimientoEvaluado.v1</c> y persistencia de la resolución de la solicitud de renovación con
/// EF Core sobre SQLite (RF-26, HU-26.2).
/// </summary>
public sealed class ProyeccionCumplimientoTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 10, 0, 0, TimeSpan.FromHours(-4));

    private SqliteConnection _conexion = null!;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();
        await using var db = CrearContexto();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync() => await _conexion.DisposeAsync();

    private BecaDbContext CrearContexto() =>
        new(new DbContextOptionsBuilder<BecaDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(new AppendOnlyRegistroDecisionInterceptor())
            .Options);

    [Fact]
    public async Task LaProyeccionQuedaConLaEvaluacionMasReciente_AunqueLleguenDesordenadas()
    {
        var becaId = Guid.NewGuid();
        var cumple2026_2 = Evento(becaId, "2026-2", "CUMPLE", new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero));
        var noCumple2026_1 = Evento(becaId, "2026-1", "NO_CUMPLE", new DateTimeOffset(2026, 6, 30, 10, 0, 0, TimeSpan.Zero));

        // Orden inverso: primero la más reciente ("Cumple" de 2026-2) y después la más antigua.
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await Procesar(Guid.NewGuid(), cumple2026_2));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await Procesar(Guid.NewGuid(), noCumple2026_1));

        await using var db = CrearContexto();
        var ultima = await new ConsultaCumplimientoBecaEfCore(db).ObtenerUltimaAsync(becaId);
        Assert.Equal(ResultadoCumplimiento.Cumple, ultima!.Resultado);
        Assert.Equal("2026-2", ultima.CodigoPeriodo);
    }

    [Fact]
    public async Task ReprocesarElMismoEventId_NoCambiaNada()
    {
        var becaId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var evento = Evento(becaId, "2026-2", "NO_CUMPLE", Ahora);

        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await Procesar(eventId, evento));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await Procesar(eventId, evento));

        await using var db = CrearContexto();
        Assert.Single(await db.CumplimientosBecas.ToListAsync());
        Assert.Single(await db.InboxMessages.Where(m => m.ConsumerName == ProyectorCumplimientoBecas.NombreConsumidor).ToListAsync());
    }

    [Fact]
    public async Task BecaSinEvaluaciones_NoTieneUltimaEvaluacion()
    {
        await using var db = CrearContexto();

        Assert.Null(await new ConsultaCumplimientoBecaEfCore(db).ObtenerUltimaAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GuardaYRecargaUnaSolicitudResuelta()
    {
        Guid becaId;
        Guid solicitudId;
        var operationId = Guid.NewGuid();

        await using (var db = CrearContexto())
        {
            var ventana = VentanaRenovacion.Definir(
                Guid.NewGuid(), Ingenieria, new CodigoPeriodo("2027-1"), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), Guid.NewGuid(), Ahora);
            var beca = new Beca(
                Guid.NewGuid(), Guid.NewGuid(), Ingenieria, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
                [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);
            var solicitud = beca.SolicitarRenovacion(
                Guid.NewGuid(), ventana, beca.CalcularCompromisoRenovacion(4), null, Guid.NewGuid(), Guid.NewGuid(),
                new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.FromHours(-4)));
            db.Becas.Add(beca);
            await db.SaveChangesAsync();
            becaId = beca.Id;
            solicitudId = solicitud.Id;
        }

        await using (var db = CrearContexto())
        {
            var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
            beca!.AprobarRenovacion(solicitudId, ResultadoCumplimiento.Cumple, "Cumple condiciones y hay fondos", Guid.NewGuid(), operationId, Ahora);
            await db.SaveChangesAsync();
        }

        await using (var db = CrearContexto())
        {
            var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
            var solicitud = Assert.Single(beca!.SolicitudesRenovacion);
            Assert.Equal(EstadoBeca.Renovada, beca.Estado);
            Assert.Equal(EstadoSolicitudRenovacion.Aprobada, solicitud.Estado);
            Assert.Equal("Cumple condiciones y hay fondos", solicitud.JustificacionResolucion);
            Assert.Equal(operationId, solicitud.OperationIdResolucion);
            Assert.Equal(Ahora, solicitud.ResueltaUtc);
            Assert.Contains(beca.Tramos, t => t.Periodo.Valor == "2027-1" && t.Origen == OrigenTramo.Renovacion);
        }
    }

    private async Task<ResultadoConsumoEvento> Procesar(Guid eventId, CumplimientoEvaluadoV1 evento)
    {
        await using var db = CrearContexto();
        var proyector = new ProyectorCumplimientoBecas(db, new RelojSistemaCaracas(TimeProvider.System));
        return await proyector.ProcesarEventoAsync(eventId, ProyectorCumplimientoBecas.EventoCumplimientoEvaluado, JsonSerializer.Serialize(evento));
    }

    private static CumplimientoEvaluadoV1 Evento(Guid becaId, string periodo, string resultado, DateTimeOffset evaluadoUtc) =>
        new(Guid.NewGuid(), Guid.NewGuid(), becaId, periodo, resultado, evaluadoUtc);
}
