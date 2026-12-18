using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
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
/// Pruebas de punta a punta de RF-26 / HU-26.2 (aprobar y rechazar la solicitud de renovación) sobre la API de S4
/// (SQLite, reloj fijo, S2 falso). Cada prueba nombra el escenario de
/// openspec/changes/resolver-solicitud-renovacion/specs/renovaciones/spec.md.
/// </summary>
public sealed class ResolucionRenovacionApiTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-1111-1111-1111-111111111111");
    private static readonly Guid Salud = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Ahora = new(2026, 12, 20, 10, 0, 0, TimeSpan.FromHours(-4));
    private const string SinCumplimiento = "El becario no tiene una evaluación de cumplimiento favorable.";

    private readonly LiberacionesS2 _s2 = new();
    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Hangfire:Habilitado", "false");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<BecaDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<BecaDbContext>>();
                services.AddDbContext<BecaDbContext>(options => options.UseSqlite(_conexion));
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(new RelojFijo(Ahora));
                services.RemoveAll<IClienteReservasS2>();
                services.AddSingleton<IClienteReservasS2>(_s2);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();
        }

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    [Fact]
    public async Task SolicitudPendienteConSuEvaluacion()
    {
        var (becaId, solicitudId, _) = await SembrarAsync("Pedro Pérez", "CUMPLE");

        var detalle = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/{becaId}/renovaciones/{solicitudId}", CoordinadorHeaders()));
        var lista = await Json(await Enviar(HttpMethod.Get, "/api/v1/becas/renovaciones/solicitudes", CoordinadorHeaders()));

        Assert.Equal("PENDIENTE", detalle.GetProperty("solicitud").GetProperty("estado").GetString());
        Assert.Equal("CUMPLE", detalle.GetProperty("ultimaEvaluacion").GetProperty("resultado").GetString());
        Assert.Equal("2026-2", detalle.GetProperty("ultimaEvaluacion").GetProperty("codigoPeriodo").GetString());
        var item = Assert.Single(lista.GetProperty("items").EnumerateArray());
        Assert.Equal("Pedro Pérez", item.GetProperty("nombreBecario").GetString());
        Assert.Equal("CUMPLE", item.GetProperty("resultadoCumplimiento").GetString());
    }

    [Fact]
    public async Task HU26_2_E1_RenovacionAprobada()
    {
        var (becaId, solicitudId, _) = await SembrarAsync("Pedro Pérez", "CUMPLE");

        var resp = await Resolver(becaId, solicitudId, "aprobar", "Cumple condiciones y hay fondos");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("Renovada", (await Json(resp)).GetProperty("estadoBeca").GetString());
        await using var db = Db();
        Assert.Equal(EstadoBeca.Renovada, await db.Becas.Where(b => b.Id == becaId).Select(b => b.Estado).SingleAsync());
        var registro = Assert.Single(await db.RegistrosDecision.ToListAsync());
        Assert.Equal(TipoDecision.RENOVACION_APROBADA, registro.Tipo);
        Assert.Equal("Cumple condiciones y hay fondos", registro.Justificacion.Texto);
        Assert.Equal(Coordinador, registro.Actor.UsuarioId);
        Assert.True(await db.OutboxMessages.AnyAsync(m => m.EventType == "RenovacionAprobada.v1"));
    }

    [Theory]
    [InlineData("NO_CUMPLE")] // HU-26.2 E2.
    [InlineData(null)]        // Sin evaluación de cumplimiento.
    public async Task HU26_2_E2_SinEvaluacionFavorable(string? resultado)
    {
        var (becaId, solicitudId, _) = await SembrarAsync("Lucía Gómez", resultado);

        var resp = await Resolver(becaId, solicitudId, "aprobar", "Intento");

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, SinCumplimiento);
        await using var db = Db();
        Assert.Empty(await db.RegistrosDecision.ToListAsync());
    }

    [Fact]
    public async Task HU26_2_E7_PresupuestoExactamenteSuficiente_NoSeDescuentaOtraVez()
    {
        var (becaId, solicitudId, reservaId) = await SembrarAsync("Pedro Pérez", "CUMPLE", excede: true);

        var resp = await Resolver(becaId, solicitudId, "aprobar", "Cumple");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Empty(_s2.Llamadas);
        await using var db = Db();
        var beca = await db.Becas.Include(b => b.Tramos).SingleAsync(b => b.Id == becaId);
        Assert.Equal(EstadoBeca.Renovada, beca.Estado);
        Assert.Contains(beca.Tramos, t => t.Periodo.Valor == "2027-1" && t.Origen == OrigenTramo.Renovacion);
        var mensaje = await db.OutboxMessages.SingleAsync(m => m.EventType == "RenovacionAprobada.v1");
        Assert.Equal(reservaId, JsonDocument.Parse(mensaje.PayloadJson).RootElement.GetProperty("payload").GetProperty("reservaId").GetGuid());
    }

    [Fact]
    public async Task AprobacionDentroDeLaDuracionOriginal_ElPresupuestoNoCambia()
    {
        var (becaId, solicitudId, _) = await SembrarAsync("Pedro Pérez", "CUMPLE", excede: false);

        var resp = await Resolver(becaId, solicitudId, "aprobar", "Cumple");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Empty(_s2.Llamadas);
    }

    [Fact]
    public async Task HU26_2_E8_BecaRevocadaMientrasLaSolicitudEstaPendiente()
    {
        var (becaId, solicitudId, _) = await SembrarAsync("Lucía Gómez", "CUMPLE", revocada: true);

        var resp = await Resolver(becaId, solicitudId, "aprobar", "Cumple");

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        await using var db = Db();
        Assert.Equal(EstadoBeca.Revocada, await db.Becas.Where(b => b.Id == becaId).Select(b => b.Estado).SingleAsync());
    }

    [Fact]
    public async Task HU26_2_E9_CoordinadorDeOtroPrograma()
    {
        var (becaId, solicitudId, _) = await SembrarAsync("Pedro Pérez", "CUMPLE");

        var aprobar = await Resolver(becaId, solicitudId, "aprobar", "Cumple", CoordinadorHeaders(Salud));
        var rechazar = await Resolver(becaId, solicitudId, "rechazar", "No", CoordinadorHeaders(Salud));
        var detalle = await Enviar(HttpMethod.Get, $"/api/v1/becas/{becaId}/renovaciones/{solicitudId}", CoordinadorHeaders(Salud));
        var lista = await Json(await Enviar(HttpMethod.Get, "/api/v1/becas/renovaciones/solicitudes", CoordinadorHeaders(Salud)));

        Assert.Equal(HttpStatusCode.Forbidden, aprobar.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, rechazar.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, detalle.StatusCode);
        Assert.Empty(lista.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task HU26_2_E13_RenovacionRechazada()
    {
        var (becaId, solicitudId, reservaId) = await SembrarAsync("Lucía Gómez", "CUMPLE", excede: true);

        var resp = await Resolver(becaId, solicitudId, "rechazar", "El becario concluye su carrera en 2026-2");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var cuerpo = await Json(resp);
        Assert.Equal("RECHAZADA", cuerpo.GetProperty("estadoSolicitud").GetString());
        Assert.Equal("Activa", cuerpo.GetProperty("estadoBeca").GetString());
        var liberacion = Assert.Single(_s2.Llamadas);
        Assert.Equal((reservaId!.Value, "RECHAZO"), (liberacion.ReservaId, liberacion.Motivo));

        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.ToListAsync());
        Assert.Equal(TipoDecision.RENOVACION_RECHAZADA, registro.Tipo);
        Assert.Equal("El becario concluye su carrera en 2026-2", registro.Justificacion.Texto);
        Assert.Equal(Coordinador, registro.Actor.UsuarioId);
        Assert.True(await db.OutboxMessages.AnyAsync(m => m.EventType == "RenovacionRechazada.v1"));
    }

    [Fact]
    public async Task RechazoDentroDeLaDuracionOriginal_NoLiberaNada()
    {
        var (becaId, solicitudId, _) = await SembrarAsync("Lucía Gómez", "CUMPLE", excede: false);

        var resp = await Resolver(becaId, solicitudId, "rechazar", "No se renueva");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Empty(_s2.Llamadas);
    }

    // ── Apoyo ────────────────────────────────────────────────────────────────

    private async Task<(Guid BecaId, Guid SolicitudId, Guid? ReservaId)> SembrarAsync(
        string nombre, string? resultado, bool excede = false, bool revocada = false)
    {
        await using var db = Db();
        var personaId = Guid.NewGuid();
        db.ReferenciasPersonas.Add(new ReferenciaPersona(personaId, $"V-{Random.Shared.Next(10_000_000, 99_999_999)}", nombre));

        var ventana = VentanaRenovacion.Definir(
            Guid.NewGuid(), Ingenieria, new CodigoPeriodo("2027-1"), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), Coordinador, Ahora);
        var beca = new Beca(
            Guid.NewGuid(), personaId, Ingenieria, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);
        Guid? reservaId = excede ? Guid.NewGuid() : null;
        var solicitud = beca.SolicitarRenovacion(
            Guid.NewGuid(), ventana, new CompromisoRenovacion(new Dinero(1200m, "USD"), excede), reservaId, Guid.NewGuid(), personaId,
            new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.FromHours(-4)));

        if (revocada)
        {
            beca.Revocar("Incumplimiento grave", incumplimientoGrave: true, Ahora);
        }

        db.Becas.Add(beca);

        if (resultado is not null)
        {
            db.CumplimientosBecas.Add(new ReferenciaCumplimientoBeca(
                beca.Id, Guid.NewGuid(), "2026-2", resultado, new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero)));
        }

        await db.SaveChangesAsync();
        return (beca.Id, solicitud.Id, reservaId);
    }

    private Task<HttpResponseMessage> Resolver(
        Guid becaId, Guid solicitudId, string accion, string justificacion, Dictionary<string, string>? headers = null) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/renovaciones/{solicitudId}/{accion}", headers ?? CoordinadorHeaders(),
            new { justificacion, operationId = Guid.NewGuid() });

    private static Dictionary<string, string> CoordinadorHeaders(Guid? programa = null) => new()
    {
        ["X-Actor-Usuario-Id"] = Coordinador.ToString(),
        ["X-Actor-Rol"] = "COORDINADOR",
        ["X-Actor-Programas"] = (programa ?? Ingenieria).ToString()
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
        new(new DbContextOptionsBuilder<BecaDbContext>().UseSqlite(_conexion).Options);

    private sealed class RelojFijo(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; } = ahora.ToUniversalTime();
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class LiberacionesS2 : IClienteReservasS2
    {
        public List<(Guid ReservaId, string Motivo)> Llamadas { get; } = [];

        public Task<ResultadoReservaS2> LiberarReservaAsync(Guid reservaId, Guid operationId, string motivo, CancellationToken ct = default)
        {
            lock (Llamadas)
            {
                Llamadas.Add((reservaId, motivo));
            }

            return Task.FromResult(new ResultadoReservaS2(reservaId, "LIBERADA", 0m, 1, "USD"));
        }

        public Task<ResultadoReservaS2> ReservarOfertaAsync(
            Guid programaId, Guid postulacionId, Guid cicloId, Guid operationId, string? codigoPeriodo, CancellationToken ct = default)
        {
            lock (Llamadas)
            {
                Llamadas.Add((Guid.Empty, "RESERVA_OFERTA"));
            }

            throw new NotSupportedException();
        }

        public Task<ResultadoReservaS2> ReservarRenovacionAsync(
            Guid programaId, Guid becaId, string codigoPeriodo, decimal monto, string moneda, Guid operationId, CancellationToken ct = default)
        {
            lock (Llamadas)
            {
                Llamadas.Add((Guid.Empty, "RESERVA_RENOVACION"));
            }

            throw new NotSupportedException();
        }
    }
}
