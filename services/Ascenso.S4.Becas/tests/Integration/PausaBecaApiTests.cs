using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.CasosDeUso.Pausas;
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
/// Pruebas de punta a punta de RF-27 sobre la API de S4 (SQLite, reloj movible, Hangfire desactivado). Cada prueba
/// nombra el escenario de <c>openspec/changes/pausar-y-reactivar-beca/specs/becas/spec.md</c> que verifica.
/// </summary>
public sealed class PausaBecaApiTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-3333-3333-3333-bbbbbbbbbbbb");
    private static readonly Guid Arte = Guid.Parse("aaaaaaaa-3333-3333-3333-aaaaaaaaaaaa");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-3333-0000-0000-000000000001");
    private static readonly Guid CoordinadorArte = Guid.Parse("c0000000-3333-0000-0000-000000000002");
    private static readonly Guid Finanzas = Guid.Parse("f0000000-3333-0000-0000-000000000001");
    private static readonly Guid PedroUsuario = Guid.Parse("e0000000-3333-0000-0000-000000000001");
    private static readonly Guid LuciaUsuario = Guid.Parse("e0000000-3333-0000-0000-000000000002");
    private const string CedulaPedro = "V-30000001";
    private const string CedulaLucia = "V-30000002";

    /// <summary>01/12/2026 09:00 UTC-4: una pausa de 3 meses aprobada hoy vence el 01/03/2027 (HU-27.2 E7).</summary>
    private readonly RelojMovil _reloj = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(-4)));

    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private Guid _pedroId;
    private Guid _becaPedro;
    private Guid _becaLuciaSuspendida;
    private Guid _becaJuanArte;
    private Guid _desembolsoDuranteLaPausa;
    private Guid _desembolsoTrasLaPausa;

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
            var luciaId = Guid.NewGuid();
            var juanId = Guid.NewGuid();

            db.ReferenciasPersonas.AddRange(
                new ReferenciaPersona(_pedroId, CedulaPedro, "Pedro Pérez"),
                new ReferenciaPersona(luciaId, CedulaLucia, "Lucía Gómez"),
                new ReferenciaPersona(juanId, "V-30000003", "Juan Ruiz"));
            db.ReferenciasProgramas.AddRange(
                new ReferenciaPrograma(Ingenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.Mensual,
                    montoPorPeriodo: 1200m, presupuestoAprobado: 50000m),
                new ReferenciaPrograma(Arte, "Becas Arte", Alcance.Parcial));

            // Duración máxima de pausa proyectada desde S2 (CondicionesPermanenciaConfiguradas.v1): 4 meses.
            db.ReferenciasPausaProgramas.AddRange(
                new ReferenciaPausaPrograma(Ingenieria, 4, _reloj.AhoraUtc),
                new ReferenciaPausaPrograma(Arte, 4, _reloj.AhoraUtc));

            var periodo = new CodigoPeriodo("2027-1");
            _desembolsoDuranteLaPausa = Guid.NewGuid();
            _desembolsoTrasLaPausa = Guid.NewGuid();
            var becaPedro = new Beca(
                Guid.NewGuid(), _pedroId, Ingenieria, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo, ModalidadPago.Mensual,
                [new TramoBeca(Guid.NewGuid(), periodo, new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
                desembolsos:
                [
                    new Desembolso(_desembolsoDuranteLaPausa, periodo, new DateOnly(2027, 1, 15), new Dinero(300m, "USD"),
                        DestinatarioDesembolso.Becario, EstadoDesembolso.Programado),
                    new Desembolso(_desembolsoTrasLaPausa, periodo, new DateOnly(2027, 3, 5), new Dinero(300m, "USD"),
                        DestinatarioDesembolso.Becario, EstadoDesembolso.Programado)
                ]);
            db.Becas.Add(becaPedro);
            _becaPedro = becaPedro.Id;
            _becaLuciaSuspendida = Sembrar(db, luciaId, Ingenieria, EstadoBeca.Suspendida,
                [new Suspension(Guid.NewGuid(), TipoSuspension.Suspension, new Justificacion("Incumplimiento académico"),
                    "Entregar el reporte", new DateOnly(2027, 1, 10), _reloj.AhoraUtc)]);
            _becaJuanArte = Sembrar(db, juanId, Arte, EstadoBeca.Activa);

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

    // ── HU-27.1 · Solicitud ─────────────────────────────────────────────────

    [Fact]
    public async Task HU27_1_E1_SolicitudValida()
    {
        var resp = await Solicitar(_becaPedro, "LICENCIA_MEDICA", 3);

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var cuerpo = await Json(resp);
        Assert.Equal("PENDIENTE", cuerpo.GetProperty("estado").GetString());
        Assert.Equal("Activa", cuerpo.GetProperty("estadoBeca").GetString());
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaPedro));

        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.ToListAsync());
        Assert.Equal(TipoDecision.PAUSA, registro.Tipo);
        Assert.Equal(PedroUsuario, registro.Actor.UsuarioId);

        // El coordinador ve la solicitud pendiente (HU-27.1 paso 6).
        var pendientes = await Json(await Enviar(HttpMethod.Get, "/api/v1/becas/pausas/pendientes", CoordinadorHeaders()));
        var pendiente = Assert.Single(pendientes.EnumerateArray());
        Assert.Equal(_becaPedro, pendiente.GetProperty("becaId").GetGuid());
        Assert.Equal("Pedro Pérez", pendiente.GetProperty("nombreBecario").GetString());
    }

    [Fact]
    public async Task HU27_1_E2_SuperaLaDuracionMaxima()
    {
        var resp = await Solicitar(_becaPedro, "LICENCIA_MEDICA", 6);

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "La pausa no puede superar la duración máxima del programa (4 meses).");
        await AssertSinDecisiones();
    }

    [Fact]
    public async Task HU27_1_E3_BecaNoActiva()
    {
        var resp = await Solicitar(_becaLuciaSuspendida, "RETIRO_TEMPORAL", 2, CedulaLucia, LuciaUsuario);

        await AssertProblema(resp, HttpStatusCode.Conflict, "Solo puedes pedir una pausa con una beca activa.");
        await AssertSinDecisiones();
    }

    [Fact]
    public async Task HU27_1_E7_DuracionExactamenteIgualALaMaxima()
    {
        var resp = await Solicitar(_becaPedro, "LICENCIA_MEDICA", 4);

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        Assert.Equal("PENDIENTE", (await Json(resp)).GetProperty("estado").GetString());
    }

    [Fact]
    public async Task HU27_1_E8_PausaSobreUnaBecaYaEnPausa()
    {
        await PausaAprobadaDePedro();

        var resp = await Solicitar(_becaPedro, "LICENCIA_MEDICA", 1);

        await AssertProblema(resp, HttpStatusCode.Conflict, "Solo puedes pedir una pausa con una beca activa.");
    }

    [Fact]
    public async Task HU27_1_E9_MotivoNoSeleccionado()
    {
        var resp = await Solicitar(_becaPedro, motivo: null, 3);

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Selecciona el motivo de la pausa.");
        await AssertSinDecisiones();
    }

    [Fact]
    public async Task Autorizacion_OtroBecarioIntentaSolicitarLaPausa()
    {
        var resp = await Solicitar(_becaPedro, "LICENCIA_MEDICA", 3, CedulaLucia, LuciaUsuario);

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        await AssertSinDecisiones();
        var consulta = await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/pausas", BecarioHeaders(CedulaLucia, LuciaUsuario));
        Assert.Equal(HttpStatusCode.NotFound, consulta.StatusCode);
    }

    // ── HU-27.1 · Resolución ────────────────────────────────────────────────

    [Fact]
    public async Task HU27_1_E4_PausaAprobada_YAvisoAlBecarioConElMotivo()
    {
        var solicitudId = await SolicitudDePedro();

        var resp = await Resolver(_becaPedro, solicitudId, "APROBAR", "Constancia médica recibida");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("Suspendida", (await Json(resp)).GetProperty("estado").GetString());

        await using var db = Db();
        var registros = await db.RegistrosDecision.ToListAsync();
        Assert.Equal(2, registros.Count);
        Assert.All(registros, r => Assert.Equal(TipoDecision.PAUSA, r.Tipo));
        Assert.Contains(registros, r => r.EstadoNuevo == "Suspendida" && r.Justificacion.Texto == "Constancia médica recibida");

        // Aviso al becario (HU-27.1 paso 9, R26): BecaSuspendida.v1 con tipo PAUSA y motivo "Pausa", solo de Pedro.
        var evento = await PayloadOutbox(db, "BecaSuspendida.v1");
        Assert.Equal("PAUSA", evento.GetProperty("tipoSuspension").GetString());
        Assert.Equal("Pausa", evento.GetProperty("motivo").GetString());
        Assert.Equal("2027-03-01", evento.GetProperty("fechaRevision").GetString());
        Assert.Equal(_pedroId, evento.GetProperty("postulanteId").GetGuid());

        var pausas = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/pausas", BecarioHeaders()));
        Assert.Equal("2027-03-01", pausas.GetProperty("pausaVigente").GetProperty("fechaVencimiento").GetString());
    }

    [Fact]
    public async Task HU27_1_E5_DesembolsosDetenidos_BecaNoConcluida()
    {
        await PausaAprobadaDePedro();

        var resp = await RegistrarPago(_desembolsoTrasLaPausa, "2027-03-05");

        await AssertProblema(resp, HttpStatusCode.Conflict, "La beca está suspendida. Sus desembolsos están en pausa.");
        Assert.NotEqual(EstadoBeca.Concluida, await EstadoDe(_becaPedro));
    }

    [Fact]
    public async Task HU27_1_E6_PausaRechazada()
    {
        var solicitudId = await SolicitudDePedro();

        var resp = await Resolver(_becaPedro, solicitudId, "RECHAZAR", "No presenta autorización de la universidad");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaPedro));
        await using var db = Db();
        Assert.Contains(await db.RegistrosDecision.ToListAsync(),
            r => r.Tipo == TipoDecision.PAUSA && r.Justificacion.Texto == "No presenta autorización de la universidad");
        Assert.Empty(await db.OutboxMessages.Where(m => m.EventType == "BecaSuspendida.v1").ToListAsync());
    }

    [Fact]
    public async Task HU27_1_E10_DecisionSinJustificacion()
    {
        var solicitudId = await SolicitudDePedro();

        var resp = await Resolver(_becaPedro, solicitudId, "APROBAR", justificacion: null);

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Justifica la decisión sobre la pausa.");
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaPedro));
    }

    [Fact]
    public async Task HU27_1_E11_LaBecaDejaDeEstarActivaMientrasLaSolicitudEstaPendiente()
    {
        var solicitudId = await SolicitudDePedro();
        var suspension = await Enviar(HttpMethod.Post, $"/api/v1/becas/{_becaPedro}/suspender", CoordinadorHeaders(),
            new { motivo = "Constancia de matrícula pendiente", accionRequerida = "Entregar la constancia", fechaRevision = "2027-01-10", indefinida = false });
        Assert.Equal(HttpStatusCode.OK, suspension.StatusCode);

        var resp = await Resolver(_becaPedro, solicitudId, "APROBAR", "Constancia médica recibida");

        await AssertProblema(resp, HttpStatusCode.Conflict, "La beca ya no está activa. No se puede aplicar la pausa.");
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaPedro));
        var detalle = await Json(await Enviar(HttpMethod.Get, $"/api/v1/becas/{_becaPedro}/suspension", CoordinadorHeaders()));
        Assert.Equal("SUSPENSION", detalle.GetProperty("tipo").GetString());
    }

    [Fact]
    public async Task Autorizacion_CoordinadorDeOtroPrograma()
    {
        var solicitudId = await SolicitudDePedro();

        var resp = await Resolver(_becaPedro, solicitudId, "APROBAR", "Constancia médica recibida", CoordinadorHeaders(CoordinadorArte, Arte));

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaPedro));
    }

    // ── HU-27.2 · Reactivación ──────────────────────────────────────────────

    [Fact]
    public async Task HU27_2_E1_ReactivacionTrasVerificar()
    {
        await PausaAprobadaDePedro();
        _reloj.Actual = new DateTimeOffset(2027, 2, 10, 9, 0, 0, TimeSpan.FromHours(-4));

        var resp = await Reactivar(_becaPedro, "FAVORABLE", "Reinscrito en 2027-1");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("Activa", (await Json(resp)).GetProperty("estado").GetString());
        await using var db = Db();
        Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.REACTIVACION).ToListAsync());
        Assert.Single(await db.OutboxMessages.Where(m => m.EventType == "BecaActivada.v1").ToListAsync());

        // Anexo B #12 sin responder: el desembolso del 15/01/2027, dentro de la pausa, sigue detenido.
        var desembolso = await db.Desembolsos.SingleAsync(d => d.Id == _desembolsoDuranteLaPausa);
        Assert.Equal(EstadoDesembolso.Aplazado, desembolso.Estado);
    }

    [Fact]
    public async Task HU27_2_E2_SinVerificacion()
    {
        await PausaAprobadaDePedro();

        var resp = await Reactivar(_becaPedro, verificacion: null, "Reinscrito en 2027-1");

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Debes verificar el estatus académico antes de reactivar.");
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaPedro));
    }

    [Fact]
    public async Task HU27_2_VerificacionSinJustificacion()
    {
        await PausaAprobadaDePedro();

        var resp = await Reactivar(_becaPedro, "FAVORABLE", justificacion: " ");

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Justifica la decisión sobre la pausa.");
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaPedro));
        await using var db = Db();
        Assert.Empty(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.REACTIVACION).ToListAsync());
    }

    [Fact]
    public async Task HU27_2_E3_VerificacionNoFavorable()
    {
        await PausaAprobadaDePedro();

        var resp = await Reactivar(_becaPedro, "NO_FAVORABLE", "Sin matrícula vigente");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaPedro));
        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.REACTIVACION).ToListAsync());
        Assert.Equal("Sin matrícula vigente", registro.Justificacion.Texto);
        Assert.Equal("Suspendida", registro.EstadoNuevo);
    }

    [Fact]
    public async Task HU27_2_E4_E5_ElFlujoDeReactivacionSoloOfreceBecasEnPausa()
    {
        await PausaAprobadaDePedro();

        var vigentes = await Json(await Enviar(HttpMethod.Get, "/api/v1/becas/pausas/vigentes", CoordinadorHeaders()));

        var unica = Assert.Single(vigentes.EnumerateArray());
        Assert.Equal(_becaPedro, unica.GetProperty("becaId").GetGuid());
        Assert.DoesNotContain(vigentes.EnumerateArray(), b => b.GetProperty("becaId").GetGuid() == _becaLuciaSuspendida);

        var luciaReactivar = await Reactivar(_becaLuciaSuspendida, "FAVORABLE", "Reinscrita");
        Assert.Equal(HttpStatusCode.Conflict, luciaReactivar.StatusCode);
    }

    [Fact]
    public async Task HU27_2_E6_DesembolsoPosteriorALaReactivacion()
    {
        await PausaAprobadaDePedro();
        _reloj.Actual = new DateTimeOffset(2027, 3, 1, 10, 0, 0, TimeSpan.FromHours(-4));
        Assert.Equal(HttpStatusCode.OK, (await Reactivar(_becaPedro, "FAVORABLE", "Reinscrito en 2027-1")).StatusCode);

        _reloj.Actual = new DateTimeOffset(2027, 3, 5, 9, 0, 0, TimeSpan.FromHours(-4));
        var resp = await RegistrarPago(_desembolsoTrasLaPausa, "2027-03-05");

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
    }

    [Fact]
    public async Task HU27_2_E8_AvisoAlCoordinadorAlLlegarLaFechaDeRevisionDeLaPausa()
    {
        await PausaAprobadaDePedro();
        _reloj.Actual = new DateTimeOffset(2027, 2, 28, 23, 0, 0, TimeSpan.FromHours(-4));
        Assert.Equal(new ResultadoVigilanciaPausas(0, 0), await EjecutarVigilancia());

        _reloj.Actual = new DateTimeOffset(2027, 3, 1, 0, 5, 0, TimeSpan.FromHours(-4));
        Assert.Equal(new ResultadoVigilanciaPausas(1, 0), await EjecutarVigilancia());
        Assert.Equal(new ResultadoVigilanciaPausas(0, 0), await EjecutarVigilancia());

        await using var db = Db();
        var aviso = await PayloadOutbox(db, "RevisionSuspensionAlcanzada.v1");
        Assert.Equal("PAUSA", aviso.GetProperty("tipoSuspension").GetString());
        Assert.Equal(Ingenieria, aviso.GetProperty("programaId").GetGuid());
        Assert.Equal("2027-03-01", aviso.GetProperty("fechaRevision").GetString());
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(_becaPedro));
    }

    [Fact]
    public async Task HU27_2_E7_PausaVencidaSinReactivar()
    {
        await PausaAprobadaDePedro();
        _reloj.Actual = new DateTimeOffset(2027, 3, 2, 0, 5, 0, TimeSpan.FromHours(-4));

        Assert.Equal(new ResultadoVigilanciaPausas(0, 1), await EjecutarVigilancia());

        Assert.Equal(EstadoBeca.Inactiva, await EstadoDe(_becaPedro));
        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.Where(r => r.Tipo == TipoDecision.INACTIVACION).ToListAsync());
        Assert.True(registro.Actor.EsSistema);
        Assert.Equal("Inactiva", registro.EstadoNuevo);
        var evento = await PayloadOutbox(db, "BecaInactivada.v1");
        Assert.Equal("PAUSA_VENCIDA", evento.GetProperty("motivo").GetString());

        var vigentes = await Json(await Enviar(HttpMethod.Get, "/api/v1/becas/pausas/vigentes", CoordinadorHeaders()));
        Assert.Empty(vigentes.EnumerateArray());

        // Sin ingresos: no se registran desembolsos de la beca Inactiva.
        var pago = await RegistrarPago(_desembolsoTrasLaPausa, "2027-03-05");
        Assert.Equal(HttpStatusCode.Conflict, pago.StatusCode);
    }

    [Fact]
    public async Task HU27_2_ElDiaDelVencimientoTodaviaAdmiteLaReactivacion()
    {
        await PausaAprobadaDePedro();
        _reloj.Actual = new DateTimeOffset(2027, 3, 1, 23, 0, 0, TimeSpan.FromHours(-4));
        Assert.Equal(HttpStatusCode.OK, (await Reactivar(_becaPedro, "FAVORABLE", "Reinscrito en 2027-1")).StatusCode);

        _reloj.Actual = new DateTimeOffset(2027, 3, 2, 0, 5, 0, TimeSpan.FromHours(-4));
        Assert.Equal(new ResultadoVigilanciaPausas(0, 0), await EjecutarVigilancia());

        Assert.Equal(EstadoBeca.Activa, await EstadoDe(_becaPedro));
    }

    // ── Auxiliares ──────────────────────────────────────────────────────────

    private async Task<Guid> SolicitudDePedro()
    {
        var resp = await Solicitar(_becaPedro, "LICENCIA_MEDICA", 3);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await Json(resp)).GetProperty("solicitudId").GetGuid();
    }

    private async Task PausaAprobadaDePedro()
    {
        var solicitudId = await SolicitudDePedro();
        var resp = await Resolver(_becaPedro, solicitudId, "APROBAR", "Constancia médica recibida");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    private Task<HttpResponseMessage> Solicitar(Guid becaId, string? motivo, int duracionMeses, string? cedula = null, Guid? usuario = null) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/pausas", BecarioHeaders(cedula, usuario),
            new { motivo, duracionMeses, explicacion = "Reposo médico" });

    private Task<HttpResponseMessage> Resolver(
        Guid becaId,
        Guid solicitudId,
        string decision,
        string? justificacion,
        Dictionary<string, string>? headers = null) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/pausas/{solicitudId}/resolver", headers ?? CoordinadorHeaders(),
            new { decision, justificacion });

    private Task<HttpResponseMessage> Reactivar(Guid becaId, string? verificacion, string? justificacion) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/reactivar-tras-pausa", CoordinadorHeaders(),
            new { verificacion, justificacion });

    private Task<HttpResponseMessage> RegistrarPago(Guid desembolsoId, string fecha) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{_becaPedro}/desembolsos/{desembolsoId}/pagos",
            new Dictionary<string, string>
            {
                ["X-Actor-Usuario-Id"] = Finanzas.ToString(),
                ["X-Actor-Rol"] = "FINANZAS",
                ["X-Actor-Nombre"] = "Laura Finanzas"
            },
            new { fecha, monto = 300m, moneda = "USD", metodo = "transferencia", destinatario = "becario" });

    private async Task<ResultadoVigilanciaPausas> EjecutarVigilancia()
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<VigilarPausasJob>().EjecutarAsync();
    }

    private static Guid Sembrar(BecaDbContext db, Guid personaId, Guid programaId, EstadoBeca estado, IEnumerable<Suspension>? suspensiones = null)
    {
        var beca = new Beca(
            Guid.NewGuid(), personaId, programaId, Guid.NewGuid(), estado, Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2027-1"), new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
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

    private static Dictionary<string, string> BecarioHeaders(string? cedula = null, Guid? usuario = null) => new()
    {
        ["X-Actor-Usuario-Id"] = (usuario ?? PedroUsuario).ToString(),
        ["X-Actor-Rol"] = "BECARIO",
        ["X-Actor-Cedula"] = cedula ?? CedulaPedro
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

    private async Task AssertSinDecisiones()
    {
        await using var db = Db();
        Assert.Empty(await db.RegistrosDecision.ToListAsync());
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

    private sealed class RelojMovil(DateTimeOffset inicial) : IRelojNegocio
    {
        public DateTimeOffset Actual { get; set; } = inicial;
        public DateTimeOffset AhoraUtc => Actual.ToUniversalTime();
        public DateTimeOffset AhoraCaracas => Actual.ToOffset(RelojSistemaCaracas.DesfaseCaracas);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }
}
