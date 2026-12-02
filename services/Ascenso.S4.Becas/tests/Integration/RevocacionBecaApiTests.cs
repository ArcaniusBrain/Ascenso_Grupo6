using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.S4.Becas.Domain.Becas;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Seguridad;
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
/// Pruebas de punta a punta de RF-22 sobre la API de S4 (SQLite, reloj fijo, doble del validador de S1, Hangfire
/// desactivado). Cada prueba nombra el escenario de specs/becas/spec.md que verifica.
/// </summary>
public sealed class RevocacionBecaApiTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Arte = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly Guid CoordinadorArte = Guid.Parse("c0000000-0000-0000-0000-000000000003");
    private const string CodigoCorrecto = "482913";

    private readonly ValidadorOtpDeS1Simulado _otp = new();
    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private Guid _juanId;
    private Guid _becaJuanSuspendida;
    private Guid _becaJuanActiva;
    private Guid _becaLuisActiva;
    private Guid _becaRosaInactiva;
    private Guid _becaAnaOtorgada;
    private Guid _becaAnaConcluida;
    private Guid _becaPedroRenovada;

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
                services.AddSingleton<IRelojNegocio>(new RelojFijoIntegracion(new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.FromHours(-4))));
                services.RemoveAll<IValidadorOtp>();
                services.AddSingleton<IValidadorOtp>(_otp);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();

            _juanId = Guid.NewGuid();
            _becaJuanSuspendida = Sembrar(db, _juanId, Ingenieria, EstadoBeca.Suspendida, 3000m);
            _becaJuanActiva = Sembrar(db, _juanId, Ingenieria, EstadoBeca.Activa, 2000m);
            _becaLuisActiva = Sembrar(db, Guid.NewGuid(), Ingenieria, EstadoBeca.Activa, 2000m);
            _becaRosaInactiva = Sembrar(db, Guid.NewGuid(), Arte, EstadoBeca.Inactiva, 2000m);
            _becaAnaOtorgada = Sembrar(db, Guid.NewGuid(), Ingenieria, EstadoBeca.Otorgada, 2000m);
            _becaAnaConcluida = Sembrar(db, Guid.NewGuid(), Ingenieria, EstadoBeca.Concluida, 2000m);
            _becaPedroRenovada = Sembrar(db, Guid.NewGuid(), Ingenieria, EstadoBeca.Renovada, 2000m);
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

    // ── HU-22.1 ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU22_1_E1_RevocacionDeUnaBecaSuspendida()
    {
        var operationId = Guid.NewGuid();

        var resp = await Revocar(_becaJuanSuspendida, "Retiro de la universidad", operationId: operationId);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var cuerpo = await Json(resp);
        Assert.Equal("Revocada", cuerpo.GetProperty("estado").GetString());
        Assert.Equal(operationId, cuerpo.GetProperty("correlationId").GetGuid());

        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.ToListAsync());
        Assert.Equal(TipoDecision.REVOCACION, registro.Tipo);
        Assert.Equal(Coordinador, registro.Actor.UsuarioId);
        Assert.Equal("Retiro de la universidad", registro.Justificacion.Texto);
        Assert.Equal(EstadoBeca.Revocada, await EstadoDe(_becaJuanSuspendida));

        var llamada = Assert.Single(_otp.Llamadas);
        Assert.Equal(TipoOperacionSensible.REVOCAR_BECA, llamada.Operacion);
        Assert.Equal(_becaJuanSuspendida, llamada.RecursoId);
    }

    [Fact]
    public async Task HU22_1_E2_RevocacionDirectaPorIncumplimientoGrave()
    {
        var resp = await Revocar(_becaJuanActiva, "Incumplimiento grave de las condiciones de la beca", grave: true);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal(EstadoBeca.Revocada, await EstadoDe(_becaJuanActiva));
    }

    [Fact]
    public async Task HU22_1_E3_CodigoInvalido()
    {
        var resp = await Revocar(_becaJuanSuspendida, "Retiro de la universidad", codigo: "000000");

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "El código no es válido. Solicita uno nuevo.");
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaJuanSuspendida));
    }

    [Fact]
    public async Task HU22_1_E4_ActivaSinIncumplimientoGrave_NoSeEnviaNiConsumeElCodigo()
    {
        var validacion = await Enviar(HttpMethod.Post, $"/api/v1/becas/{_becaJuanActiva}/revocacion/validar", CoordinadorHeaders(),
            new { motivo = "Retiro de la universidad", incumplimientoGrave = false });
        var revocacion = await Revocar(_becaJuanActiva, "Retiro de la universidad", grave: false);

        const string mensaje = "Una beca activa solo se revoca directamente por incumplimiento grave. Suspéndela primero.";
        await AssertProblema(validacion, HttpStatusCode.UnprocessableEntity, mensaje);
        await AssertProblema(revocacion, HttpStatusCode.UnprocessableEntity, mensaje);
        Assert.Empty(_otp.Llamadas);
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaJuanActiva));
    }

    [Fact]
    public async Task HU22_1_ValidacionPrevia_Procede()
    {
        var resp = await Enviar(HttpMethod.Post, $"/api/v1/becas/{_becaJuanSuspendida}/revocacion/validar", CoordinadorHeaders(),
            new { motivo = "Retiro de la universidad" });

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        Assert.Empty(_otp.Llamadas);
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaJuanSuspendida));
    }

    [Fact]
    public async Task HU22_1_E5_BecaYaRevocada_ConservaLaRevocacionOriginal()
    {
        await Revocar(_becaJuanSuspendida, "Retiro de la universidad");

        var revocar = Accion(await Acciones(_becaJuanSuspendida), "Revocar");
        var segunda = await Revocar(_becaJuanSuspendida, "Otro motivo", grave: true);

        Assert.False(revocar.GetProperty("disponible").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.REVOCACION).ToListAsync());
        Assert.Equal("Retiro de la universidad", registro.Justificacion.Texto);
        Assert.Equal(Coordinador, registro.Actor.UsuarioId);
    }

    [Fact]
    public async Task HU22_1_E7_FaltaElMotivo()
    {
        var resp = await Enviar(HttpMethod.Post, $"/api/v1/becas/{_becaJuanSuspendida}/revocacion/validar", CoordinadorHeaders(),
            new { motivo = "" });

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Debes documentar el motivo de la revocación.");
        Assert.Empty(_otp.Llamadas);
    }

    [Fact]
    public async Task HU22_1_E8_BecaOtorgada_NoOfreceRevocar()
    {
        Assert.False(Accion(await Acciones(_becaAnaOtorgada), "Revocar").GetProperty("disponible").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Revocar(_becaAnaOtorgada, "Motivo", grave: true)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Revocar(_becaPedroRenovada, "Motivo", grave: true)).StatusCode);
        Assert.Empty(_otp.Llamadas);
    }

    [Fact]
    public async Task HU22_1_E9_BecaConcluida_NoSeRevocaNiSeRegistraDecision()
    {
        Assert.False(Accion(await Acciones(_becaAnaConcluida), "Revocar").GetProperty("disponible").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Revocar(_becaAnaConcluida, "Motivo", grave: true)).StatusCode);

        await using var db = Db();
        Assert.Empty(await db.RegistrosDecision.ToListAsync());
    }

    [Fact]
    public async Task HU22_1_E10_RevocacionDirectaPorIncumplirLaPermanencia()
    {
        var resp = await Revocar(_becaJuanActiva, "Incumplimiento de las condiciones de permanencia (HU-25.1)", grave: true);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal(EstadoBeca.Revocada, await EstadoDe(_becaJuanActiva));
    }

    [Fact]
    public async Task HU22_1_E11_RevocacionDeUnaBecaInactiva()
    {
        var resp = await Enviar(
            HttpMethod.Post,
            $"/api/v1/becas/{_becaRosaInactiva}/revocar",
            CoordinadorHeaders(CoordinadorArte, Arte),
            CuerpoRevocacion("La becaria no continuará en el programa", false, CodigoCorrecto, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal(EstadoBeca.Revocada, await EstadoDe(_becaRosaInactiva));
    }

    [Fact]
    public async Task HU22_1_FA6_UsuarioSinFuncionDeCoordinacionDelPrograma()
    {
        var resp = await Enviar(
            HttpMethod.Post,
            $"/api/v1/becas/{_becaJuanSuspendida}/revocar",
            CoordinadorHeaders(CoordinadorArte, Arte),
            CuerpoRevocacion("Retiro de la universidad", false, CodigoCorrecto, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        Assert.Empty(_otp.Llamadas);
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaJuanSuspendida));
    }

    [Fact]
    public async Task HU22_1_FA7_TercerIntentoFallido_BloqueaLaRevocacion()
    {
        await Revocar(_becaJuanSuspendida, "Retiro de la universidad", codigo: "000001");
        await Revocar(_becaJuanSuspendida, "Retiro de la universidad", codigo: "000002");
        var tercero = await Revocar(_becaJuanSuspendida, "Retiro de la universidad", codigo: "000003");
        var conCodigoCorrecto = await Revocar(_becaJuanSuspendida, "Retiro de la universidad");

        Assert.Equal(HttpStatusCode.TooManyRequests, tercero.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, conCodigoCorrecto.StatusCode);
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaJuanSuspendida));
    }

    [Fact]
    public async Task S1NoDisponible_FailClosed()
    {
        _otp.Disponible = false;

        var resp = await Revocar(_becaJuanSuspendida, "Retiro de la universidad");

        await AssertProblema(resp, HttpStatusCode.ServiceUnavailable, MensajesBeca.VerificacionCodigoNoDisponible);
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaJuanSuspendida));
    }

    // ── HU-22.2 ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU22_2_E1_BecaRevocadaV1LlevaElMontoNoDesembolsado()
    {
        await Revocar(_becaJuanSuspendida, "Retiro de la universidad");

        await using var db = Db();
        var mensaje = Assert.Single(await db.OutboxMessages.Where(m => m.EventType == "BecaRevocada.v1").ToListAsync());
        using var sobre = JsonDocument.Parse(mensaje.PayloadJson);
        Assert.Equal("S4", sobre.RootElement.GetProperty("producer").GetString());
        var payload = sobre.RootElement.GetProperty("payload");
        Assert.Equal(_becaJuanSuspendida, payload.GetProperty("becaId").GetGuid());
        Assert.Equal(_juanId, payload.GetProperty("postulanteId").GetGuid());
        Assert.Equal(Ingenieria, payload.GetProperty("programaId").GetGuid());
        Assert.Equal(3000m, payload.GetProperty("montoNoDesembolsado").GetDecimal());
        Assert.Equal("USD", payload.GetProperty("moneda").GetString());
        Assert.Contains(await db.OutboxMessages.Select(m => m.EventType).ToListAsync(), t => t == "DecisionRegistradaV1");
    }

    [Fact]
    public async Task HU22_2_E3_BecaRevocada_NoRecibeMasDesembolsos()
    {
        await Revocar(_becaJuanSuspendida, "Retiro de la universidad");

        await using var db = Db();
        var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(_becaJuanSuspendida);
        var ex = Assert.Throws<ExcepcionDeDominio>(beca!.ExigirDesembolsosPermitidos);
        Assert.Equal(MensajesBeca.DesembolsosBecaRevocada, ex.Message);
    }

    [Fact]
    public async Task HU22_2_E4_RevocacionesEnElMismoPrograma_DosLiberacionesSinPerdidaNiDuplicado()
    {
        var primera = await Revocar(_becaJuanActiva, "Incumplimiento grave", grave: true);
        var segunda = await Revocar(_becaLuisActiva, "Incumplimiento grave", grave: true);

        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        await using var db = Db();
        var montos = (await db.OutboxMessages.Where(m => m.EventType == "BecaRevocada.v1").ToListAsync())
            .Select(m => JsonDocument.Parse(m.PayloadJson).RootElement.GetProperty("payload"))
            .Select(p => (p.GetProperty("becaId").GetGuid(), p.GetProperty("montoNoDesembolsado").GetDecimal()))
            .ToList();
        Assert.Equal(2, montos.Count);
        Assert.Contains((_becaJuanActiva, 2000m), montos);
        Assert.Contains((_becaLuisActiva, 2000m), montos);
    }

    // ── Utilidades ───────────────────────────────────────────────────────────

    private static Guid Sembrar(BecaDbContext db, Guid personaId, Guid programaId, EstadoBeca estado, decimal monto)
    {
        var beca = new Beca(
            Guid.NewGuid(), personaId, programaId, Guid.NewGuid(), estado, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(monto, "USD"), OrigenTramo.Oferta)]);
        db.Becas.Add(beca);
        return beca.Id;
    }

    private static Dictionary<string, string> CoordinadorHeaders(Guid? usuario = null, Guid? programa = null) => new()
    {
        ["X-Actor-Usuario-Id"] = (usuario ?? Coordinador).ToString(),
        ["X-Actor-Rol"] = "COORDINADOR",
        ["X-Actor-Programas"] = (programa ?? Ingenieria).ToString()
    };

    private static object CuerpoRevocacion(string? motivo, bool grave, string codigo, Guid operationId) => new
    {
        justificacion = motivo,
        incumplimientoGrave = grave,
        operationId,
        otp = new { challengeId = Guid.NewGuid(), codigo }
    };

    private Task<HttpResponseMessage> Revocar(Guid becaId, string? motivo, bool grave = false, string codigo = CodigoCorrecto, Guid? operationId = null) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/revocar", CoordinadorHeaders(),
            CuerpoRevocacion(motivo, grave, codigo, operationId ?? Guid.NewGuid()));

    private async Task<JsonElement> Acciones(Guid becaId)
    {
        var resp = await Enviar(HttpMethod.Get, $"/api/v1/becas/{becaId}/acciones", CoordinadorHeaders());
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return (await Json(resp)).GetProperty("acciones");
    }

    private static JsonElement Accion(JsonElement acciones, string nombre) =>
        acciones.EnumerateArray().Single(a => a.GetProperty("accion").GetString() == nombre);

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

    private BecaDbContext Db() => new(new DbContextOptionsBuilder<BecaDbContext>().UseSqlite(_conexion).Options);

    private async Task<EstadoBeca> EstadoDe(Guid becaId)
    {
        await using var db = Db();
        return await db.Becas.Where(b => b.Id == becaId).Select(b => b.Estado).SingleAsync();
    }

    /// <summary>
    /// Simula S1: acepta <see cref="CodigoCorrecto"/>, rechaza los demás y, como S1 (R4a–R4f), bloquea la terna
    /// usuario/operación/recurso desde el tercer intento fallido.
    /// </summary>
    private sealed class ValidadorOtpDeS1Simulado : IValidadorOtp
    {
        private readonly Dictionary<(Guid, Guid), int> _fallos = [];

        public bool Disponible { get; set; } = true;
        public List<(Guid UsuarioId, TipoOperacionSensible Operacion, Guid RecursoId)> Llamadas { get; } = [];

        public Task ValidarYConsumirAsync(Guid usuarioId, TipoOperacionSensible operacion, Guid recursoId, Guid challengeId, string codigo, Guid operationId, CancellationToken ct = default)
        {
            Llamadas.Add((usuarioId, operacion, recursoId));
            if (!Disponible)
            {
                throw ErroresOtp.NoDisponible();
            }

            var clave = (usuarioId, recursoId);
            if (_fallos.GetValueOrDefault(clave) >= 3)
            {
                throw ErroresOtp.Bloqueado();
            }

            if (codigo != CodigoCorrecto)
            {
                _fallos[clave] = _fallos.GetValueOrDefault(clave) + 1;
                throw _fallos[clave] >= 3 ? ErroresOtp.Bloqueado() : ErroresOtp.Invalido();
            }

            return Task.CompletedTask;
        }
    }
}
