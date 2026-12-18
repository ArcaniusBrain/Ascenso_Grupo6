using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Seguridad;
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
/// Pruebas de punta a punta de HU-25.2 sobre la API de S4 (SQLite, reloj fijo, doble del validador de S1, Hangfire
/// desactivado). Cada prueba nombra el escenario de specs/becas/spec.md que verifica.
/// </summary>
public sealed class ConsecuenciasPermanenciaApiTests : IAsyncLifetime
{
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-0000-0000-0000-000000000001");
    private static readonly DateTimeOffset Ahora = new(2026, 12, 17, 9, 0, 0, TimeSpan.FromHours(-4));
    private const string CodigoCorrecto = "482913";
    private const string CodigoVencido = "111111";

    private readonly ValidadorOtpDeS1Simulado _otp = new();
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
                services.AddSingleton<IRelojNegocio>(new RelojFijoIntegracion(Ahora));
                services.RemoveAll<IValidadorOtp>();
                services.AddSingleton<IValidadorOtp>(_otp);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.PoliticasConsecuencias.Add(new ReferenciaPoliticaConsecuencias(
                Ingenieria, ["LLAMADO_ATENCION", "SUSPENSION", "REVOCACION"], Ahora.AddDays(-30)));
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
    public async Task HU25_2_E1_LlamadoDeAtencion_LaBecaSigueActiva()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Activa, "Entrega del reporte académico");

        var resp = await Aplicar(becaId, evaluacionId, "LLAMADO_ATENCION", "Entregar el reporte a tiempo el próximo periodo");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var cuerpo = await Json(resp);
        Assert.Equal("Activa", cuerpo.GetProperty("estado").GetString());
        Assert.Equal("LLAMADO_ATENCION", cuerpo.GetProperty("consecuencia").GetString());
        Assert.Equal(becaId, cuerpo.GetProperty("becaId").GetGuid());
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(becaId));
        Assert.Empty(_otp.Llamadas);

        await using var db = Db();
        var registro = Assert.Single(await db.RegistrosDecision.ToListAsync());
        Assert.Equal(TipoDecision.CONSECUENCIA_APLICADA, registro.Tipo);
        Assert.Equal(Coordinador, registro.Actor.UsuarioId);
        Assert.Contains("ConsecuenciaPermanenciaAplicada.v1", await db.OutboxMessages.Select(m => m.EventType).ToListAsync());
    }

    [Fact]
    public async Task HU25_2_E2_Suspension_LaBecaQuedaSuspendidaConMotivoYFechaDeRevision()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Activa);

        var resp = await Aplicar(becaId, evaluacionId, "SUSPENSION", fechaRevision: new DateOnly(2027, 3, 15));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal("Suspendida", (await Json(resp)).GetProperty("estado").GetString());

        var suspension = await Get($"/api/v1/becas/{becaId}/suspension");
        Assert.Equal(HttpStatusCode.OK, suspension.StatusCode);
        var detalle = await Json(suspension);
        Assert.Equal("Promedio por debajo del mínimo del programa", detalle.GetProperty("motivo").GetString());
        Assert.Equal("Presentar plan de recuperación académica", detalle.GetProperty("accionRequerida").GetString());
        Assert.Equal("2027-03-15", detalle.GetProperty("fechaRevision").GetString());

        await using var db = Db();
        Assert.Equal(TipoDecision.CONSECUENCIA_APLICADA, Assert.Single(await db.RegistrosDecision.ToListAsync()).Tipo);
        Assert.Contains("BecaSuspendida.v1", await db.OutboxMessages.Select(m => m.EventType).ToListAsync());
    }

    [Fact]
    public async Task HU25_2_E3_SinSiguientePaso_NoSeAplica()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Activa);

        var resp = await Aplicar(becaId, evaluacionId, "SUSPENSION", siguientePaso: "", fechaRevision: new DateOnly(2027, 3, 15));

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "Indica el siguiente paso para el becario.");
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(becaId));
    }

    [Fact]
    public async Task HU25_2_E7_RevocacionConCodigoIncorrecto_LaBecaSigueSuspendida()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Suspendida);

        var resp = await Aplicar(becaId, evaluacionId, "REVOCACION", codigo: "000000");

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "El código no es válido. Solicita uno nuevo.");
        Assert.Equal(EstadoBeca.Suspendida, await EstadoDe(becaId));
        Assert.Equal(TipoOperacionSensible.APLICAR_CONSECUENCIA_REVOCATORIA, Assert.Single(_otp.Llamadas).Operacion);
    }

    [Fact]
    public async Task HU25_2_E8_RevocacionRetiradaDeLaPolitica_YaNoSeOfreceNiSeAcepta()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Activa);

        var antes = await Json(await Get($"/api/v1/becas/{becaId}/consecuencias/opciones?evaluacionCumplimientoId={evaluacionId}"));
        Assert.Contains("REVOCACION", Opciones(antes));

        await using (var db = Db())
        {
            var politica = await db.PoliticasConsecuencias.SingleAsync(p => p.ProgramaId == Ingenieria);
            politica.Actualizar(["LLAMADO_ATENCION", "SUSPENSION"], Ahora);
            await db.SaveChangesAsync();
        }

        var despues = await Json(await Get($"/api/v1/becas/{becaId}/consecuencias/opciones?evaluacionCumplimientoId={evaluacionId}"));
        Assert.Equal(["LLAMADO_ATENCION", "SUSPENSION"], Opciones(despues));
        Assert.Equal(["Promedio mínimo 14"], despues.GetProperty("condicionesIncumplidas").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("2026-2", despues.GetProperty("codigoPeriodo").GetString());

        var validar = await Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/consecuencias/validar", new
        {
            evaluacionCumplimientoId = evaluacionId,
            consecuencia = "REVOCACION",
            siguientePaso = "Postular de nuevo",
            justificacion = "Incumplimiento de permanencia"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, validar.StatusCode);
        Assert.Equal("CONSECUENCIA_NO_CONTEMPLADA", (await Json(validar)).GetProperty("code").GetString());

        var resp = await Aplicar(becaId, evaluacionId, "REVOCACION");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
        Assert.Empty(_otp.Llamadas);
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(becaId));
    }

    [Fact]
    public async Task HU25_2_E10_BecaRevocadaPorOtroMotivo_LaSuspensionNoSeAplica()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Revocada);

        var resp = await Aplicar(becaId, evaluacionId, "SUSPENSION", fechaRevision: new DateOnly(2027, 3, 15));

        await AssertProblema(resp, HttpStatusCode.Conflict, MensajesBeca.SoloBecaActivaSeSuspende);
        Assert.Equal(EstadoBeca.Revocada, await EstadoDe(becaId));
    }

    [Fact]
    public async Task HU25_2_E11_RevocacionDirectaDeUnaBecaActiva()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Activa);

        var validar = await Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/consecuencias/validar", new
        {
            evaluacionCumplimientoId = evaluacionId,
            consecuencia = "REVOCACION",
            siguientePaso = "Postular de nuevo en el próximo ciclo",
            justificacion = "Incumplimiento de las condiciones de permanencia"
        });
        Assert.Equal(HttpStatusCode.NoContent, validar.StatusCode);
        Assert.Empty(_otp.Llamadas);

        var resp = await Aplicar(becaId, evaluacionId, "REVOCACION", "Postular de nuevo en el próximo ciclo");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal(EstadoBeca.Revocada, await EstadoDe(becaId));
        Assert.Equal(TipoOperacionSensible.APLICAR_CONSECUENCIA_REVOCATORIA, Assert.Single(_otp.Llamadas).Operacion);

        await using var db = Db();
        var eventos = await db.OutboxMessages.Select(m => m.EventType).ToListAsync();
        Assert.Contains("BecaRevocada.v1", eventos);
        Assert.Contains("ConsecuenciaPermanenciaAplicada.v1", eventos);
    }

    [Fact]
    public async Task HU25_2_E12_RevocacionConCodigoVencido_LaBecaSigueActiva()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Activa);

        var resp = await Aplicar(becaId, evaluacionId, "REVOCACION", codigo: CodigoVencido);

        await AssertProblema(resp, HttpStatusCode.UnprocessableEntity, "El código no es válido. Solicita uno nuevo.");
        Assert.Equal(EstadoBeca.Activa, await EstadoDe(becaId));
        await using var db = Db();
        Assert.Empty(await db.RegistrosDecision.ToListAsync());
    }

    [Fact]
    public async Task HU25_2_Pendientes_ListaElCasoHastaQueSeAplicaLaConsecuencia()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Activa);

        var antes = await Json(await Get("/api/v1/becas/consecuencias/pendientes"));
        Assert.Equal(evaluacionId, Assert.Single(antes.EnumerateArray()).GetProperty("evaluacionCumplimientoId").GetGuid());

        Assert.Equal(HttpStatusCode.OK, (await Aplicar(becaId, evaluacionId, "LLAMADO_ATENCION")).StatusCode);

        var despues = await Json(await Get($"/api/v1/becas/consecuencias/pendientes?programaId={Ingenieria}"));
        Assert.Empty(despues.EnumerateArray());

        var repetida = await Aplicar(becaId, evaluacionId, "SUSPENSION", fechaRevision: new DateOnly(2027, 3, 15));
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
    }

    [Fact]
    public async Task HU25_2_CoordinadorDeOtroPrograma_RecibeAccesoDenegado()
    {
        var (becaId, evaluacionId) = await SembrarCasoAsync(EstadoBeca.Activa);

        using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/becas/{becaId}/consecuencias");
        solicitud.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString());
        solicitud.Headers.Add("X-Actor-Rol", "COORDINADOR");
        solicitud.Headers.Add("X-Actor-Programas", Guid.NewGuid().ToString());
        solicitud.Content = JsonContent.Create(Cuerpo(evaluacionId, "LLAMADO_ATENCION", "Paso", null, CodigoCorrecto, Guid.NewGuid()));

        var resp = await _client.SendAsync(solicitud);

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
    }

    // ── Utilidades ───────────────────────────────────────────────────────────

    private async Task<(Guid BecaId, Guid EvaluacionId)> SembrarCasoAsync(EstadoBeca estado, string condicion = "Promedio mínimo 14")
    {
        await using var db = Db();
        var suspendida = estado == EstadoBeca.Suspendida;
        var beca = new Beca(
            Guid.NewGuid(), Guid.NewGuid(), Ingenieria, Guid.NewGuid(), suspendida ? EstadoBeca.Activa : estado,
            Alcance.Completo, ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(2000m, "USD"), OrigenTramo.Oferta)]);

        if (suspendida)
        {
            // Suspensión vigente real (HU-21.1), para que la revocación la cierre como en HU-22.1.
            beca.Suspender("Constancia pendiente", "Entregar la constancia", new DateOnly(2027, 1, 15), false, Ahora);
            beca.LimpiarEventos();
        }

        var evaluacionId = Guid.NewGuid();
        db.Becas.Add(beca);
        db.CasosIncumplimiento.Add(new CasoIncumplimientoLocal(
            evaluacionId, Guid.NewGuid(), beca.Id, "2026-2", [condicion], Ahora.AddDays(-1)));
        await db.SaveChangesAsync();
        return (beca.Id, evaluacionId);
    }

    private static object Cuerpo(Guid evaluacionId, string consecuencia, string? siguientePaso, DateOnly? fechaRevision, string codigo, Guid operationId) => new
    {
        evaluacionCumplimientoId = evaluacionId,
        consecuencia,
        siguientePaso,
        justificacion = "Promedio por debajo del mínimo del programa",
        fechaRevision,
        otp = new { challengeId = Guid.NewGuid(), codigo },
        operationId
    };

    private Task<HttpResponseMessage> Aplicar(
        Guid becaId,
        Guid evaluacionId,
        string consecuencia,
        string? siguientePaso = "Presentar plan de recuperación académica",
        DateOnly? fechaRevision = null,
        string codigo = CodigoCorrecto) =>
        Enviar(HttpMethod.Post, $"/api/v1/becas/{becaId}/consecuencias",
            Cuerpo(evaluacionId, consecuencia, siguientePaso, fechaRevision, codigo, Guid.NewGuid()));

    private static List<string?> Opciones(JsonElement opciones) =>
        opciones.GetProperty("consecuenciasDisponibles").EnumerateArray().Select(e => e.GetString()).ToList();

    private Task<HttpResponseMessage> Get(string url) => Enviar(HttpMethod.Get, url, null);

    private async Task<HttpResponseMessage> Enviar(HttpMethod metodo, string url, object? cuerpo)
    {
        using var solicitud = new HttpRequestMessage(metodo, url);
        solicitud.Headers.Add("X-Actor-Usuario-Id", Coordinador.ToString());
        solicitud.Headers.Add("X-Actor-Rol", "COORDINADOR");
        solicitud.Headers.Add("X-Actor-Programas", Ingenieria.ToString());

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
    /// Simula S1: acepta <see cref="CodigoCorrecto"/>; un código incorrecto o vencido (enviado hace más de 15 minutos)
    /// no es válido, como en HU-22.1.
    /// </summary>
    private sealed class ValidadorOtpDeS1Simulado : IValidadorOtp
    {
        public List<(Guid UsuarioId, TipoOperacionSensible Operacion, Guid RecursoId)> Llamadas { get; } = [];

        public Task ValidarYConsumirAsync(Guid usuarioId, TipoOperacionSensible operacion, Guid recursoId, Guid challengeId, string codigo, Guid operationId, CancellationToken ct = default)
        {
            Llamadas.Add((usuarioId, operacion, recursoId));
            return codigo == CodigoCorrecto ? Task.CompletedTask : throw ErroresOtp.Invalido();
        }
    }
}
