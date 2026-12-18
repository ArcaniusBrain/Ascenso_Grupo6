using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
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
/// Pruebas de punta a punta del cierre de la ventana de renovación (RF-26, HU-26.2, R38) sobre la API de S4 y el
/// proceso programado (SQLite, reloj móvil, S2 falso). Cada prueba nombra el escenario de
/// openspec/changes/inactivar-becas-no-renovadas/specs/renovaciones/spec.md.
/// </summary>
public sealed class CierreRenovacionApiTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-1111-1111-1111-111111111111");
    private static readonly Guid Salud = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly CodigoPeriodo Periodo = new("2027-1");

    private readonly RelojMovil _reloj = new(new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.FromHours(-4)));
    private readonly LlamadasS2 _s2 = new();
    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private VentanaRenovacion _ventana = null!;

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
                services.AddSingleton<IRelojNegocio>(_reloj);
                services.RemoveAll<IClienteReservasS2>();
                services.AddSingleton<IClienteReservasS2>(_s2);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();
            _ventana = VentanaRenovacion.Definir(
                Guid.NewGuid(), Ingenieria, Periodo, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), Coordinador, _reloj.AhoraUtc);
            db.VentanasRenovacion.Add(_ventana);
            await db.SaveChangesAsync();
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
    public async Task HU26_2_E4_LaBecaNoRenovadaQuedaInactiva()
    {
        var ana = await SembrarAsync("V-10000005", "Ana Díaz");
        _reloj.Actual = new DateTimeOffset(2026, 12, 16, 0, 5, 0, TimeSpan.FromHours(-4));

        var resultado = await EjecutarCierreAsync();

        Assert.Equal(1, resultado.Inactivadas);
        Assert.Equal(EstadoBeca.Inactiva, await EstadoDe(ana));
        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.INACTIVACION).ToListAsync());
        Assert.Equal("No solicitó la renovación dentro de la ventana", registro.Justificacion.Texto);
        Assert.True(await db.OutboxMessages.AnyAsync(m => m.EventType == "BecaInactivada.v1"));
        Assert.NotNull((await db.VentanasRenovacion.SingleAsync()).CierreCompletadoUtc);
    }

    [Fact]
    public async Task AntesDeTerminarElDiaDeCierre_NoSeInactiva()
    {
        var ana = await SembrarAsync("V-10000005", "Ana Díaz");
        _reloj.Actual = new DateTimeOffset(2026, 12, 15, 23, 59, 0, TimeSpan.FromHours(-4));

        await EjecutarCierreAsync();

        Assert.Equal(EstadoBeca.Activa, await EstadoDe(ana));
    }

    [Fact]
    public async Task InactivacionSinLiberarPresupuestoNiCupo()
    {
        await SembrarAsync("V-10000005", "Ana Díaz");
        _reloj.Actual = new DateTimeOffset(2026, 12, 16, 0, 5, 0, TimeSpan.FromHours(-4));

        await EjecutarCierreAsync();

        // R27: S4 no pide a S2 liberar nada; S2 tampoco libera al consumir BecaInactivada.v1.
        Assert.Empty(_s2.Llamadas);
    }

    [Fact]
    public async Task RechazoResueltoAntesDelCierre()
    {
        var lucia = await SembrarAsync("V-10000004", "Lucía Gómez", conSolicitud: true);
        var solicitudId = await SolicitudDe(lucia);
        var rechazo = await Enviar(HttpMethod.Post, $"/api/v1/becas/{lucia}/renovaciones/{solicitudId}/rechazar", CoordinadorHeaders(),
            new { justificacion = "No se renueva", operationId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.OK, rechazo.StatusCode);
        _reloj.Actual = new DateTimeOffset(2026, 12, 16, 0, 5, 0, TimeSpan.FromHours(-4));

        await EjecutarCierreAsync();

        Assert.Equal(EstadoBeca.Inactiva, await EstadoDe(lucia));
    }

    [Fact]
    public async Task SolicitudPendienteAlCerrarLaVentana()
    {
        var pedro = await SembrarAsync("V-10000002", "Pedro Pérez", conSolicitud: true);
        _reloj.Actual = new DateTimeOffset(2026, 12, 16, 0, 5, 0, TimeSpan.FromHours(-4));

        await EjecutarCierreAsync();

        Assert.Equal(EstadoBeca.Activa, await EstadoDe(pedro));
        await using var db = Db();
        Assert.Equal(EstadoSolicitudRenovacion.Pendiente, (await db.SolicitudesRenovacion.SingleAsync()).Estado);
        Assert.Null((await db.VentanasRenovacion.SingleAsync()).CierreCompletadoUtc);
    }

    [Fact]
    public async Task HU26_2_E5_ExcepcionDelPrograma()
    {
        var ana = await SembrarAsync("V-10000005", "Ana Díaz");

        var resp = await Excepcion(ana, "El programa exceptúa a quien cursa pasantía");
        _reloj.Actual = new DateTimeOffset(2026, 12, 16, 0, 5, 0, TimeSpan.FromHours(-4));
        await EjecutarCierreAsync();

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(ana));
        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.EXCEPCION_RENOVACION).ToListAsync());
        Assert.Equal("El programa exceptúa a quien cursa pasantía", registro.Justificacion.Texto);

        var lista = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/renovaciones/ventanas/{_ventana.Id}/becas-sin-solicitud", CoordinadorHeaders()));
        Assert.True(Assert.Single(lista.GetProperty("items").EnumerateArray()).GetProperty("tieneExcepcion").GetBoolean());
    }

    [Fact]
    public async Task HU26_2_E6_SinCasosPendientes()
    {
        await SembrarAsync("V-10000002", "Pedro Pérez", conSolicitud: true);
        _reloj.Actual = new DateTimeOffset(2026, 12, 16, 0, 5, 0, TimeSpan.FromHours(-4));

        var lista = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/renovaciones/ventanas/{_ventana.Id}/becas-sin-solicitud", CoordinadorHeaders()));

        Assert.Empty(lista.GetProperty("items").EnumerateArray());
        Assert.Equal("Todas las becas activas del programa solicitaron la renovación.", lista.GetProperty("mensaje").GetString());
    }

    [Fact]
    public async Task HU26_2_E11_IntentoDeRenovarUnaBecaYaInactiva()
    {
        var ana = await SembrarAsync("V-10000005", "Ana Díaz");
        _reloj.Actual = new DateTimeOffset(2026, 12, 16, 0, 5, 0, TimeSpan.FromHours(-4));
        await EjecutarCierreAsync();

        var resp = await Enviar(HttpMethod.Post, $"/api/v1/becas/{ana}/renovaciones", Becario("V-10000005"),
            new { codigoPeriodo = "2027-1", operationId = Guid.NewGuid() });

        await AssertProblema(resp, HttpStatusCode.Conflict, "Solo puedes solicitar la renovación con una beca activa.");
        await using var db = Db();
        Assert.Empty(await db.SolicitudesRenovacion.ToListAsync());
    }

    [Fact]
    public async Task HU26_2_E12_ExcepcionSinJustificacion()
    {
        var ana = await SembrarAsync("V-10000005", "Ana Díaz");

        var resp = await Excepcion(ana, "");

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Justifica la excepción.");
        await using var db = Db();
        Assert.Empty(await db.ExcepcionesRenovacion.ToListAsync());
    }

    [Fact]
    public async Task HU26_2_E14_BecasSinSolicitudDeUnProgramaAjeno()
    {
        var ana = await SembrarAsync("V-10000005", "Ana Díaz");
        _reloj.Actual = new DateTimeOffset(2026, 12, 16, 0, 5, 0, TimeSpan.FromHours(-4));

        var lista = await Enviar(HttpMethod.Get, $"/api/v1/becas/renovaciones/ventanas/{_ventana.Id}/becas-sin-solicitud", CoordinadorHeaders(Salud));
        var excepcion = await Excepcion(ana, "Excepción", CoordinadorHeaders(Salud));

        Assert.Equal(HttpStatusCode.Forbidden, lista.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, excepcion.StatusCode);
        await using var db = Db();
        Assert.Empty(await db.ExcepcionesRenovacion.ToListAsync());
    }

    // ── Apoyo ────────────────────────────────────────────────────────────────

    private async Task<Guid> SembrarAsync(string cedula, string nombre, bool conSolicitud = false)
    {
        await using var db = Db();
        var personaId = Guid.NewGuid();
        db.ReferenciasPersonas.Add(new ReferenciaPersona(personaId, cedula, nombre));
        var beca = new Beca(
            Guid.NewGuid(), personaId, Ingenieria, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)]);

        if (conSolicitud)
        {
            var ventana = await db.VentanasRenovacion.SingleAsync();
            beca.SolicitarRenovacion(
                Guid.NewGuid(), ventana, beca.CalcularCompromisoRenovacion(4), null, Guid.NewGuid(), personaId,
                new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.FromHours(-4)));
        }

        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return beca.Id;
    }

    private async Task<ResultadoCierreRenovacion> EjecutarCierreAsync()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ProcesarCierreVentanasRenovacionJob>().EjecutarAsync();
    }

    private Task<HttpResponseMessage> Excepcion(Guid becaId, string justificacion, Dictionary<string, string>? headers = null) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/renovaciones/excepciones", headers ?? CoordinadorHeaders(),
            new { codigoPeriodo = "2027-1", justificacion, operationId = Guid.NewGuid() });

    private async Task<Guid> SolicitudDe(Guid becaId)
    {
        await using var db = Db();
        return await db.SolicitudesRenovacion.Where(s => EF.Property<Guid>(s, "beca_id") == becaId).Select(s => s.Id).SingleAsync();
    }

    private async Task<EstadoBeca> EstadoDe(Guid becaId)
    {
        await using var db = Db();
        return await db.Becas.Where(b => b.Id == becaId).Select(b => b.Estado).SingleAsync();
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
        new(new DbContextOptionsBuilder<BecaDbContext>().UseSqlite(_conexion).Options);

    private sealed class RelojMovil(DateTimeOffset inicial) : IRelojNegocio
    {
        public DateTimeOffset Actual { get; set; } = inicial;
        public DateTimeOffset AhoraUtc => Actual.ToUniversalTime();
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class LlamadasS2 : IClienteReservasS2
    {
        public List<string> Llamadas { get; } = [];

        public Task<ResultadoReservaS2> LiberarReservaAsync(Guid reservaId, Guid operationId, string motivo, CancellationToken ct = default)
        {
            Llamadas.Add($"LIBERAR:{motivo}");
            return Task.FromResult(new ResultadoReservaS2(reservaId, "LIBERADA", 0m, 1, "USD"));
        }

        public Task<ResultadoReservaS2> ReservarOfertaAsync(
            Guid programaId, Guid postulacionId, Guid cicloId, Guid operationId, string? codigoPeriodo, CancellationToken ct = default)
        {
            Llamadas.Add("RESERVAR_OFERTA");
            throw new NotSupportedException();
        }

        public Task<ResultadoReservaS2> ReservarRenovacionAsync(
            Guid programaId, Guid becaId, string codigoPeriodo, decimal monto, string moneda, Guid operationId, CancellationToken ct = default)
        {
            Llamadas.Add("RESERVAR_RENOVACION");
            throw new NotSupportedException();
        }
    }
}
