using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Impacto;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests;

public sealed class ProyectorEventosImpactoTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ProyectorEventosImpacto_ConsumeEventosS2YS4_ConIdempotenciaInboxEstricta()
    {
        SQLitePCL.Batteries_V2.Init();
        var dbPath = Path.Combine(Path.GetTempPath(), $"ascenso_s6_inbox_{Guid.NewGuid():N}.db");

        try
        {
            var options = new DbContextOptionsBuilder<ComunicacionesDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;

            await using var db = new ComunicacionesDbContext(options);
            await db.Database.EnsureCreatedAsync();

            var reloj = new RelojFijo(new DateTimeOffset(2026, 11, 26, 18, 0, 0, TimeSpan.Zero));
            var proyector = new ProyectorEventosImpacto(db, reloj);

            var donanteId = Guid.NewGuid();
            var programaId = Guid.NewGuid();
            var aporteId = Guid.NewGuid();
            var pagoId = Guid.NewGuid();

            // 1. Evento PeriodoMarcadoActual.v1 (desde S2)
            var evPeriodoId = Guid.NewGuid();
            var payloadPeriodo = JsonSerializer.Serialize(
                new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-2", "2026-1"),
                JsonOptions);

            var rPeriodo = await proyector.ProcesarEventoAsync(
                evPeriodoId,
                ProyectorEventosImpacto.EventoPeriodoMarcadoActual,
                payloadPeriodo);
            Assert.Equal(ResultadoConsumoEvento.PROCESADO, rPeriodo);

            // 2. Evento AporteRegistrado.v1 (desde S2)
            var evAporteId = Guid.NewGuid();
            var payloadAporte = JsonSerializer.Serialize(
                new AporteRegistradoV1(
                    aporteId,
                    donanteId,
                    "Fundación Horizonte",
                    programaId,
                    "2026-2",
                    15000m,
                    "USD",
                    reloj.AhoraUtc),
                JsonOptions);

            var rAporte1 = await proyector.ProcesarEventoAsync(
                evAporteId,
                ProyectorEventosImpacto.EventoAporteRegistrado,
                payloadAporte);
            Assert.Equal(ResultadoConsumoEvento.PROCESADO, rAporte1);

            // 3. Reentrega duplicada del mismo EventId -> Inbox debe omitir sin duplicar
            var rAporteDup = await proyector.ProcesarEventoAsync(
                evAporteId,
                ProyectorEventosImpacto.EventoAporteRegistrado,
                payloadAporte);
            Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, rAporteDup);

            // 4. Evento PagoConfirmado.v1 (desde S4)
            var evPagoId = Guid.NewGuid();
            var payloadPago = JsonSerializer.Serialize(
                new PagoConfirmadoV1(
                    Guid.NewGuid(),
                    programaId,
                    Guid.NewGuid(),
                    pagoId,
                    2000m,
                    "USD",
                    "UCAB",
                    new DateOnly(2026, 10, 15)),
                JsonOptions);

            var rPago = await proyector.ProcesarEventoAsync(
                evPagoId,
                ProyectorEventosImpacto.EventoPagoConfirmado,
                payloadPago);
            Assert.Equal(ResultadoConsumoEvento.PROCESADO, rPago);

            // Verificaciones sobre las proyecciones CQRS e Inbox persistidos
            var periodos = await db.ProyeccionPeriodos.Select(p => p.CodigoPeriodo).ToListAsync();
            Assert.Contains("2026-2", periodos);
            Assert.Contains("2026-1", periodos);

            var aportes = await db.ProyeccionAportes.ToListAsync();
            Assert.Single(aportes);
            Assert.Equal(15000m, aportes[0].MontoAportado);
            Assert.Equal("Fundación Horizonte", aportes[0].NombreDonante);

            var desembolsos = await db.ProyeccionDesembolsos.ToListAsync();
            Assert.Single(desembolsos);
            Assert.Equal(EstadoDesembolsoProyectado.CONFIRMADO, desembolsos[0].Estado);
            Assert.Equal(2000m, desembolsos[0].Monto);
            Assert.Equal("2026-2", desembolsos[0].CodigoPeriodo);

            var inboxCount = await db.InboxMessages.CountAsync();
            Assert.Equal(3, inboxCount);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch { }
            }
        }
    }

    [Fact]
    public async Task ProyectorEventosImpacto_DesenvuelveIntegrationEventEnvelopeDeS4_YOmiteEventosNoRelevantes()
    {
        await ConBaseSqliteAsync(async (db, proyector) =>
        {
            var pagoId = Guid.NewGuid();
            var programaId = Guid.NewGuid();
            var envelope = new
            {
                eventId = Guid.NewGuid(),
                eventType = ProyectorEventosImpacto.EventoPagoConfirmado,
                schemaVersion = 1,
                occurredAtUtc = Ahora,
                payload = new PagoConfirmadoV1(
                    Guid.NewGuid(),
                    programaId,
                    Guid.NewGuid(),
                    pagoId,
                    3250m,
                    "USD",
                    "UCAB",
                    new DateOnly(2026, 11, 20))
            };

            var resEnvuelto = await proyector.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProyectorEventosImpacto.EventoPagoConfirmado,
                JsonSerializer.Serialize(envelope, JsonOptions));

            Assert.Equal(ResultadoConsumoEvento.PROCESADO, resEnvuelto);

            var resNoRelevante = await proyector.ProcesarEventoAsync(
                Guid.NewGuid(),
                "EventoAjeno.v1",
                "{}");
            Assert.Equal(ResultadoConsumoEvento.EVENTO_NO_RELEVANTE, resNoRelevante);

            var desembolso = Assert.Single(await db.ProyeccionDesembolsos.ToListAsync());
            Assert.Equal(pagoId, desembolso.Id);
            Assert.Equal(3250m, desembolso.Monto);
            Assert.Equal("2026-2", desembolso.CodigoPeriodo);
        });
    }

    [Fact]
    public async Task ProyectorEventosImpacto_PagoConfirmadoDentroDelSobre_ProyectaProgramaMontoYMoneda()
    {
        await ConBaseSqliteAsync(async (db, proyector) =>
        {
            var programaId = Guid.NewGuid();
            var pagoId = Guid.NewGuid();
            var eventId = Guid.NewGuid();
            var json = SobreEventoPrueba.Serializar(
                eventId,
                ProyectorEventosImpacto.EventoPagoConfirmado,
                new PagoConfirmadoV1(
                    Guid.NewGuid(), programaId, Guid.NewGuid(), pagoId, 2000m, "USD", "UCAB", new DateOnly(2026, 10, 15)),
                Ahora);

            var resultado = await proyector.ProcesarEventoAsync(eventId, ProyectorEventosImpacto.EventoPagoConfirmado, json);

            Assert.Equal(ResultadoConsumoEvento.PROCESADO, resultado);
            var desembolso = Assert.Single(await db.ProyeccionDesembolsos.ToListAsync());
            Assert.Equal(pagoId, desembolso.Id);
            Assert.Equal(programaId, desembolso.ProgramaId);
            Assert.Equal(2000m, desembolso.Monto);
            Assert.Equal("USD", desembolso.Moneda);
            Assert.Equal("2026-2", desembolso.CodigoPeriodo);
            Assert.Equal(EstadoDesembolsoProyectado.CONFIRMADO, desembolso.Estado);
        });
    }

    [Fact]
    public async Task ProyectorEventosImpacto_PeriodoYAporteDentroDelSobre_ProyectanSusValores()
    {
        await ConBaseSqliteAsync(async (db, proyector) =>
        {
            var aporteId = Guid.NewGuid();
            var donanteId = Guid.NewGuid();
            var programaId = Guid.NewGuid();

            var evPeriodo = Guid.NewGuid();
            await proyector.ProcesarEventoAsync(
                evPeriodo,
                ProyectorEventosImpacto.EventoPeriodoMarcadoActual,
                SobreEventoPrueba.Serializar(
                    evPeriodo,
                    ProyectorEventosImpacto.EventoPeriodoMarcadoActual,
                    new PeriodoMarcadoActualV1(Guid.NewGuid(), "2027-1", "2026-2"),
                    Ahora,
                    "S2"));

            var evAporte = Guid.NewGuid();
            await proyector.ProcesarEventoAsync(
                evAporte,
                ProyectorEventosImpacto.EventoAporteRegistrado,
                SobreEventoPrueba.Serializar(
                    evAporte,
                    ProyectorEventosImpacto.EventoAporteRegistrado,
                    new AporteRegistradoV1(aporteId, donanteId, "Fundación Horizonte", programaId, "2027-1", 15000m, "USD", Ahora),
                    Ahora,
                    "S2"));

            var periodos = await db.ProyeccionPeriodos.Select(p => p.CodigoPeriodo).ToListAsync();
            Assert.Contains("2027-1", periodos);
            Assert.Contains("2026-2", periodos);

            var aporte = Assert.Single(await db.ProyeccionAportes.ToListAsync());
            Assert.Equal(aporteId, aporte.Id);
            Assert.Equal(donanteId, aporte.DonanteId);
            Assert.Equal("Fundación Horizonte", aporte.NombreDonante);
            Assert.Equal(programaId, aporte.ProgramaId);
            Assert.Equal("2027-1", aporte.CodigoPeriodo);
            Assert.Equal(15000m, aporte.MontoAportado);
            Assert.Equal("USD", aporte.Moneda);
        });
    }

    [Fact]
    public async Task ProyectorEventosImpacto_PeriodoAbiertoYCodigoPeriodoExplicitoEnPago_SeRespetan()
    {
        await ConBaseSqliteAsync(async (db, proyector) =>
        {
            var programaId = Guid.NewGuid();
            var pagoId = Guid.NewGuid();

            var resPeriodo = await proyector.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProyectorEventosImpacto.EventoPeriodoAbierto,
                JsonSerializer.Serialize(new PeriodoAbiertoV1(Guid.NewGuid(), "2026-1", Ahora), JsonOptions));
            Assert.Equal(ResultadoConsumoEvento.PROCESADO, resPeriodo);

            await proyector.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProyectorEventosImpacto.EventoPeriodoMarcadoActual,
                JsonSerializer.Serialize(new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-2", "2026-1"), JsonOptions));

            var resPago = await proyector.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProyectorEventosImpacto.EventoPagoConfirmado,
                JsonSerializer.Serialize(
                    new PagoConfirmadoV1(
                        Guid.NewGuid(),
                        programaId,
                        Guid.NewGuid(),
                        pagoId,
                        1800m,
                        "USD",
                        "UCAB",
                        new DateOnly(2026, 10, 15),
                        CodigoPeriodo: "2026-1"),
                    JsonOptions));
            Assert.Equal(ResultadoConsumoEvento.PROCESADO, resPago);

            var periodos = await db.ProyeccionPeriodos.Select(p => p.CodigoPeriodo).ToListAsync();
            Assert.Contains("2026-1", periodos);
            Assert.Contains("2026-2", periodos);

            var desembolso = Assert.Single(await db.ProyeccionDesembolsos.ToListAsync());
            Assert.Equal("2026-1", desembolso.CodigoPeriodo);
            Assert.Equal(EstadoDesembolsoProyectado.CONFIRMADO, desembolso.Estado);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProyectorEventosImpacto_PagoFallidoYDevuelto_AntesODespuesDeConfirmado_SeExcluyenDelReporte(
        bool incidenciaPrimero)
    {
        await ConBaseSqliteAsync(async (db, proyector) =>
        {
            var donanteId = Guid.NewGuid();
            var programaId = Guid.NewGuid();
            var becaId = Guid.NewGuid();
            var pagoValidoId = Guid.NewGuid();
            var pagoFallidoId = Guid.NewGuid();
            var pagoDevueltoId = Guid.NewGuid();

            await proyector.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProyectorEventosImpacto.EventoAporteRegistrado,
                JsonSerializer.Serialize(
                    new AporteRegistradoV1(Guid.NewGuid(), donanteId, "Fundación Horizonte", programaId, "2026-1", 10000m, "USD", Ahora),
                    JsonOptions));

            var jsonConfirmadoFallido = JsonSerializer.Serialize(
                new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), pagoFallidoId, 500m, "USD", "UCAB", new DateOnly(2026, 3, 10), "2026-1"),
                JsonOptions);
            var jsonFallido = JsonSerializer.Serialize(
                new PagoFallidoV1(becaId, Guid.NewGuid(), pagoFallidoId, "Cuenta rechazada", "2026-1"),
                JsonOptions);

            var jsonConfirmadoDevuelto = JsonSerializer.Serialize(
                new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), pagoDevueltoId, 300m, "USD", "UCAB", new DateOnly(2026, 3, 11), "2026-1"),
                JsonOptions);
            var jsonDevuelto = JsonSerializer.Serialize(
                new PagoDevueltoV1(becaId, Guid.NewGuid(), pagoDevueltoId, "Transferencia reversada", "2026-1"),
                JsonOptions);

            var evFallidoId = Guid.NewGuid();
            if (incidenciaPrimero)
            {
                await proyector.ProcesarEventoAsync(evFallidoId, ProyectorEventosImpacto.EventoPagoFallido, jsonFallido);
                await proyector.ProcesarEventoAsync(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoConfirmado, jsonConfirmadoFallido);
                await proyector.ProcesarEventoAsync(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoDevuelto, jsonDevuelto);
                await proyector.ProcesarEventoAsync(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoConfirmado, jsonConfirmadoDevuelto);
            }
            else
            {
                await proyector.ProcesarEventoAsync(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoConfirmado, jsonConfirmadoFallido);
                await proyector.ProcesarEventoAsync(evFallidoId, ProyectorEventosImpacto.EventoPagoFallido, jsonFallido);
                await proyector.ProcesarEventoAsync(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoConfirmado, jsonConfirmadoDevuelto);
                await proyector.ProcesarEventoAsync(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoDevuelto, jsonDevuelto);
            }

            // Duplicado en Inbox de PagoFallido.v1 debe ser omitido.
            Assert.Equal(
                ResultadoConsumoEvento.DUPLICADO_OMITIDO,
                await proyector.ProcesarEventoAsync(evFallidoId, ProyectorEventosImpacto.EventoPagoFallido, jsonFallido));

            await proyector.ProcesarEventoAsync(
                Guid.NewGuid(),
                ProyectorEventosImpacto.EventoPagoConfirmado,
                JsonSerializer.Serialize(
                    new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), pagoValidoId, 4000m, "USD", "UCAB", new DateOnly(2026, 3, 12), "2026-1"),
                    JsonOptions));

            var desembolsos = await db.ProyeccionDesembolsos.AsNoTracking().ToListAsync();
            Assert.Equal(EstadoDesembolsoProyectado.FALLIDO, desembolsos.Single(d => d.Id == pagoFallidoId).Estado);
            Assert.Equal(EstadoDesembolsoProyectado.DEVUELTO, desembolsos.Single(d => d.Id == pagoDevueltoId).Estado);
            Assert.Equal(EstadoDesembolsoProyectado.CONFIRMADO, desembolsos.Single(d => d.Id == pagoValidoId).Estado);

            var repo = new RepositorioProyeccionImpactoEfCore(db);
            var aportes = await repo.ObtenerAportesDonanteEnPeriodoAsync(donanteId, "2026-1");
            var desembolsosPeriodo = await repo.ObtenerDesembolsosEnPeriodoAsync([programaId], "2026-1");

            var reporte = ServicioAnonimizacionImpacto.ConstruirReporte(
                donanteId,
                "Fundación Horizonte",
                "2026-1",
                aportes,
                [],
                desembolsosPeriodo,
                [],
                new HashSet<Guid>(),
                Ahora);

            Assert.Equal(4000m, reporte.TotalDesembolsadoConfirmado);
            Assert.Equal(4000m, Assert.Single(reporte.Programas).EjecucionPresupuestaria.DesembolsadoConfirmado);
        });
    }

    [Fact]
    public void AddComunicacionesReporteriaService_SeleccionaMongoCuandoLecturaMongoEstaHabilitadaYEfCoreSiNo()
    {
        var configSinMongo = new ConfigurationBuilder().Build();
        var serviciosSinMongo = new ServiceCollection();
        serviciosSinMongo.AddLogging();
        serviciosSinMongo.AddComunicacionesReporteriaService(configSinMongo, o => o.UseSqlite("Data Source=:memory:"));
        using (var sp = serviciosSinMongo.BuildServiceProvider(validateScopes: true))
        using (var scope = sp.CreateScope())
        {
            Assert.IsType<RepositorioProyeccionImpactoEfCore>(
                scope.ServiceProvider.GetRequiredService<IRepositorioProyeccionImpacto>());
            Assert.IsType<RepositorioProyeccionImpactoEfCore>(
                scope.ServiceProvider.GetRequiredService<IAlmacenProyeccionImpacto>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<ProyectorEventosImpacto>());
        }

        var configConMongo = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LecturaMongo:ConnectionString"] = "mongodb://localhost:27017",
                ["LecturaMongo:DatabaseName"] = "ascenso_s6_lectura"
            })
            .Build();
        var serviciosConMongo = new ServiceCollection();
        serviciosConMongo.AddLogging();
        serviciosConMongo.AddComunicacionesReporteriaService(configConMongo, o => o.UseSqlite("Data Source=:memory:"));
        using (var sp = serviciosConMongo.BuildServiceProvider(validateScopes: true))
        using (var scope = sp.CreateScope())
        {
            Assert.IsType<ProyeccionImpactoMongo>(
                scope.ServiceProvider.GetRequiredService<IRepositorioProyeccionImpacto>());
            Assert.IsType<ProyeccionImpactoMongo>(
                scope.ServiceProvider.GetRequiredService<IAlmacenProyeccionImpacto>());
            Assert.NotNull(scope.ServiceProvider.GetRequiredService<ProyectorEventosImpacto>());
        }
    }

    private static readonly DateTimeOffset Ahora = new(2026, 11, 26, 18, 0, 0, TimeSpan.Zero);

    private static async Task ConBaseSqliteAsync(Func<ComunicacionesDbContext, ProyectorEventosImpacto, Task> prueba)
    {
        SQLitePCL.Batteries_V2.Init();
        var dbPath = Path.Combine(Path.GetTempPath(), $"ascenso_s6_inbox_{Guid.NewGuid():N}.db");

        try
        {
            var options = new DbContextOptionsBuilder<ComunicacionesDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;

            await using var db = new ComunicacionesDbContext(options);
            await db.Database.EnsureCreatedAsync();

            await prueba(db, new ProyectorEventosImpacto(db, new RelojFijo(Ahora)));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                try { File.Delete(dbPath); } catch { }
            }
        }
    }

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahoraUtc;
        public DateTimeOffset AhoraCaracas => ahoraUtc.ToOffset(TimeSpan.FromHours(-4));
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
