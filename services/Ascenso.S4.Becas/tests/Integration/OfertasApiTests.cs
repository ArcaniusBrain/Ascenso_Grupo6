using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S4.Becas.Application.Ofertas;
using Ascenso.S4.Becas.Domain.Becas;
using Ascenso.S4.Becas.Domain.Ofertas;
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

    private readonly RelojControlado _reloj = new(new DateTimeOffset(2026, 10, 14, 15, 0, 0, TimeSpan.FromHours(-4)));
    private readonly EstadoPostulacionConfigurable _estadoPostulacion = new();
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
                services.RemoveAll<IConsultaEstadoPostulacion>();
                services.AddSingleton<IConsultaEstadoPostulacion>(_estadoPostulacion);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.ReferenciasProgramas.AddRange(
                new ReferenciaPrograma(Ingenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.Mensual),
                new ReferenciaPrograma(Salud, "Becas Salud", Alcance.Completo, ModalidadPago.PorPeriodo),
                new ReferenciaPrograma(Arte, "Becas Arte", Alcance.Parcial, ModalidadPago.DirectoUniversidad));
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

    private async Task<HttpResponseMessage> PostAsync(string ruta, object body, Guid? usuarioId, string? rol)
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

        return await _client.SendAsync(req);
    }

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
    }

    [Fact]
    public async Task Aceptar_SinCompromiso_Retorna200YActivaBecaAutomaticamente()
    {
        var oferta = await SembrarOfertaAsync(Luis, Salud, exigeCompromiso: false);

        var resp = await PostAsync($"/api/v1/ofertas/{oferta.Id}/aceptar", new { operationId = Guid.NewGuid() }, Luis, "POSTULANTE");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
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
}
