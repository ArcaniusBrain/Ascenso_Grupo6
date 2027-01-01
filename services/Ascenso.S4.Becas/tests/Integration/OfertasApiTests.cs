using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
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
/// Pruebas HTTP de extremo a extremo para POST /api/v1/ofertas/{ofertaId}/aceptar y /rechazar (RF-16).
/// </summary>
public sealed class OfertasApiTests : IAsyncLifetime
{
    private static readonly Guid Maria = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid Pedro = Guid.Parse("aaaaaaaa-2222-2222-2222-222222222222");
    private static readonly Guid Luis = Guid.Parse("aaaaaaaa-3333-3333-3333-333333333333");
    private static readonly Guid Coordinador = Guid.Parse("c0000000-1111-1111-1111-111111111111");
    private static readonly Guid Ingenieria = Guid.Parse("bbbbbbbb-1111-1111-1111-111111111111");
    private static readonly Guid Salud = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid Arte = Guid.Parse("bbbbbbbb-3333-3333-3333-333333333333");
    private static readonly Guid Universidad = Guid.Parse("dddddddd-1111-1111-1111-111111111111");

    private const string ClaveInternaS4Prueba = "clave-interna-s4-pruebas-integracion-minimo-32-bytes";
    private readonly RelojControlado _reloj = new(new DateTimeOffset(2026, 10, 14, 15, 0, 0, TimeSpan.FromHours(-4)));
    private readonly EstadoPostulacionConfigurable _estadoPostulacion = new();
    private readonly ReservasS2Configurables _reservasS2 = new();
    private readonly AlmacenamientoConfigurable _almacenamiento = new();
    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private sealed class RelojControlado(DateTimeOffset ahora) : IRelojNegocio
    {
        public DateTimeOffset AhoraUtc { get; set; } = ahora;
        public DateTimeOffset AhoraCaracas => RelojSistemaCaracas.ConvertirACaracas(AhoraUtc);
        public DateOnly HoyCaracas => DateOnly.FromDateTime(AhoraCaracas.DateTime);
    }

    private sealed class EstadoPostulacionConfigurable : IConsultaEstadoPostulacion
    {
        public HashSet<Guid> PostulacionesRetiradas { get; } = [];

        public Task<bool> EstaEnEvaluacionAsync(Guid postulacionId, CancellationToken ct = default) =>
            Task.FromResult(!PostulacionesRetiradas.Contains(postulacionId));
    }

    private sealed class ReservasS2Configurables : IClienteReservasS2
    {
        public List<(Guid ReservaId, string Motivo)> Liberaciones { get; } = [];
        public Func<Guid, ResultadoReservaS2>? AlReservar { get; set; }

        public Task<ResultadoReservaS2> ReservarOfertaAsync(
            Guid programaId,
            Guid postulacionId,
            Guid cicloId,
            Guid operationId,
            string? codigoPeriodo,
            CancellationToken ct = default)
        {
            if (AlReservar is not null)
            {
                return Task.FromResult(AlReservar(programaId));
            }

            return Task.FromResult(new ResultadoReservaS2(Guid.NewGuid(), "RESERVADA", 9600m, 8, "USD"));
        }

        public Task<ResultadoReservaS2> ReservarRenovacionAsync(
            Guid programaId,
            Guid becaId,
            string codigoPeriodo,
            decimal monto,
            string moneda,
            Guid operationId,
            CancellationToken ct = default) =>
            throw new NotSupportedException("Las pruebas de ofertas no reservan renovaciones.");

        public Task<ResultadoReservaS2> LiberarReservaAsync(
            Guid reservaId,
            Guid operationId,
            string motivo,
            CancellationToken ct = default)
        {
            Liberaciones.Add((reservaId, motivo));
            return Task.FromResult(new ResultadoReservaS2(reservaId, "LIBERADA", 0m, 8, "USD"));
        }
    }

    private sealed class AlmacenamientoConfigurable : IAlmacenamientoArchivos
    {
        public bool SimularFallo { get; set; }

        public Task<ReferenciaArchivo> GuardarCartaOfertaAsync(SolicitudCartaOferta solicitud, CancellationToken ct = default)
        {
            if (SimularFallo)
            {
                throw new InvalidOperationException("Firebase Storage inaccesible");
            }

            return Task.FromResult(new ReferenciaArchivo($"ofertas/{solicitud.ProgramaId:D}/{solicitud.OfertaId:D}/carta.pdf"));
        }
    }

    public async Task InitializeAsync()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        await _conexion.OpenAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Hangfire:Habilitado", "false");
            builder.UseSetting("SeguridadInterna:SigningKey", ClaveInternaS4Prueba);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<BecaDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<BecaDbContext>>();
                services.AddDbContext<BecaDbContext>(options => options.UseSqlite(_conexion));
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(_reloj);
                services.RemoveAll<IConsultaEstadoPostulacion>();
                services.AddSingleton<IConsultaEstadoPostulacion>(_estadoPostulacion);
                services.RemoveAll<IClienteReservasS2>();
                services.AddSingleton<IClienteReservasS2>(_reservasS2);
                services.RemoveAll<IAlmacenamientoArchivos>();
                services.AddSingleton<IAlmacenamientoArchivos>(_almacenamiento);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.ReferenciasProgramas.AddRange(
                new ReferenciaPrograma(
                    Ingenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.Mensual,
                    exigeCompromiso: true, tieneCondicionesPermanencia: true, promedioMinimo: "15.0", horasServicio: 20, reportesExigidos: "Notas semestrales"),
                new ReferenciaPrograma(
                    Salud, "Becas Salud", Alcance.Completo, ModalidadPago.PorPeriodo,
                    exigeCompromiso: false, tieneCondicionesPermanencia: true, promedioMinimo: "14.0", horasServicio: 0, reportesExigidos: "Notas"),
                new ReferenciaPrograma(
                    Arte, "Becas Arte", Alcance.Parcial, ModalidadPago.DirectoUniversidad,
                    exigeCompromiso: false, tieneCondicionesPermanencia: false));
            db.CostosMatriculaVigentes.Add(
                new ReferenciaCostoMatricula(Universidad, "2026-2", 2000m, "USD", _reloj.AhoraUtc));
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

    private async Task<Oferta> SembrarOfertaAsync(
        Guid postulanteId,
        Guid programaId,
        decimal monto = 1200m,
        bool exigeCompromiso = true,
        DateOnly? fechaLimite = null)
    {
        var oferta = new Oferta(
            Guid.NewGuid(),
            Guid.NewGuid(),
            postulanteId,
            programaId,
            Universidad,
            Guid.NewGuid(),
            Guid.NewGuid(),
            new CodigoPeriodo("2026-2"),
            new Dinero(monto, "USD"),
            4,
            exigeCompromiso,
            new CondicionesPermanencia(15.0m, 20, "Notas semestrales"),
            new FechaLimite(fechaLimite ?? new DateOnly(2026, 10, 15)),
            "firebase://ofertas/carta.pdf");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        db.Ofertas.Add(oferta);
        await db.SaveChangesAsync();
        return oferta;
    }

    private async Task<HttpResponseMessage> PostAsync(
        string ruta,
        object body,
        Guid? usuarioId,
        string? rol,
        string? programas = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, ruta)
        {
            Content = JsonContent.Create(body)
        };
        if (usuarioId.HasValue)
        {
            req.Headers.Add("X-Actor-Usuario-Id", usuarioId.Value.ToString());
        }
        if (rol is not null)
        {
            req.Headers.Add("X-Actor-Rol", rol);
        }
        if (programas is not null)
        {
            req.Headers.Add("X-Actor-Programas", programas);
        }

        return await _client.SendAsync(req);
    }

    private async Task<HttpResponseMessage> GetAsync(
        string ruta,
        Guid? usuarioId,
        string? rol,
        string? programas = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, ruta);
        if (usuarioId.HasValue)
        {
            req.Headers.Add("X-Actor-Usuario-Id", usuarioId.Value.ToString());
        }
        if (rol is not null)
        {
            req.Headers.Add("X-Actor-Rol", rol);
        }
        if (programas is not null)
        {
            req.Headers.Add("X-Actor-Programas", programas);
        }

        return await _client.SendAsync(req);
    }

    private async Task<Guid> SembrarSeleccionAsync(Guid postulanteId, Guid programaId, string estado = "EnEvaluacion")
    {
        var postulacionId = Guid.NewGuid();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        db.PostulacionesSeleccionadas.Add(new ReferenciaPostulacionSeleccionada(
            postulacionId, postulanteId, programaId, Universidad, Guid.NewGuid(), "2026-2", estado));
        await db.SaveChangesAsync();
        return postulacionId;
    }

    private string CrearJwtPrueba(Dictionary<string, object> claims, string? claveFirma = null)
    {
        claims.TryAdd("exp", _reloj.AhoraUtc.AddMinutes(10).ToUnixTimeSeconds());
        var header = Base64Url(Encoding.UTF8.GetBytes("{\"alg\":\"HS256\",\"typ\":\"JWT\"}"));
        var payload = Base64Url(JsonSerializer.SerializeToUtf8Bytes(claims));
        var contenido = $"{header}.{payload}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(claveFirma ?? ClaveInternaS4Prueba));
        var firma = Base64Url(hmac.ComputeHash(Encoding.UTF8.GetBytes(contenido)));
        return $"{contenido}.{firma}";
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [Fact]
    public async Task Aceptar_SinAutenticacion_Retorna401()
    {
        var oferta = await SembrarOfertaAsync(Maria, Ingenieria);

        var resp = await PostAsync($"/api/v1/ofertas/{oferta.Id}/aceptar", new { operationId = Guid.NewGuid() }, null, null);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Fact]
    public async Task Aceptar_ConCompromisoYActorTitular_Retorna200YCreaBecaOtorgada()
    {
        var oferta = await SembrarOfertaAsync(Maria, Ingenieria, exigeCompromiso: true);
        var opId = Guid.NewGuid();

        var resp = await PostAsync($"/api/v1/ofertas/{oferta.Id}/aceptar", new { operationId = opId }, Maria, "POSTULANTE");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(oferta.Id, json.GetProperty("id").GetGuid());
        Assert.Equal("Aceptada", json.GetProperty("estado").GetString());
        Assert.Equal(opId, json.GetProperty("correlationId").GetGuid());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        var beca = await db.Becas.FirstAsync(b => b.OfertaId == oferta.Id);
        Assert.Equal(EstadoBeca.Otorgada, beca.Estado);

        // HU-16.1 Escenario 1 (OfertaAceptadaRespuesta): la beca Otorgada y el siguiente paso.
        Assert.Equal(beca.Id, json.GetProperty("becaId").GetGuid());
        Assert.Equal("Otorgada", json.GetProperty("estadoBeca").GetString());
        Assert.Equal("Firmar compromiso", json.GetProperty("siguientePaso").GetString());

        // HU-16.1 Escenario 7: el reintento de la misma aceptación devuelve la misma beca y el mismo siguiente paso.
        var reintento = await PostAsync($"/api/v1/ofertas/{oferta.Id}/aceptar", new { operationId = opId }, Maria, "POSTULANTE");
        Assert.Equal(HttpStatusCode.OK, reintento.StatusCode);
        var jsonReintento = await reintento.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(beca.Id, jsonReintento.GetProperty("becaId").GetGuid());
        Assert.Equal("Firmar compromiso", jsonReintento.GetProperty("siguientePaso").GetString());
        Assert.Equal(1, await db.Becas.CountAsync(b => b.OfertaId == oferta.Id));
    }

    [Fact]
    public async Task Aceptar_SinCompromiso_Retorna200YActivaBecaAutomaticamente()
    {
        var oferta = await SembrarOfertaAsync(Luis, Salud, exigeCompromiso: false);

        var resp = await PostAsync($"/api/v1/ofertas/{oferta.Id}/aceptar", new { operationId = Guid.NewGuid() }, Luis, "POSTULANTE");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        // HU-16.1 Escenario 2: la beca queda Activa y no hay paso de firma.
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Activa", json.GetProperty("estadoBeca").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("siguientePaso").ValueKind);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        var beca = await db.Becas.FirstAsync(b => b.OfertaId == oferta.Id);
        Assert.Equal(EstadoBeca.Activa, beca.Estado);
        Assert.Contains(await db.OutboxMessages.ToListAsync(), m => m.EventType == "BecaActivada.v1");
    }

    [Fact]
    public async Task Aceptar_OtroUsuarioOCoordinador_Retorna403()
    {
        var oferta = await SembrarOfertaAsync(Maria, Ingenieria);

        var respOtro = await PostAsync($"/api/v1/ofertas/{oferta.Id}/aceptar", new { operationId = Guid.NewGuid() }, Pedro, "POSTULANTE");
        var respCoord = await PostAsync($"/api/v1/ofertas/{oferta.Id}/aceptar", new { operationId = Guid.NewGuid() }, Coordinador, "COORDINADOR");

        Assert.Equal(HttpStatusCode.Forbidden, respOtro.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, respCoord.StatusCode);
    }

    [Fact]
    public async Task Aceptar_DobleBeneficioCompletoYTopeMatricula_Retorna409ProblemDetails()
    {
        var ofertaCompleta1 = await SembrarOfertaAsync(Maria, Salud, monto: 1000m);
        var ofertaCompleta2 = await SembrarOfertaAsync(Maria, Ingenieria, monto: 1000m);
        var ofertaParcial = await SembrarOfertaAsync(Maria, Arte, monto: 1100m);

        Assert.Equal(
            HttpStatusCode.OK,
            (await PostAsync($"/api/v1/ofertas/{ofertaCompleta1.Id}/aceptar", new { operationId = Guid.NewGuid() }, Maria, "POSTULANTE")).StatusCode);

        var respCompleto = await PostAsync($"/api/v1/ofertas/{ofertaCompleta2.Id}/aceptar", new { operationId = Guid.NewGuid() }, Maria, "POSTULANTE");
        Assert.Equal(HttpStatusCode.Conflict, respCompleto.StatusCode);
        var problemCompleto = await respCompleto.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DOBLE_BENEFICIO_PROGRAMA_COMPLETO", problemCompleto.GetProperty("code").GetString());

        var respTope = await PostAsync($"/api/v1/ofertas/{ofertaParcial.Id}/aceptar", new { operationId = Guid.NewGuid() }, Maria, "POSTULANTE");
        Assert.Equal(HttpStatusCode.Conflict, respTope.StatusCode);
        var problemTope = await respTope.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DOBLE_BENEFICIO_TOPE_MATRICULA", problemTope.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Aceptar_PostulacionRetirada_Retorna409ConMensajeLiteral()
    {
        var oferta = await SembrarOfertaAsync(Maria, Ingenieria);
        _estadoPostulacion.PostulacionesRetiradas.Add(oferta.PostulacionId);

        var resp = await PostAsync($"/api/v1/ofertas/{oferta.Id}/aceptar", new { operationId = Guid.NewGuid() }, Maria, "POSTULANTE");

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Esta oferta ya no está disponible.", json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Aceptar_ExpiradaDespuesDe2359Utc4_Retorna422ConMensajeLiteral()
    {
        var oferta = await SembrarOfertaAsync(Maria, Ingenieria, fechaLimite: new DateOnly(2026, 10, 15));
        _reloj.AhoraUtc = new DateTimeOffset(2026, 10, 16, 0, 1, 0, TimeSpan.FromHours(-4));

        var resp = await PostAsync($"/api/v1/ofertas/{oferta.Id}/aceptar", new { operationId = Guid.NewGuid() }, Maria, "POSTULANTE");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
        var json = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Esta oferta expiró el 15/10/2026. No se puede aceptar.", json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Rechazar_FlujoCompleto_Y_Repetido_Y_SobreAceptada()
    {
        var ofertaRechazar = await SembrarOfertaAsync(Maria, Ingenieria);
        var respOk = await PostAsync($"/api/v1/ofertas/{ofertaRechazar.Id}/rechazar", new { justificacion = "Opté por otro programa" }, Maria, "POSTULANTE");
        Assert.Equal(HttpStatusCode.OK, respOk.StatusCode);

        var respRepetida = await PostAsync($"/api/v1/ofertas/{ofertaRechazar.Id}/rechazar", new { justificacion = "Rechazo repetido" }, Maria, "POSTULANTE");
        Assert.Equal(HttpStatusCode.Conflict, respRepetida.StatusCode);

        var ofertaAceptada = await SembrarOfertaAsync(Luis, Salud);
        Assert.Equal(
            HttpStatusCode.OK,
            (await PostAsync($"/api/v1/ofertas/{ofertaAceptada.Id}/aceptar", new { operationId = Guid.NewGuid() }, Luis, "POSTULANTE")).StatusCode);

        var respSobreAceptada = await PostAsync($"/api/v1/ofertas/{ofertaAceptada.Id}/rechazar", new { justificacion = "Intento rechazar luego" }, Luis, "POSTULANTE");
        Assert.Equal(HttpStatusCode.Conflict, respSobreAceptada.StatusCode);
        var json = await respSobreAceptada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Esta oferta ya fue aceptada.", json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task EmitirYConsultarOferta_FlujoCompletoYValidacionesHttp()
    {
        var postulacionId = await SembrarSeleccionAsync(Maria, Ingenieria);
        var reservaId = Guid.NewGuid();
        _reservasS2.AlReservar = _ => new ResultadoReservaS2(reservaId, "RESERVADA", 9600m, 8, "USD");

        // Coordinador de otro programa recibe 403 con literal.
        var respOtroCoord = await PostAsync(
            "/api/v1/ofertas",
            new { postulacionId, fechaLimite = "2026-10-15", operationId = Guid.NewGuid() },
            Coordinador, "COORDINADOR", Salud.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, respOtroCoord.StatusCode);

        // Emisión exitosa 201 Created sin OTP.
        var respOk = await PostAsync(
            "/api/v1/ofertas",
            new { postulacionId, fechaLimite = "2026-10-15", operationId = Guid.NewGuid() },
            Coordinador, "COORDINADOR", Ingenieria.ToString());
        Assert.Equal(HttpStatusCode.Created, respOk.StatusCode);
        var creada = await respOk.Content.ReadFromJsonAsync<JsonElement>();
        var ofertaId = creada.GetProperty("ofertaId").GetGuid();
        Assert.Equal(reservaId, creada.GetProperty("reservaId").GetGuid());
        Assert.Equal("PENDIENTE", creada.GetProperty("estado").GetString());

        // Duplicada pendiente retorna 409.
        var respDuplicada = await PostAsync(
            "/api/v1/ofertas",
            new { postulacionId, fechaLimite = "2026-10-16", operationId = Guid.NewGuid() },
            Coordinador, "COORDINADOR", Ingenieria.ToString());
        Assert.Equal(HttpStatusCode.Conflict, respDuplicada.StatusCode);

        // Consulta GET vigente por titular (200) y bloqueada a tercero (403).
        var respGetTitular = await GetAsync($"/api/v1/ofertas/{ofertaId}", Maria, "POSTULANTE");
        Assert.Equal(HttpStatusCode.OK, respGetTitular.StatusCode);
        var detalleVigente = await respGetTitular.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(detalleVigente.GetProperty("estaExpirada").GetBoolean());
        Assert.True(detalleVigente.GetProperty("puedeResponder").GetBoolean());
        Assert.Equal("Becas Ingeniería", detalleVigente.GetProperty("nombrePrograma").GetString());

        var respGetTercero = await GetAsync($"/api/v1/ofertas/{ofertaId}", Pedro, "POSTULANTE");
        Assert.Equal(HttpStatusCode.Forbidden, respGetTercero.StatusCode);

        // Consulta el 16/10/2026 refleja expiración literal sin opciones de respuesta.
        _reloj.AhoraUtc = new DateTimeOffset(2026, 10, 16, 8, 0, 0, TimeSpan.FromHours(-4));
        var respGetExpirada = await GetAsync($"/api/v1/ofertas/{ofertaId}", Maria, "POSTULANTE");
        Assert.Equal(HttpStatusCode.OK, respGetExpirada.StatusCode);
        var detalleExpirada = await respGetExpirada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(detalleExpirada.GetProperty("estaExpirada").GetBoolean());
        Assert.False(detalleExpirada.GetProperty("puedeResponder").GetBoolean());
        Assert.Equal("Esta oferta expiró el 15/10/2026.", detalleExpirada.GetProperty("mensajeEstado").GetString());
    }

    [Fact]
    public async Task MisOfertas_TitularVeLasSuyasYOtroRolRecibe403()
    {
        var oferta = await SembrarOfertaAsync(Maria, Ingenieria);
        await SembrarOfertaAsync(Pedro, Salud);

        var resp = await GetAsync("/api/v1/ofertas/mias", Maria, "POSTULANTE");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var lista = await resp.Content.ReadFromJsonAsync<JsonElement>();
        var fila = Assert.Single(lista.EnumerateArray());
        Assert.Equal(oferta.Id, fila.GetProperty("ofertaId").GetGuid());
        Assert.Equal("Becas Ingeniería", fila.GetProperty("nombrePrograma").GetString());
        Assert.Equal("2026-2", fila.GetProperty("codigoPeriodo").GetString());
        Assert.Equal("2026-10-15", fila.GetProperty("fechaLimite").GetString());
        Assert.Equal("Pendiente", fila.GetProperty("estado").GetString());
        Assert.True(fila.GetProperty("puedeResponder").GetBoolean());

        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync("/api/v1/ofertas/mias", Coordinador, "COORDINADOR", Ingenieria.ToString())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await GetAsync("/api/v1/ofertas/mias", null, null)).StatusCode);
    }

    [Fact]
    public async Task Candidatas_CoordinadorDelProgramaVeLaSituacionYOtroRecibe403ConLiteral()
    {
        var postulacionId = await SembrarSeleccionAsync(Maria, Ingenieria);
        var emitida = await PostAsync(
            "/api/v1/ofertas",
            new { postulacionId, fechaLimite = "2026-10-15", operationId = Guid.NewGuid() },
            Coordinador, "COORDINADOR", Ingenieria.ToString());
        Assert.Equal(HttpStatusCode.Created, emitida.StatusCode);
        var otraPostulacion = await SembrarSeleccionAsync(Pedro, Ingenieria);

        var resp = await GetAsync($"/api/v1/ofertas/candidatas?programaId={Ingenieria}", Coordinador, "COORDINADOR", Ingenieria.ToString());

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var filas = (await resp.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
        Assert.Equal(2, filas.Count);
        var maria = filas.Single(f => f.GetProperty("postulacionId").GetGuid() == postulacionId);
        Assert.Equal("Pendiente", maria.GetProperty("oferta").GetProperty("estado").GetString());
        Assert.Equal("2026-10-15", maria.GetProperty("oferta").GetProperty("fechaLimite").GetString());
        Assert.False(maria.GetProperty("puedeGenerarOferta").GetBoolean());
        var pedro = filas.Single(f => f.GetProperty("postulacionId").GetGuid() == otraPostulacion);
        Assert.Equal(JsonValueKind.Null, pedro.GetProperty("oferta").ValueKind);
        Assert.True(pedro.GetProperty("puedeGenerarOferta").GetBoolean());

        var respOtro = await GetAsync($"/api/v1/ofertas/candidatas?programaId={Ingenieria}", Coordinador, "COORDINADOR", Salud.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, respOtro.StatusCode);
        var problema = await respOtro.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("No tienes permiso para gestionar este programa.", problema.GetProperty("detail").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await GetAsync($"/api/v1/ofertas/candidatas?programaId={Ingenieria}", Maria, "POSTULANTE")).StatusCode);
    }

    [Fact]
    public async Task Emitir_FalloAlmacenamientoCompensaReservaEnS2YProgramaSinCondiciones422()
    {
        var postulacionArte = await SembrarSeleccionAsync(Pedro, Arte);
        var resp422 = await PostAsync(
            "/api/v1/ofertas",
            new { postulacionId = postulacionArte, fechaLimite = "2026-10-15", operationId = Guid.NewGuid() },
            Coordinador, "COORDINADOR", Arte.ToString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp422.StatusCode);

        var postulacionIng = await SembrarSeleccionAsync(Luis, Ingenieria);
        var reservaCompensar = Guid.NewGuid();
        _reservasS2.AlReservar = _ => new ResultadoReservaS2(reservaCompensar, "RESERVADA", 9600m, 8, "USD");
        _almacenamiento.SimularFallo = true;

        var resp503 = await PostAsync(
            "/api/v1/ofertas",
            new { postulacionId = postulacionIng, fechaLimite = "2026-10-15", operationId = Guid.NewGuid() },
            Coordinador, "COORDINADOR", Ingenieria.ToString());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resp503.StatusCode);
        Assert.Contains((reservaCompensar, "COMPENSACION"), _reservasS2.Liberaciones);
    }

    [Fact]
    public async Task ConciliacionInternaReserva_ValidaScopeInternoYRetornaEstadoVinculo()
    {
        var oferta = await SembrarOfertaAsync(Maria, Ingenieria);

        // 1) Sin credencial -> 401.
        var resp401 = await _client.GetAsync($"/internal/v1/reservas/{oferta.ReservaId}/vinculo");
        Assert.Equal(HttpStatusCode.Unauthorized, resp401.StatusCode);

        // 1b) Firma inválida -> 401.
        using (var reqFirmaMala = new HttpRequestMessage(HttpMethod.Get, $"/internal/v1/reservas/{oferta.ReservaId}/vinculo"))
        {
            reqFirmaMala.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CrearJwtPrueba(
                    new Dictionary<string, object> { ["sub"] = "ascenso-s2-catalogofondos", ["scope"] = "ofertas.consultar-vinculo" },
                    claveFirma: "clave-incorrecta-distinta-a-la-configurada"));
            Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(reqFirmaMala)).StatusCode);
        }

        // 2) Token de usuario final -> 403.
        using (var reqUser = new HttpRequestMessage(HttpMethod.Get, $"/internal/v1/reservas/{oferta.ReservaId}/vinculo"))
        {
            reqUser.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CrearJwtPrueba(new Dictionary<string, object>
                {
                    ["sub"] = Maria.ToString(),
                    ["role"] = "POSTULANTE",
                    ["scope"] = "ofertas.consultar-vinculo"
                }));
            var respUser = await _client.SendAsync(reqUser);
            Assert.Equal(HttpStatusCode.Forbidden, respUser.StatusCode);
        }

        // 3) Token de servicio con scope exacto -> 200 con vínculo real (ADR-26).
        using (var reqSvc = new HttpRequestMessage(HttpMethod.Get, $"/internal/v1/reservas/{oferta.ReservaId}/vinculo"))
        {
            reqSvc.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                CrearJwtPrueba(new Dictionary<string, object>
                {
                    ["sub"] = "ascenso-s2-catalogofondos",
                    ["scope"] = "ofertas.consultar-vinculo"
                }));
            var respSvc = await _client.SendAsync(reqSvc);
            Assert.Equal(HttpStatusCode.OK, respSvc.StatusCode);
            var dto = await respSvc.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(dto.GetProperty("existeVinculo").GetBoolean());
            Assert.Equal("OFERTA", dto.GetProperty("tipoVinculo").GetString());
            Assert.Equal(oferta.Id, dto.GetProperty("recursoId").GetGuid());
        }
    }
}
