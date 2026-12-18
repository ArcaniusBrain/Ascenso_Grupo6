using System.Net;
using System.Net.Http.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Integracion;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Persistencia de ventanas y solicitudes de renovación con EF Core sobre SQLite, y cliente privado S4 -> S2 de la
/// reserva de renovación (RF-26, HU-26.1; R31 + R32).
/// </summary>
public sealed class PersistenciaRenovacionesTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Ahora = new(2026, 12, 5, 10, 0, 0, TimeSpan.FromHours(-4));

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

    private static VentanaRenovacion Ventana(string periodo = "2027-1") =>
        VentanaRenovacion.Definir(
            Guid.NewGuid(), Ingenieria, new CodigoPeriodo(periodo),
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), Guid.NewGuid(), Ahora);

    [Fact]
    public async Task GuardaYRecargaUnaVentanaYUnaBecaConSuSolicitud()
    {
        var ventana = Ventana();
        var reservaId = Guid.NewGuid();
        Guid becaId;

        await using (var db = CrearContexto())
        {
            await new VentanaRenovacionRepositoryEfCore(db).GuardarNuevaAsync(ventana);

            var beca = new Beca(
                Guid.NewGuid(), Guid.NewGuid(), Ingenieria, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
                [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);
            db.Becas.Add(beca);
            await db.SaveChangesAsync();
            becaId = beca.Id;
        }

        await using (var db = CrearContexto())
        {
            var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(becaId);
            var recargada = await new VentanaRenovacionRepositoryEfCore(db).ObtenerPorProgramaYPeriodoAsync(Ingenieria, new CodigoPeriodo("2027-1"));
            Assert.NotNull(recargada);
            Assert.Equal(new DateOnly(2026, 12, 15), recargada!.Fechas.Cierre);

            beca!.SolicitarRenovacion(
                Guid.NewGuid(), recargada, beca.CalcularCompromisoRenovacion(1), reservaId, Guid.NewGuid(), Guid.NewGuid(), Ahora);
            await db.SaveChangesAsync();
        }

        await using (var db = CrearContexto())
        {
            var repo = new BecaRepositoryEfCore(db);
            var beca = await repo.ObtenerPorIdAsync(becaId);
            var solicitud = Assert.Single(beca!.SolicitudesRenovacion);
            Assert.Equal(EstadoSolicitudRenovacion.Pendiente, solicitud.Estado);
            Assert.Equal("2027-1", solicitud.Periodo.Valor);
            Assert.Equal(new Dinero(1200m, "USD"), solicitud.MontoComprometido);
            Assert.True(solicitud.ExcedeDuracionOriginal);
            Assert.Equal(reservaId, solicitud.ReservaId);
            Assert.Equal(ventana.Id, solicitud.VentanaRenovacionId);
            Assert.Equal(1, beca.Version);

            var porReserva = await repo.ObtenerPorReservaRenovacionAsync(reservaId);
            Assert.Equal(becaId, porReserva!.Id);
        }
    }

    [Fact]
    public async Task SolicitudDentroDeLaDuracionOriginal_SeGuardaSinReserva()
    {
        await using var db = CrearContexto();
        var ventana = Ventana();
        await new VentanaRenovacionRepositoryEfCore(db).GuardarNuevaAsync(ventana);

        var becas = Enumerable.Range(0, 2).Select(_ => new Beca(
            Guid.NewGuid(), Guid.NewGuid(), Ingenieria, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)])).ToList();

        foreach (var beca in becas)
        {
            // Dos solicitudes sin reserva: el índice único de reserva_id es filtrado y admite varios nulos.
            beca.SolicitarRenovacion(Guid.NewGuid(), ventana, beca.CalcularCompromisoRenovacion(4), null, Guid.NewGuid(), Guid.NewGuid(), Ahora);
            db.Becas.Add(beca);
        }

        await db.SaveChangesAsync();

        Assert.Equal(2, await db.SolicitudesRenovacion.CountAsync(s => s.ReservaId == null));
    }

    [Fact]
    public async Task SegundaVentanaDelMismoProgramaYPeriodo_SeRechazaPorElIndiceUnico()
    {
        await using (var db = CrearContexto())
        {
            await new VentanaRenovacionRepositoryEfCore(db).GuardarNuevaAsync(Ventana());
        }

        await using (var db = CrearContexto())
        {
            var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
                new VentanaRenovacionRepositoryEfCore(db).GuardarNuevaAsync(Ventana()));

            Assert.Equal("VENTANA_YA_DEFINIDA", ex.Codigo);
        }

        await using (var db = CrearContexto())
        {
            Assert.Equal(1, await db.VentanasRenovacion.CountAsync());
        }
    }

    [Fact]
    public async Task VentanaVigenteDelPrograma_SoloConsideraLasDeEseProgramaYEligeLaAbierta()
    {
        await using (var db = CrearContexto())
        {
            var repo = new VentanaRenovacionRepositoryEfCore(db);
            await repo.GuardarNuevaAsync(VentanaRenovacion.Definir(
                Guid.NewGuid(), Ingenieria, new CodigoPeriodo("2026-2"), new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 15), Guid.NewGuid(), Ahora));
            await repo.GuardarNuevaAsync(Ventana());
            await repo.GuardarNuevaAsync(VentanaRenovacion.Definir(
                Guid.NewGuid(), Guid.NewGuid(), new CodigoPeriodo("2027-1"), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), Guid.NewGuid(), Ahora));
        }

        await using (var db = CrearContexto())
        {
            var vigente = await new VentanaRenovacionRepositoryEfCore(db).ObtenerVigenteDelProgramaAsync(Ingenieria, Ahora);

            Assert.Equal("2027-1", vigente!.Periodo.Valor);
            Assert.Equal(Ingenieria, vigente.ProgramaId);
        }
    }

    // ── Cliente S4 -> S2 de la reserva de renovación (tarea 4.2) ─────────────

    [Fact]
    public async Task ClienteReservasS2Http_ReservaDeRenovacion_EnviaElMontoYElScope()
    {
        var reservaId = Guid.NewGuid();
        var (cliente, handler, proveedor) = Cliente(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new ResultadoReservaS2(reservaId, "RESERVADA", 1200m, 1, "USD"))
        });
        var becaId = Guid.NewGuid();

        var resultado = await cliente.ReservarRenovacionAsync(Ingenieria, becaId, "2027-1", 1200m, "USD", Guid.NewGuid());

        Assert.Equal(reservaId, resultado.ReservaId);
        Assert.Equal("fondos.reservar", Assert.Single(proveedor.ScopesSolicitados));
        var solicitud = Assert.Single(handler.Solicitudes);
        Assert.Equal("http://s2.internal:8080/internal/v1/fondos/reservas/renovaciones", solicitud.Uri!.ToString());
        Assert.Contains("\"montoSolicitado\":1200", solicitud.Body);
        Assert.Contains($"\"becaId\":\"{becaId}\"", solicitud.Body);
        Assert.Contains("\"codigoPeriodo\":\"2027-1\"", solicitud.Body);
    }

    [Fact]
    public async Task ClienteReservasS2Http_ReservaDeRenovacion_SinPresupuesto_UsaElLiteralDeLaHu()
    {
        var (cliente, _, _) = Cliente(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = JsonContent.Create(new { title = "Conflicto", detail = "Presupuesto insuficiente (800 USD).", code = "PRESUPUESTO_INSUFICIENTE" })
        });

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            cliente.ReservarRenovacionAsync(Ingenieria, Guid.NewGuid(), "2027-1", 1200m, "USD", Guid.NewGuid()));

        Assert.Equal("PRESUPUESTO_RENOVACION_INSUFICIENTE", ex.Codigo);
        Assert.Equal("El programa no tiene presupuesto disponible para renovar.", ex.Message);
    }

    [Fact]
    public async Task ClienteReservasS2Http_ReservaDeRenovacion_Duplicada()
    {
        var (cliente, _, _) = Cliente(_ => new HttpResponseMessage(HttpStatusCode.Conflict)
        {
            Content = JsonContent.Create(new { title = "Conflicto", detail = "Ya existe una reserva.", code = "RESERVA_DUPLICADA" })
        });

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            cliente.ReservarRenovacionAsync(Ingenieria, Guid.NewGuid(), "2027-1", 1200m, "USD", Guid.NewGuid()));

        Assert.Equal("SOLICITUD_RENOVACION_DUPLICADA", ex.Codigo);
    }

    [Fact]
    public async Task ClienteReservasS2Http_ReservaDeRenovacion_TimeoutOS2Caido_FallaCerrado()
    {
        var (caido, _, _) = Cliente(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var (timeout, _, _) = Cliente(_ => throw new TaskCanceledException("timeout"));

        var ex503 = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            caido.ReservarRenovacionAsync(Ingenieria, Guid.NewGuid(), "2027-1", 1200m, "USD", Guid.NewGuid()));
        var exTimeout = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            timeout.ReservarRenovacionAsync(Ingenieria, Guid.NewGuid(), "2027-1", 1200m, "USD", Guid.NewGuid()));

        Assert.Equal("RESERVA_S2_NO_DISPONIBLE", ex503.Codigo);
        Assert.Equal("RESERVA_S2_NO_DISPONIBLE", exTimeout.Codigo);
    }

    private static (ClienteReservasS2Http Cliente, ManejadorHttpFalso Handler, ProveedorTokenFijo Proveedor) Cliente(
        Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiciosInternos:S2CatalogoBaseUrl"] = "http://s2.internal:8080"
            })
            .Build();
        var proveedor = new ProveedorTokenFijo("tok-s2");
        var handler = new ManejadorHttpFalso(responder);
        var cliente = new ClienteReservasS2Http(new HttpClient(handler), config, proveedor, NullLogger<ClienteReservasS2Http>.Instance);
        return (cliente, handler, proveedor);
    }

    private sealed class ManejadorHttpFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<(Uri? Uri, string Body)> Solicitudes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Solicitudes.Add((request.RequestUri, body));
            return responder(request);
        }
    }

    private sealed class ProveedorTokenFijo(string? token) : IProveedorTokenServicio
    {
        public List<string> ScopesSolicitados { get; } = [];

        public Task<string?> ObtenerTokenAsync(CancellationToken ct = default) => Task.FromResult(token);

        public Task<string?> ObtenerTokenAsync(string scope, string? claveTokenEstatico = null, CancellationToken ct = default)
        {
            ScopesSolicitados.Add(scope);
            return Task.FromResult(token);
        }
    }
}
