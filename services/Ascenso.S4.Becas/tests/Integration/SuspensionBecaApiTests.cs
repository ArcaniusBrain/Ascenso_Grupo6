using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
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
/// Pruebas de punta a punta de RF-21 sobre la API de S4 (SQLite, reloj fijo, Hangfire desactivado).
/// Cada prueba nombra el escenario de specs/becas/spec.md que verifica.
/// </summary>
public sealed class SuspensionBecaApiTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Arte = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly Guid CoordinadorDos = Guid.Parse("c0000000-0000-0000-0000-000000000002");
    private static readonly Guid CoordinadorArte = Guid.Parse("c0000000-0000-0000-0000-000000000003");

    private readonly RelojMovil _reloj = new(new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.FromHours(-4)));
    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private Guid _pedroId;
    private Guid _luciaId;
    private Guid _becaPedro;
    private Guid _becaLucia;
    private Guid _becaAnaOtorgada;
    private Guid _becaJuanRevocada;
    private Guid _becaAnaConcluida;
    private Guid _becaLuciaPausa;
    private Guid _becaArte;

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
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();

            _pedroId = Guid.NewGuid();
            _luciaId = Guid.NewGuid();
            var anaId = Guid.NewGuid();
            var juanId = Guid.NewGuid();

            db.ReferenciasPersonas.AddRange(
                new ReferenciaPersona(_pedroId, "V-10000002", "Pedro Pérez"),
                new ReferenciaPersona(_luciaId, "V-10000004", "Lucía Gómez"),
                new ReferenciaPersona(anaId, "V-10000005", "Ana Díaz"),
                new ReferenciaPersona(juanId, "V-10000006", "Juan Ruiz"));
            db.ReferenciasProgramas.AddRange(
                new ReferenciaPrograma(Ingenieria, "Becas Ingeniería", Alcance.Completo),
                new ReferenciaPrograma(Arte, "Becas Arte", Alcance.Parcial));

            _becaPedro = Sembrar(db, _pedroId, Ingenieria, EstadoBeca.Activa);
            _becaLucia = Sembrar(db, _luciaId, Ingenieria, EstadoBeca.Activa);
            _becaAnaOtorgada = Sembrar(db, anaId, Ingenieria, EstadoBeca.Otorgada);
            _becaJuanRevocada = Sembrar(db, juanId, Ingenieria, EstadoBeca.Revocada);
            _becaAnaConcluida = Sembrar(db, anaId, Ingenieria, EstadoBeca.Concluida);
            _becaArte = Sembrar(db, juanId, Arte, EstadoBeca.Activa);
            _becaLuciaPausa = Sembrar(
                db, _luciaId, Ingenieria, EstadoBeca.Suspendida,
                [new Suspension(Guid.NewGuid(), TipoSuspension.Pausa, new Justificacion("Pausa"), null, new DateOnly(2027, 3, 1), _reloj.AhoraUtc)]);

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

    // ── HU-21.1 ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU21_1_E1_SuspensionConFechaDeRevision_YPedroLaVeEnElDetalle()
    {
        var resp = await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia de matrícula", "2026-11-15");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var cuerpo = await Json(resp);
        Assert.Equal("Suspendida", cuerpo.GetProperty("estado").GetString());

        var detalle = await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/suspension", Becario("V-10000002"));
        Assert.Equal(HttpStatusCode.OK, detalle.StatusCode);
        var suspension = await Json(detalle);
        Assert.Equal("Constancia de matrícula pendiente", suspension.GetProperty("motivo").GetString());
        Assert.Equal("Entregar la constancia de matrícula", suspension.GetProperty("accionRequerida").GetString());
        Assert.Equal("2026-11-15", suspension.GetProperty("fechaRevision").GetString());

        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.ToListAsync());
        Assert.Equal(TipoDecision.SUSPENSION, registro.Tipo);
        Assert.Equal(Coordinador, registro.Actor.UsuarioId);
        Assert.Equal("Constancia de matrícula pendiente", registro.Justificacion.Texto);

        var evento = await PayloadOutbox(db, "BecaSuspendida.v1");
        Assert.Equal("Constancia de matrícula pendiente", evento.GetProperty("motivo").GetString());
        Assert.Equal(_pedroId, evento.GetProperty("postulanteId").GetGuid());
    }

    [Fact]
    public async Task HU21_1_E2_FaltaLaFechaDeRevision()
    {
        var resp = await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", fechaRevision: null);

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Indica una fecha de revisión o marca la suspensión como indefinida.");
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaPedro));
    }

    [Fact]
    public async Task HU21_1_E3_DesembolsosEnPausa_ReglaDeDominioSobreLaBecaPersistida()
    {
        // La entidad Desembolso llega con RF-19/RF-20; aquí se verifica la regla que consumirán sobre la beca persistida.
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", "2026-11-15");

        await using var db = Db();
        var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(_becaPedro);
        var ex = Assert.Throws<Ascenso.SharedKernel.TiposBase.ExcepcionDeDominio>(beca!.ExigirDesembolsosNoPausados);
        Assert.Equal("La beca está suspendida. Sus desembolsos están en pausa.", ex.Message);
    }

    [Fact]
    public async Task HU21_1_E4_BecaQueNoEstaActiva_NoOfreceSuspender()
    {
        var acciones = await Acciones(_becaAnaOtorgada);

        Assert.False(Accion(acciones, "Suspender").GetProperty("disponible").GetBoolean());

        var resp = await Suspender(_becaAnaOtorgada, "Motivo", "Acción", "2026-11-15");
        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        Assert.Equal(EstadoBeca.Otorgada, await EstadoDe(_becaAnaOtorgada));
    }

    [Fact]
    public async Task HU21_1_E5_SuspensionIndefinida_SinFechaDeRevision()
    {
        var resp = await Suspender(_becaPedro, "Documentación incompleta", "Completar la documentación", fechaRevision: null, indefinida: true);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var suspension = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/suspension", Becario("V-10000002")));
        Assert.True(suspension.GetProperty("indefinida").GetBoolean());
        Assert.Equal(JsonValueKind.Null, suspension.GetProperty("fechaRevision").ValueKind);

        await using var db = Db();
        var evento = await PayloadOutbox(db, "BecaSuspendida.v1");
        Assert.Equal(JsonValueKind.Null, evento.GetProperty("fechaRevision").ValueKind);
    }

    [Fact]
    public async Task HU21_1_E6_SoloElBecarioAfectado()
    {
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", "2026-11-15");

        var ajena = await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/suspension", Becario("V-10000004"));
        Assert.Equal(HttpStatusCode.Forbidden, ajena.StatusCode);

        var propia = await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaLucia}/suspension", Becario("V-10000004"));
        Assert.Equal(HttpStatusCode.NotFound, propia.StatusCode);

        await using var db = Db();
        var eventos = await db.OutboxMessages.Where(m => m.EventType == "BecaSuspendida.v1").ToListAsync();
        var payload = Assert.Single(eventos.Select(m => JsonDocument.Parse(m.PayloadJson).RootElement.GetProperty("payload").Clone()));
        Assert.Equal(_pedroId, payload.GetProperty("postulanteId").GetGuid());
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaLucia));
    }

    [Fact]
    public async Task HU21_1_E8_BecaYaSuspendida_ConservaMotivoYFecha()
    {
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", "2026-11-15");

        var acciones = await Acciones(_becaPedro);
        Assert.False(Accion(acciones, "Suspender").GetProperty("disponible").GetBoolean());

        var segunda = await Suspender(_becaPedro, "Otro motivo", "Otra acción", "2026-12-01");
        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);

        var suspension = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/suspension", CoordinadorHeaders()));
        Assert.Equal("Constancia de matrícula pendiente", suspension.GetProperty("motivo").GetString());
        Assert.Equal("2026-11-15", suspension.GetProperty("fechaRevision").GetString());
    }

    [Fact]
    public async Task HU21_1_E9_FaltaElMotivo()
    {
        var resp = await Suspender(_becaPedro, motivo: "", "Entregar la constancia", "2026-11-15");

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Debes indicar el motivo de la suspensión.");
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaPedro));
    }

    [Fact]
    public async Task HU21_1_FA7_UsuarioSinFuncionDeCoordinacionDelPrograma()
    {
        var acciones = await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/acciones", CoordinadorHeaders(CoordinadorArte, Arte));
        Assert.Equal(HttpStatusCode.Forbidden, acciones.StatusCode);

        var suspension = await Enviar(
            HttpMethod.Post,
            $"/api/v1/becas/{_becaPedro}/suspender",
            CoordinadorHeaders(CoordinadorArte, Arte),
            new { motivo = "Motivo", accionRequerida = "Acción", fechaRevision = "2026-11-15" });
        Assert.Equal(HttpStatusCode.Forbidden, suspension.StatusCode);

        var becario = await Enviar(
            HttpMethod.Post,
            $"/api/v1/becas/{_becaPedro}/suspender",
            Becario("V-10000002"),
            new { motivo = "Motivo", accionRequerida = "Acción", fechaRevision = "2026-11-15" });
        Assert.Equal(HttpStatusCode.Forbidden, becario.StatusCode);

        var anonimo = await _client.PostAsJsonAsync($"/api/v1/becas/{_becaPedro}/suspender", new { motivo = "Motivo" });
        Assert.Equal(HttpStatusCode.Unauthorized, anonimo.StatusCode);

        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaPedro));
    }

    // ── HU-21.2 ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU21_2_E1_ReanudacionConJustificacion()
    {
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", "2026-11-15");
        _reloj.Actual = new DateTimeOffset(2026, 11, 10, 10, 0, 0, TimeSpan.FromHours(-4));

        var resp = await Reanudar(_becaPedro, "Constancia entregada el 10/11/2026");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("Activa", (await Json(resp)).GetProperty("estado").GetString());

        await using var db = Db();
        var reanudacion = Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.REANUDACION).ToListAsync());
        Assert.Equal("Constancia entregada el 10/11/2026", reanudacion.Justificacion.Texto);
        Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.SUSPENSION).ToListAsync());
        Assert.Contains(await db.OutboxMessages.Select(m => m.EventType).ToListAsync(), t => t == "BecaActivada.v1");

        var beca = await new BecaRepositoryEfCore(db).ObtenerPorIdAsync(_becaPedro);
        beca!.ExigirDesembolsosNoPausados();
        Assert.Equal("Constancia de matrícula pendiente", Assert.Single(beca.Suspensiones).Motivo.Texto);
    }

    [Fact]
    public async Task HU21_2_E2_SinJustificacion()
    {
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", "2026-11-15");

        var resp = await Reanudar(_becaPedro, "");

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Debes justificar la reanudación.");
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaPedro));
    }

    [Fact]
    public async Task HU21_2_E3_BecaEnPausa_RemiteALaReactivacion()
    {
        var reanudar = Accion(await Acciones(_becaLuciaPausa), "Reanudar");

        Assert.False(reanudar.GetProperty("disponible").GetBoolean());
        Assert.Equal(MensajesBeca.BecaEnPausa, reanudar.GetProperty("motivoNoDisponible").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Reanudar(_becaLuciaPausa, "Justificación")).StatusCode);
    }

    [Fact]
    public async Task HU21_2_E4_BecaRevocada_NoOfreceReanudar()
    {
        Assert.False(Accion(await Acciones(_becaJuanRevocada), "Reanudar").GetProperty("disponible").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, (await Reanudar(_becaJuanRevocada, "Justificación")).StatusCode);
    }

    [Fact]
    public async Task HU21_2_E5_BecaConcluida_NoSeReactiva()
    {
        var reanudar = Accion(await Acciones(_becaAnaConcluida), "Reanudar");

        Assert.False(reanudar.GetProperty("disponible").GetBoolean());
        Assert.Equal("Una beca concluida no se reactiva.", reanudar.GetProperty("motivoNoDisponible").GetString());
    }

    [Fact]
    public async Task HU21_2_E6_ReanudacionPorDosCoordinadores_UnaSolaSeRegistra()
    {
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", "2026-11-15");

        var primera = await Enviar(HttpMethod.Post, $"/api/v1/becas/{_becaPedro}/reanudar", CoordinadorHeaders(), new { justificacion = "Constancia entregada" });
        var segunda = await Enviar(HttpMethod.Post, $"/api/v1/becas/{_becaPedro}/reanudar", CoordinadorHeaders(CoordinadorDos, Ingenieria), new { justificacion = "Constancia entregada" });

        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        await AssertProblema(segunda, HttpStatusCode.Conflict, "La beca ya no está suspendida.");

        await using var db = Db();
        Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.REANUDACION).ToListAsync());
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaPedro));
    }

    // ── HU-21.3 ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task HU21_3_E1_AvisoAlLlegarLaFechaDeRevision()
    {
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", "2026-11-15");
        _reloj.Actual = new DateTimeOffset(2026, 11, 15, 1, 0, 0, TimeSpan.FromHours(-4));

        Assert.Equal(1, await EjecutarVigilancia());

        await using var db = Db();
        var aviso = await PayloadOutbox(db, "RevisionSuspensionAlcanzada.v1");
        Assert.Equal(_becaPedro, aviso.GetProperty("becaId").GetGuid());
        Assert.Equal(_pedroId, aviso.GetProperty("postulanteId").GetGuid());
        Assert.Equal(Ingenieria, aviso.GetProperty("programaId").GetGuid());
        Assert.Equal("Constancia de matrícula pendiente", aviso.GetProperty("motivo").GetString());
        Assert.Equal("2026-11-15", aviso.GetProperty("fechaRevision").GetString());
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaPedro));
        Assert.Single(await db.RegistrosDecision.ToListAsync());
    }

    [Fact]
    public async Task HU21_3_E5_ElDiaDeRevisionSeCuentaEnUtcMenos4()
    {
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", "2026-11-15");

        _reloj.Actual = new DateTimeOffset(2026, 11, 14, 23, 0, 0, TimeSpan.FromHours(-4));
        Assert.Equal(0, await EjecutarVigilancia());

        _reloj.Actual = new DateTimeOffset(2026, 11, 15, 0, 5, 0, TimeSpan.FromHours(-4));
        Assert.Equal(1, await EjecutarVigilancia());
        Assert.Equal(0, await EjecutarVigilancia());
    }

    [Fact]
    public async Task HU21_3_E6_ElAvisoIdentificaElProgramaDeLaBeca()
    {
        await Enviar(
            HttpMethod.Post,
            $"/api/v1/becas/{_becaArte}/suspender",
            CoordinadorHeaders(CoordinadorArte, Arte),
            new { motivo = "Constancia de matrícula pendiente", accionRequerida = "Entregar la constancia", fechaRevision = "2026-11-15" });
        _reloj.Actual = new DateTimeOffset(2026, 11, 15, 1, 0, 0, TimeSpan.FromHours(-4));

        Assert.Equal(1, await EjecutarVigilancia());

        await using var db = Db();
        Assert.Equal(Arte, (await PayloadOutbox(db, "RevisionSuspensionAlcanzada.v1")).GetProperty("programaId").GetGuid());
    }

    // ── HU-21.3 · Bandeja de suspensiones del coordinador (mostrar-gestion-estado-beca D7) ──────────────────────

    [Fact]
    public async Task HU21_3_E1_BandejaDelCoordinador_MarcaLaRevisionPendienteEnUtcMenos4()
    {
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia de matrícula", "2026-11-15");
        await Suspender(_becaLucia, "Reporte académico pendiente", "Entregar el reporte", null, indefinida: true);

        _reloj.Actual = new DateTimeOffset(2026, 11, 14, 23, 0, 0, TimeSpan.FromHours(-4));
        var antes = await SuspensionesVigentes(CoordinadorHeaders());
        Assert.Equal(HttpStatusCode.OK, antes.StatusCode);
        var filasAntes = (await Json(antes)).EnumerateArray().ToList();
        Assert.Equal(2, filasAntes.Count);
        Assert.All(filasAntes, f => Assert.False(f.GetProperty("revisionAlcanzada").GetBoolean()));

        _reloj.Actual = new DateTimeOffset(2026, 11, 15, 0, 5, 0, TimeSpan.FromHours(-4));
        var filas = (await Json(await SuspensionesVigentes(CoordinadorHeaders()))).EnumerateArray().ToList();

        var pedro = filas.Single(f => f.GetProperty("becaId").GetGuid() == _becaPedro);
        Assert.True(pedro.GetProperty("revisionAlcanzada").GetBoolean());
        Assert.Equal("2026-11-15", pedro.GetProperty("fechaRevision").GetString());
        Assert.Equal("Constancia de matrícula pendiente", pedro.GetProperty("motivo").GetString());
        Assert.Equal("Pedro Pérez", pedro.GetProperty("nombreBecario").GetString());
        Assert.Equal("Becas Ingeniería", pedro.GetProperty("nombrePrograma").GetString());

        // HU-21.3 E3: la indefinida nunca queda pendiente de revisión.
        var lucia = filas.Single(f => f.GetProperty("becaId").GetGuid() == _becaLucia);
        Assert.True(lucia.GetProperty("indefinida").GetBoolean());
        Assert.False(lucia.GetProperty("revisionAlcanzada").GetBoolean());

        // La pausa de Lucía no es una suspensión de RF-21.
        Assert.DoesNotContain(filas, f => f.GetProperty("becaId").GetGuid() == _becaLuciaPausa);
    }

    [Fact]
    public async Task HU21_3_E6_BandejaDeOtroPrograma_NoVeLaBeca()
    {
        await Suspender(_becaPedro, "Constancia de matrícula pendiente", "Entregar la constancia", "2026-11-15");

        var resp = await SuspensionesVigentes(CoordinadorHeaders(CoordinadorArte, Arte));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Empty((await Json(resp)).EnumerateArray());
    }

    [Fact]
    public async Task Bandeja_BecarioRecibe403_YSinActor401()
    {
        await AssertProblema(
            await SuspensionesVigentes(Becario("V-10000002")),
            HttpStatusCode.Forbidden,
            "Solo el coordinador del programa de esta beca puede gestionarla.");

        var sinActor = await Enviar(HttpMethod.Get, "/api/v1/becas/suspensiones/vigentes", []);
        Assert.Equal(HttpStatusCode.Unauthorized, sinActor.StatusCode);
    }

    private Task<HttpResponseMessage> SuspensionesVigentes(Dictionary<string, string> headers) =>
        Enviar(HttpMethod.Get, "/api/v1/becas/suspensiones/vigentes", headers);

    // ── Utilidades ───────────────────────────────────────────────────────────

    private static Guid Sembrar(BecaDbContext db, Guid personaId, Guid programaId, EstadoBeca estado, IEnumerable<Suspension>? suspensiones = null)
    {
        var beca = new Beca(
            Guid.NewGuid(), personaId, programaId, Guid.NewGuid(), estado, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
            suspensiones);
        db.Becas.Add(beca);
        return beca.Id;
    }

    private static Dictionary<string, string> CoordinadorHeaders(Guid? usuario = null, Guid? programa = null) => new()
    {
        ["X-Actor-Usuario-Id"] = (usuario ?? Coordinador).ToString(),
        ["X-Actor-Rol"] = "COORDINADOR",
        ["X-Actor-Programas"] = (programa ?? Ingenieria).ToString()
    };

    private static Dictionary<string, string> Becario(string cedula) => new()
    {
        ["X-Actor-Usuario-Id"] = Guid.NewGuid().ToString(),
        ["X-Actor-Rol"] = "BECARIO",
        ["X-Actor-Cedula"] = cedula
    };

    private Task<HttpResponseMessage> Suspender(Guid becaId, string? motivo, string? accion, string? fechaRevision, bool indefinida = false) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/suspender", CoordinadorHeaders(),
            new { motivo, accionRequerida = accion, fechaRevision, indefinida });

    private Task<HttpResponseMessage> Reanudar(Guid becaId, string? justificacion) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/reanudar", CoordinadorHeaders(), new { justificacion });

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

    private BecaDbContext Db() =>
        new(new DbContextOptionsBuilder<BecaDbContext>().UseSqlite(_conexion).Options);

    private async Task<EstadoBeca> EstadoDe(Guid becaId)
    {
        await using var db = Db();
        return await db.Becas.Where(b => b.Id == becaId).Select(b => b.Estado).SingleAsync();
    }

    private static async Task<JsonElement> PayloadOutbox(BecaDbContext db, string eventType)
    {
        var mensaje = Assert.Single(await db.OutboxMessages.Where(m => m.EventType == eventType).ToListAsync());
        return JsonDocument.Parse(mensaje.PayloadJson).RootElement.GetProperty("payload").Clone();
    }

    private async Task<int> EjecutarVigilancia()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<VigilarRevisionesSuspensionJob>().EjecutarAsync();
    }

    private sealed class RelojMovil(DateTimeOffset inicial) : IRelojNegocio
    {
        public DateTimeOffset Actual { get; set; } = inicial;
        public DateTimeOffset AhoraUtc => Actual.ToUniversalTime();
        public DateTimeOffset AhoraCaracas => Actual.ToOffset(RelojSistemaCaracas.DesfaseCaracas);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
