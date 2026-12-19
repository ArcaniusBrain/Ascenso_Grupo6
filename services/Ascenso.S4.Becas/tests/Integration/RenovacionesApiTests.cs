using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.TiposBase;
using Ascenso.SharedKernel.Trazabilidad;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Pruebas de punta a punta de RF-26 / HU-26.1 sobre la API de S4 (SQLite, reloj fijo, S2 falso, Hangfire desactivado).
/// Cada prueba nombra el escenario de openspec/changes/solicitar-renovacion-beca/specs/renovaciones/spec.md.
/// </summary>
public sealed class RenovacionesApiTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-1111-1111-1111-111111111111");
    private static readonly Guid Salud = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private const string CedulaPedro = "V-10000002";
    private const string CedulaLucia = "V-10000004";
    private const string CedulaAna = "V-10000005";
    private const string CedulaLuciaSalud = "V-10000007";
    private const string NoAbierta = "La ventana de renovación para 2027-1 no está abierta.";
    private const string SinPresupuesto = "El programa no tiene presupuesto disponible para renovar.";

    private readonly RelojMovil _reloj = new(new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.FromHours(-4)));
    private readonly ReservasS2Falsas _s2 = new();
    // Base en archivo y no una conexión compartida en memoria: SqliteConnection no admite uso simultáneo, y
    // SolicitudesConcurrentesPorElMismoSaldo atiende dos solicitudes a la vez. Cada contexto abre su propia conexión.
    private readonly string _rutaDb = Path.Combine(Path.GetTempPath(), $"ascenso_s4_rf26_{Guid.NewGuid():N}.db");
    private string CadenaConexion => $"Data Source={_rutaDb};Default Timeout=5";
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private Guid _becaPedro;      // Activa, 1 tramo de 2.000 USD, oferta de 4 periodos (renovación cubierta).
    private Guid _becaLucia;      // Activa, oferta de 1 periodo (renovación que excede).
    private Guid _becaAna;        // Activa, oferta de 1 periodo (renovación que excede).
    private Guid _becaLuciaSusp;  // Suspendida.
    private Guid _becaLuciaSalud; // Activa en "Becas Salud".

    public async Task InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Hangfire:Habilitado", "false");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<BecaDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<BecaDbContext>>();
                services.AddDbContext<BecaDbContext>(options => options.UseSqlite(CadenaConexion));
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(_reloj);
                services.RemoveAll<IClienteReservasS2>();
                services.AddSingleton<IClienteReservasS2>(_s2);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");

            db.ReferenciasProgramas.AddRange(
                new ReferenciaPrograma(Ingenieria, "Becas Ingeniería", Alcance.Completo),
                new ReferenciaPrograma(Salud, "Becas Salud", Alcance.Completo));

            _becaPedro = Sembrar(db, CedulaPedro, "Pedro Pérez", Ingenieria, EstadoBeca.Activa, duracion: 4, monto: 2000m);
            _becaLucia = Sembrar(db, CedulaLucia, "Lucía Gómez", Ingenieria, EstadoBeca.Activa, duracion: 1);
            _becaAna = Sembrar(db, CedulaAna, "Ana Díaz", Ingenieria, EstadoBeca.Activa, duracion: 1);
            _becaLuciaSusp = Sembrar(db, "V-10000006", "Lucía Suspendida", Ingenieria, EstadoBeca.Suspendida, duracion: 4);
            _becaLuciaSalud = Sembrar(db, CedulaLuciaSalud, "Lucía Salud", Salud, EstadoBeca.Activa, duracion: 4);

            await db.SaveChangesAsync();
        }

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();

        using (var conexion = new SqliteConnection(CadenaConexion))
        {
            SqliteConnection.ClearPool(conexion);
        }

        foreach (var archivo in new[] { _rutaDb, $"{_rutaDb}-wal", $"{_rutaDb}-shm" })
        {
            try
            {
                File.Delete(archivo);
            }
            catch (IOException)
            {
                // Limpieza de mejor esfuerzo: en Windows otro proceso puede tener el archivo abierto.
            }
        }
    }

    // ── Definición de la ventana ─────────────────────────────────────────────

    [Fact]
    public async Task HU26_1_E1_VentanaDefinida_YLosBecariosDelProgramaLaVen()
    {
        var resp = await DefinirVentana("2026-12-01", "2026-12-15");

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var ventana = await Json(resp);
        Assert.Equal("2027-1", ventana.GetProperty("codigoPeriodo").GetString());

        var vista = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/renovacion", Becario(CedulaPedro)));
        Assert.Equal("2026-12-15", vista.GetProperty("ventana").GetProperty("cierre").GetString());
        Assert.Equal("PROXIMA", vista.GetProperty("ventana").GetProperty("estadoVentana").GetString());
    }

    [Fact]
    public async Task HU26_1_E2_FechasIncoherentes()
    {
        var resp = await DefinirVentana("2026-12-15", "2026-12-01");

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "La fecha de cierre debe ser posterior a la de apertura.");
        await using var db = Db();
        Assert.Empty(await db.VentanasRenovacion.ToListAsync());
    }

    [Fact]
    public async Task HU26_1_E10_VentanaYaDefinida_MuestraLaExistente()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");

        var segunda = await DefinirVentana("2026-12-02", "2026-12-20");
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        var existente = (await Json(segunda)).GetProperty("ventanaExistente");
        Assert.Equal("2026-12-01", existente.GetProperty("apertura").GetString());
        Assert.Equal("2026-12-15", existente.GetProperty("cierre").GetString());

        var consulta = await Enviar(HttpMethod.Get, $"/api/v1/becas/renovaciones/ventanas?programaId={Ingenieria}&codigoPeriodo=2027-1", CoordinadorHeaders());
        Assert.Equal(HttpStatusCode.OK, consulta.StatusCode);
        Assert.Equal("2026-12-15", (await Json(consulta)).GetProperty("cierre").GetString());
    }

    [Fact]
    public async Task CoordinadorDeOtroPrograma_NoDefineLaVentana()
    {
        var resp = await Enviar(HttpMethod.Post, "/api/v1/becas/renovaciones/ventanas", CoordinadorHeaders(Salud),
            new { programaId = Ingenieria, codigoPeriodo = "2027-1", apertura = "2026-12-01", cierre = "2026-12-15" });

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    // ── Consulta del becario ─────────────────────────────────────────────────

    [Fact]
    public async Task HU26_1_E3_ProgramaSinVentana()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");

        var vista = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaLuciaSalud}/renovacion", Becario(CedulaLuciaSalud)));

        Assert.Equal(JsonValueKind.Null, vista.GetProperty("ventana").ValueKind);
        Assert.Equal("Aún no hay una ventana de renovación definida para tu programa.", vista.GetProperty("mensaje").GetString());
    }

    [Fact]
    public async Task HU26_1_E9_BecarioDeOtroPrograma_NoVeNiUsaLaVentanaDeIngenieria()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 5, 10);

        var vista = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaLuciaSalud}/renovacion", Becario(CedulaLuciaSalud)));
        var solicitud = await Solicitar(_becaLuciaSalud, CedulaLuciaSalud);

        Assert.Equal(JsonValueKind.Null, vista.GetProperty("ventana").ValueKind);
        await AssertProblema(solicitud, HttpStatusCode.UnprocessableEntity, NoAbierta);
        await using var db = Db();
        Assert.Empty(await db.SolicitudesRenovacion.ToListAsync());
    }

    [Fact]
    public async Task BecarioAjeno_NoVeLaRenovacionDeOtraBeca()
    {
        var resp = await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/renovacion", Becario(CedulaLucia));

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    // ── Solicitud dentro y fuera de la ventana (UTC-4) ───────────────────────

    [Fact]
    public async Task HU26_1_E4_SolicitudDentroDeLaVentana()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 5, 10);

        var resp = await Solicitar(_becaPedro, CedulaPedro);

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        Assert.Equal("PENDIENTE", (await Json(resp)).GetProperty("estado").GetString());
    }

    [Fact]
    public async Task HU26_1_E7_SolicitudALas2359DelDiaDeCierre()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 15, 23, 59);

        var resp = await Solicitar(_becaPedro, CedulaPedro);

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
    }

    [Theory]
    [InlineData(2026, 12, 18, 10, 0)] // HU-26.1 E5: fuera de la ventana.
    [InlineData(2026, 11, 28, 10, 0)] // HU-26.1 E8: antes de la apertura.
    [InlineData(2026, 12, 16, 0, 5)]  // HU-26.1 E11: pasada la medianoche del día de cierre.
    public async Task HU26_1_E5_E8_E11_FueraDeLaVentana(int anio, int mes, int dia, int hora, int minuto)
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(anio, mes, dia, hora, minuto);

        var resp = await Solicitar(_becaPedro, CedulaPedro);

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, NoAbierta);
        await using var db = Db();
        Assert.Empty(await db.SolicitudesRenovacion.ToListAsync());
    }

    [Fact]
    public async Task HU26_1_E6_BecaSuspendida()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 5, 10);

        var resp = await Solicitar(_becaLuciaSusp, "V-10000006");

        await AssertProblema(resp, HttpStatusCode.Conflict, "Solo puedes solicitar la renovación con una beca activa.");
        Assert.Empty(_s2.Reservas);
    }

    // ── Monto y compromiso de presupuesto (R31 + R32) ────────────────────────

    [Fact]
    public async Task MontoFijadoConElUltimoPeriodoDeLaBeca()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 5, 10);

        var solicitud = await Json(await Solicitar(_becaPedro, CedulaPedro));

        Assert.Equal(2000m, solicitud.GetProperty("montoComprometido").GetDecimal());
        Assert.Equal("USD", solicitud.GetProperty("moneda").GetString());
    }

    [Fact]
    public async Task RenovacionDentroDeLaDuracionOriginal_NoComprometePresupuestoAdicional()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 5, 10);

        var solicitud = await Json(await Solicitar(_becaPedro, CedulaPedro));

        Assert.False(solicitud.GetProperty("excedeDuracionOriginal").GetBoolean());
        Assert.Empty(_s2.Reservas);
    }

    [Fact]
    public async Task RenovacionQueExcedeLaDuracionOriginal_ComprometeSuMontoEnS2()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 5, 10);

        var solicitud = await Json(await Solicitar(_becaLucia, CedulaLucia));

        Assert.True(solicitud.GetProperty("excedeDuracionOriginal").GetBoolean());
        var reserva = Assert.Single(_s2.Reservas);
        Assert.Equal((_becaLucia, "2027-1", 1200m), (reserva.BecaId, reserva.Periodo, reserva.Monto));

        await using var db = Db();
        Assert.NotNull(Assert.Single(await db.SolicitudesRenovacion.ToListAsync()).ReservaId);
    }

    [Fact]
    public async Task ProgramaSinPresupuesto()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 5, 10);
        _s2.SaldoDisponible = 0m;

        var resp = await Solicitar(_becaLucia, CedulaLucia);

        await AssertProblema(resp, HttpStatusCode.Conflict, SinPresupuesto);
        await using var db = Db();
        Assert.Empty(await db.SolicitudesRenovacion.ToListAsync());
    }

    [Fact]
    public async Task SolicitudesConcurrentesPorElMismoSaldo()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 5, 10);
        _s2.SaldoDisponible = 1200m;

        var respuestas = await Task.WhenAll(Solicitar(_becaLucia, CedulaLucia), Solicitar(_becaAna, CedulaAna));

        Assert.Single(respuestas, r => r.StatusCode == HttpStatusCode.Created);
        var rechazada = Assert.Single(respuestas, r => r.StatusCode != HttpStatusCode.Created);
        await AssertProblema(rechazada, HttpStatusCode.Conflict, SinPresupuesto);
        await using var db = Db();
        Assert.Single(await db.SolicitudesRenovacion.ToListAsync());
    }

    // ── Trazabilidad (HU-35.1) y Outbox (tarea 4.3) ──────────────────────────

    [Fact]
    public async Task SolicitudRegistradaConSuFecha()
    {
        await DefinirVentana("2026-12-01", "2026-12-15");
        _reloj.Actual = EnCaracas(2026, 12, 5, 10);

        var resp = await Solicitar(_becaLucia, CedulaLucia, out var operationId);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);

        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.ToListAsync());
        Assert.Equal(TipoDecision.RENOVACION_SOLICITADA, registro.Tipo);
        Assert.Equal(operationId, registro.CorrelationId);
        Assert.Equal(new DateOnly(2026, 12, 5), DateOnly.FromDateTime(RelojSistemaCaracas.ConvertirACaracas(registro.OcurridoEnUtc).DateTime));
        Assert.Equal(_becaLucia.ToString("D"), registro.Sujeto.Id);
        Assert.Contains("\"codigoPeriodo\":\"2027-1\"", registro.DatosJson);
        Assert.Contains("\"monto\":1200", registro.DatosJson);
        Assert.Contains($"\"reservaId\":\"{_s2.Reservas[0].ReservaId}\"", registro.DatosJson);

        var tipos = await db.OutboxMessages.Select(m => m.EventType).ToListAsync();
        Assert.Contains("RenovacionSolicitada.v1", tipos);
        Assert.Contains(tipos, t => t.StartsWith("DecisionRegistrada", StringComparison.Ordinal));

        var mensaje = await db.OutboxMessages.SingleAsync(m => m.EventType == "RenovacionSolicitada.v1");
        var payload = JsonDocument.Parse(mensaje.PayloadJson).RootElement.GetProperty("payload");
        Assert.Equal(_s2.Reservas[0].ReservaId, payload.GetProperty("reservaId").GetGuid());
        Assert.True(payload.GetProperty("excedeDuracionOriginal").GetBoolean());
    }

    // ── Apoyo ────────────────────────────────────────────────────────────────

    private static Guid Sembrar(
        BecaDbContext db, string cedula, string nombre, Guid programaId, EstadoBeca estado, int duracion, decimal monto = 1200m)
    {
        var personaId = Guid.NewGuid();
        db.ReferenciasPersonas.Add(new ReferenciaPersona(personaId, cedula, nombre));

        var oferta = new Oferta(
            Guid.NewGuid(), Guid.NewGuid(), personaId, programaId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new CodigoPeriodo("2026-2"), new Dinero(monto, "USD"), duracion, exigeCompromiso: false,
            new CondicionesPermanencia(14m, 0, null), new FechaLimite(new DateOnly(2026, 6, 30)), "ofertas/carta.pdf",
            EstadoOferta.Aceptada);
        db.Ofertas.Add(oferta);

        var beca = new Beca(
            Guid.NewGuid(), personaId, programaId, oferta.Id, estado, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(monto, "USD"), OrigenTramo.Oferta)]);
        db.Becas.Add(beca);
        return beca.Id;
    }

    private Task<HttpResponseMessage> DefinirVentana(string apertura, string cierre) =>
        Enviar(HttpMethod.Post, "/api/v1/becas/renovaciones/ventanas", CoordinadorHeaders(),
            new { programaId = Ingenieria, codigoPeriodo = "2027-1", apertura, cierre });

    private Task<HttpResponseMessage> Solicitar(Guid becaId, string cedula) => Solicitar(becaId, cedula, out _);

    private Task<HttpResponseMessage> Solicitar(Guid becaId, string cedula, out Guid operationId)
    {
        operationId = Guid.NewGuid();
        return Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/renovaciones", Becario(cedula),
            new { codigoPeriodo = "2027-1", operationId });
    }

    private static Dictionary<string, string> CoordinadorHeaders(Guid? programa = null) => new()
    {
        ["X-Actor-Usuario-Id"] = Coordinador.ToString(),
        ["X-Actor-Rol"] = "COORDINADOR",
        ["X-Actor-Programas"] = (programa ?? Ingenieria).ToString()
    };

    private static Dictionary<string, string> Becario(string cedula) => new()
    {
        ["X-Actor-Usuario-Id"] = Guid.NewGuid().ToString(),
        ["X-Actor-Rol"] = "BECARIO",
        ["X-Actor-Cedula"] = cedula
    };

    private async Task<HttpResponseMessage> Enviar(HttpMethod metodo, string url, Dictionary<string, string> headers, object? cuerpo = null)
    {
        using var solicitud = new HttpRequestMessage(metodo, url);
        foreach (var (clave, valor) in headers)
        {
            solicitud.Headers.Add(clave, valor);
        }

        if (cuerpo is not null)
        {
            solicitud.Content = JsonContent.Create(cuerpo);
        }

        return await _client.SendAsync(solicitud);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage resp) =>
        JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement.Clone();

    private static async Task AssertProblema(HttpResponseMessage resp, HttpStatusCode esperado, string detalle)
    {
        Assert.Equal(esperado, resp.StatusCode);
        Assert.Equal("application/problem+json", resp.Content.Headers.ContentType?.MediaType);
        Assert.Equal(detalle, (await Json(resp)).GetProperty("detail").GetString());
    }

    private BecaDbContext Db() =>
        new(new DbContextOptionsBuilder<BecaDbContext>().UseSqlite(CadenaConexion).Options);

    private static DateTimeOffset EnCaracas(int anio, int mes, int dia, int hora, int minuto = 0) =>
        new(anio, mes, dia, hora, minuto, 0, TimeSpan.FromHours(-4));

    private sealed class RelojMovil(DateTimeOffset inicial) : IRelojNegocio
    {
        public DateTimeOffset Actual { get; set; } = inicial;
        public DateTimeOffset AhoraUtc => Actual.ToUniversalTime();
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    /// <summary>S2 falso con un saldo que se descuenta de forma atómica, como PresupuestoPrograma (C19).</summary>
    private sealed class ReservasS2Falsas : IClienteReservasS2
    {
        private readonly Lock _cerrojo = new();

        public decimal SaldoDisponible { get; set; } = 1_000_000m;
        public List<(Guid ReservaId, Guid BecaId, string Periodo, decimal Monto)> Reservas { get; } = [];
        public List<(Guid ReservaId, string Motivo)> Liberaciones { get; } = [];

        public Task<ResultadoReservaS2> ReservarRenovacionAsync(
            Guid programaId,
            Guid becaId,
            string codigoPeriodo,
            decimal monto,
            string moneda,
            Guid operationId,
            CancellationToken ct = default)
        {
            lock (_cerrojo)
            {
                if (SaldoDisponible < monto)
                {
                    throw new ExcepcionDeDominio(MensajesBeca.ProgramaSinPresupuestoParaRenovar, "PRESUPUESTO_RENOVACION_INSUFICIENTE");
                }

                SaldoDisponible -= monto;
                var reservaId = Guid.NewGuid();
                Reservas.Add((reservaId, becaId, codigoPeriodo, monto));
                return Task.FromResult(new ResultadoReservaS2(reservaId, "RESERVADA", monto, 1, moneda));
            }
        }

        public Task<ResultadoReservaS2> ReservarOfertaAsync(
            Guid programaId, Guid postulacionId, Guid cicloId, Guid operationId, string? codigoPeriodo, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<ResultadoReservaS2> LiberarReservaAsync(Guid reservaId, Guid operationId, string motivo, CancellationToken ct = default)
        {
            lock (_cerrojo)
            {
                Liberaciones.Add((reservaId, motivo));
            }

            return Task.FromResult(new ResultadoReservaS2(reservaId, "LIBERADA", 0m, 1, "USD"));
        }
    }
}
