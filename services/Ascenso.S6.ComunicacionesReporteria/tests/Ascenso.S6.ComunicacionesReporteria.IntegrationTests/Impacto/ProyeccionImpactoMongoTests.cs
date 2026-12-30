using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.Messaging.Outbox.RabbitMq;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Impacto;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.Impacto;

/// <summary>
/// Adaptador MongoDB (<c>LecturaMongo</c>, ADR-07), proyector CQRS y consumidor de reportes de impacto (RF-33).
/// </summary>
[Collection(ColeccionMongoLectura.Nombre)]
public sealed class ProyeccionImpactoMongoTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly ColeccionesImpacto _c;
    private readonly ProyeccionImpactoMongo _proyeccion;
    private readonly ProyectorEventosImpacto _proyector;

    public ProyeccionImpactoMongoTests(MongoLecturaFixture mongo)
    {
        _c = new ColeccionesImpacto(mongo.CrearBaseAislada("imp"));
        _proyeccion = new ProyeccionImpactoMongo(_c);
        _proyector = new ProyectorEventosImpacto(_proyeccion, new RelojFijo(T0));
    }

    [Fact]
    public async Task Indices_SeCreanAlArrancarYSonIdempotentes()
    {
        await _c.AsegurarIndicesAsync();
        await _c.AsegurarIndicesAsync();

        var indicesAportes = await (await _c.AportesCol.Indexes.ListAsync()).ToListAsync();
        var nombresAportes = indicesAportes.Select(i => i["name"].AsString).ToList();
        Assert.Contains("donanteId_1_codigoPeriodo_1", nombresAportes);
        Assert.Contains("programaId_1", nombresAportes);

        var indicesDesembolsos = await (await _c.DesembolsosCol.Indexes.ListAsync()).ToListAsync();
        Assert.Contains("programaId_1_codigoPeriodo_1", indicesDesembolsos.Select(i => i["name"].AsString));
    }

    [Fact]
    public async Task ProyectorMongo_ConsumeEventosS2YS4_ConIdempotenciaInboxEstricta()
    {
        var donanteId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var aporteId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();

        Assert.Equal(
            ResultadoConsumoEvento.PROCESADO,
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPeriodoAbierto,
                Json(new PeriodoAbiertoV1(Guid.NewGuid(), "2026-1", T0))));

        Assert.Equal(
            ResultadoConsumoEvento.PROCESADO,
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPeriodoMarcadoActual,
                Json(new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-2", "2026-1"))));

        var evAporteId = Guid.NewGuid();
        var jsonAporte = Json(new AporteRegistradoV1(aporteId, donanteId, "Fundación Horizonte", programaId, "2026-2", 15000m, "USD", T0));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await Procesar(evAporteId, ProyectorEventosImpacto.EventoAporteRegistrado, jsonAporte));
        Assert.Equal(ResultadoConsumoEvento.DUPLICADO_OMITIDO, await Procesar(evAporteId, ProyectorEventosImpacto.EventoAporteRegistrado, jsonAporte));

        var evPagoId = Guid.NewGuid();
        var jsonPago = SobreEventoPrueba.Serializar(
            evPagoId,
            ProyectorEventosImpacto.EventoPagoConfirmado,
            new PagoConfirmadoV1(Guid.NewGuid(), programaId, Guid.NewGuid(), pagoId, 2000m, "USD", "UCAB", new DateOnly(2026, 10, 15), "2026-2"),
            T0);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await Procesar(evPagoId, ProyectorEventosImpacto.EventoPagoConfirmado, jsonPago));

        Assert.True(await _proyeccion.ExistePeriodoEnCalendarioAsync("2026-1"));
        Assert.True(await _proyeccion.ExistePeriodoEnCalendarioAsync("2026-2"));
        Assert.False(await _proyeccion.ExistePeriodoEnCalendarioAsync("2027-1"));

        var aporte = Assert.Single(await _proyeccion.ObtenerAportesDonanteEnPeriodoAsync(donanteId, "2026-2"));
        Assert.Equal(15000m, aporte.MontoAportado);
        Assert.Equal("Fundación Horizonte", aporte.NombreDonante);

        var desembolso = Assert.Single(await _proyeccion.ObtenerDesembolsosEnPeriodoAsync([programaId], "2026-2"));
        Assert.Equal(2000m, desembolso.Monto);
        Assert.Equal(EstadoDesembolsoProyectado.CONFIRMADO, desembolso.Estado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProyectorMongo_PagoFallidoYDevuelto_AntesODespuesDelConfirmado_NoSumanAlReporte(bool incidenciaPrimero)
    {
        var donanteId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var becarioConConsentimiento = Guid.NewGuid();
        var becarioSinConsentimiento = Guid.NewGuid();
        var pagoValidoId = Guid.NewGuid();
        var pagoFallidoId = Guid.NewGuid();
        var pagoDevueltoId = Guid.NewGuid();

        await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoAporteRegistrado,
            Json(new AporteRegistradoV1(Guid.NewGuid(), donanteId, "Fundación Horizonte", programaId, "2026-1", 10000m, "USD", T0)));

        await _proyeccion.UpsertBecarioAsync(Guid.NewGuid(), becarioConConsentimiento, programaId, "Carlos Pérez", "V-11111111", "UCAB", "Ingeniería");
        await _proyeccion.UpsertBecarioAsync(Guid.NewGuid(), becarioSinConsentimiento, programaId, "Ana Gómez", "V-22222222", "UCAB", "Ingeniería");
        await _proyeccion.UpsertReporteAcademicoAsync(Guid.NewGuid(), becarioConConsentimiento, programaId, "2026-1", 18.5m, 5, 0, OrigenReporteAcademicoProyectado.API);

        var confirmadoFallido = SobreEventoPrueba.Serializar(
            Guid.NewGuid(),
            ProyectorEventosImpacto.EventoPagoConfirmado,
            new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), pagoFallidoId, 500m, "USD", "UCAB", new DateOnly(2026, 3, 1), "2026-1"),
            T0);
        var fallido = SobreEventoPrueba.Serializar(
            Guid.NewGuid(),
            ProyectorEventosImpacto.EventoPagoFallido,
            new PagoFallidoV1(becaId, Guid.NewGuid(), pagoFallidoId, "Cuenta bloqueada", "2026-1"),
            T0);

        var confirmadoDevuelto = SobreEventoPrueba.Serializar(
            Guid.NewGuid(),
            ProyectorEventosImpacto.EventoPagoConfirmado,
            new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), pagoDevueltoId, 250m, "USD", "UCAB", new DateOnly(2026, 3, 2), "2026-1"),
            T0);
        var devuelto = SobreEventoPrueba.Serializar(
            Guid.NewGuid(),
            ProyectorEventosImpacto.EventoPagoDevuelto,
            new PagoDevueltoV1(becaId, Guid.NewGuid(), pagoDevueltoId, "Fondos devueltos", "2026-1"),
            T0);

        if (incidenciaPrimero)
        {
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoFallido, fallido);
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoConfirmado, confirmadoFallido);
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoDevuelto, devuelto);
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoConfirmado, confirmadoDevuelto);
        }
        else
        {
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoConfirmado, confirmadoFallido);
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoFallido, fallido);
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoConfirmado, confirmadoDevuelto);
            await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoDevuelto, devuelto);
        }

        await Procesar(Guid.NewGuid(), ProyectorEventosImpacto.EventoPagoConfirmado,
            Json(new PagoConfirmadoV1(becaId, programaId, Guid.NewGuid(), pagoValidoId, 4000m, "USD", "UCAB", new DateOnly(2026, 3, 5), "2026-1")));

        var aportes = await _proyeccion.ObtenerAportesDonanteEnPeriodoAsync(donanteId, "2026-1");
        var becarios = await _proyeccion.ObtenerBecariosDeProgramasAsync([programaId]);
        var desembolsos = await _proyeccion.ObtenerDesembolsosEnPeriodoAsync([programaId], "2026-1");
        var academicos = await _proyeccion.ObtenerReportesAcademicosEnPeriodoAsync([programaId], "2026-1");

        // Privacidad por diseño: MongoDB nunca almacena datos socioeconómicos sensibles.
        Assert.All(becarios, b =>
        {
            Assert.Null(b.IngresoFamiliarSensible);
            Assert.Null(b.ComposicionFamiliarSensible);
        });

        var reporte = ServicioAnonimizacionImpacto.ConstruirReporte(
            donanteId,
            "Fundación Horizonte",
            "2026-1",
            aportes,
            becarios,
            desembolsos,
            academicos,
            new HashSet<Guid> { becarioConConsentimiento },
            T0);

        Assert.Equal(4000m, reporte.TotalDesembolsadoConfirmado);
        Assert.Equal(2, reporte.TotalBecariosUnicos);
        var programa = Assert.Single(reporte.Programas);
        Assert.Equal(4000m, programa.EjecucionPresupuestaria.DesembolsadoConfirmado);
        var presentado = Assert.Single(programa.BecariosPresentados);
        Assert.Equal("Carlos Pérez", presentado.NombreCompleto);
    }

    [Fact]
    public async Task ProyectorMongo_ReprocesoTrasCaidaEntreEfectoEInbox_NoDuplicaRegistros()
    {
        var donanteId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var aporteId = Guid.NewGuid();
        var pagoId = Guid.NewGuid();

        var evAporte = Guid.NewGuid();
        var jsonAporte = Json(new AporteRegistradoV1(aporteId, donanteId, "Fundación Horizonte", programaId, "2026-1", 5000m, "USD", T0));
        var evPago = Guid.NewGuid();
        var jsonPago = Json(new PagoConfirmadoV1(Guid.NewGuid(), programaId, Guid.NewGuid(), pagoId, 1200m, "USD", "UCAB", new DateOnly(2026, 3, 1), "2026-1"));

        await Procesar(evAporte, ProyectorEventosImpacto.EventoAporteRegistrado, jsonAporte);
        await Procesar(evPago, ProyectorEventosImpacto.EventoPagoConfirmado, jsonPago);

        // Caída simulada: efecto persistido, Inbox limpiado, broker reentrega los mensajes.
        await _c.InboxCol.DeleteManyAsync(FilterDefinition<InboxImpactoDocumento>.Empty);
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await Procesar(evAporte, ProyectorEventosImpacto.EventoAporteRegistrado, jsonAporte));
        Assert.Equal(ResultadoConsumoEvento.PROCESADO, await Procesar(evPago, ProyectorEventosImpacto.EventoPagoConfirmado, jsonPago));

        Assert.Equal(1, await _c.AportesCol.CountDocumentsAsync(FilterDefinition<AporteImpactoDocumento>.Empty));
        Assert.Equal(1, await _c.DesembolsosCol.CountDocumentsAsync(FilterDefinition<DesembolsoImpactoDocumento>.Empty));
    }

    [Fact]
    public async Task ProyectorYConsumidor_DespachanSoloLosSeisEventosDeImpactoYArrancanInactivosSinBroker()
    {
        Assert.Equal(6, ProyectorEventosImpacto.EventosConsumidos.Count);
        Assert.Equal(
            ResultadoConsumoEvento.EVENTO_NO_RELEVANTE,
            await Procesar(Guid.NewGuid(), "OfertaEmitida.v1", "{}"));
        Assert.Equal(0, await _c.InboxCol.CountDocumentsAsync(FilterDefinition<InboxImpactoDocumento>.Empty));

        using var proveedor = new ServiceCollection().BuildServiceProvider();
        var worker = new ConsumidorEventosImpactoRabbitMqWorker(
            proveedor.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new RabbitMqOptions { Host = string.Empty }),
            NullLogger<ConsumidorEventosImpactoRabbitMqWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);
        await worker.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);

        Assert.True(worker.ExecuteTask.IsCompletedSuccessfully);
    }

    private Task<ResultadoConsumoEvento> Procesar(Guid eventId, string tipo, string json) =>
        _proyector.ProcesarEventoAsync(eventId, tipo, json);

    private static string Json<T>(T evento) => JsonSerializer.Serialize(evento, Web);

    private sealed class RelojFijo(DateTimeOffset ahoraUtc) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc => ahoraUtc;
        public DateTimeOffset AhoraCaracas => ahoraUtc.ToOffset(TimeSpan.FromHours(-4));
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
