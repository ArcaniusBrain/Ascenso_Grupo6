using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Api.Controllers;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>
/// Pruebas HTTP de <c>GET /api/v1/becas/{becaId}</c> (HU-17.2, HU-18.1, HU-21.1; design §5 y §14 de
/// preparar-base-frontend-becas) por rol, y de la cabecera <c>X-Actor-Nombre</c> codificada (design §13).
/// </summary>
public sealed class ResumenBecaApiTests : IAsyncLifetime
{
    private static readonly Guid MariaId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid PedroId = Guid.Parse("23232323-2323-2323-2323-232323232323");
    private static readonly Guid ProgramaIngenieria = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid UniversidadNorte = Guid.Parse("88888888-8888-8888-8888-888888888888");
    private const string CedulaMaria = "V-20333444";

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private Guid _becaMaria;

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
                services.AddDbContext<BecaDbContext>((sp, options) =>
                {
                    options.UseSqlite(_conexion);
                    options.AddInterceptors(sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>());
                });
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(
                    new RelojFijoIntegracion(new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.FromHours(-4))));
            });
        });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        await db.Database.EnsureCreatedAsync();

        db.ReferenciasPersonas.AddRange(
            new ReferenciaPersona(MariaId, CedulaMaria, "María Gómez"),
            new ReferenciaPersona(PedroId, "V-20111222", "Pedro Ruiz"));
        db.ReferenciasProgramas.Add(new ReferenciaPrograma(
            ProgramaIngenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.Mensual, montoPorPeriodo: 1200m));

        var ahora = new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.FromHours(-4));
        var finanzasId = Guid.NewGuid();
        var beca = new Beca(
            Guid.NewGuid(),
            MariaId,
            ProgramaIngenieria,
            Guid.NewGuid(),
            EstadoBeca.Activa,
            Alcance.Completo,
            ModalidadPago.Mensual,
            [
                new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-1"), new Dinero(1000m, "USD"), OrigenTramo.Oferta),
                new TramoBeca(Guid.NewGuid(), new CodigoPeriodo("2026-2"), new Dinero(1200m, "USD"), OrigenTramo.Renovacion)
            ],
            universidadId: UniversidadNorte,
            desembolsos:
            [
                new Desembolso(
                    Guid.NewGuid(),
                    new CodigoPeriodo("2026-2"),
                    new DateOnly(2026, 9, 1),
                    new Dinero(400m, "USD"),
                    DestinatarioDesembolso.Becario,
                    EstadoDesembolso.Pagado,
                    [
                        new Pago(Guid.NewGuid(), new DateOnly(2026, 9, 1), new Dinero(400m, "USD"), "transferencia",
                            DestinatarioDesembolso.Becario, finanzasId, "Laura Finanzas", ahora, EstadoPago.Confirmado,
                            finanzasId, "Laura Finanzas", ahora)
                    ]),
                new Desembolso(
                    Guid.NewGuid(),
                    new CodigoPeriodo("2026-2"),
                    new DateOnly(2026, 10, 1),
                    new Dinero(400m, "USD"),
                    DestinatarioDesembolso.Becario)
            ]);

        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        _becaMaria = beca.Id;

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    private Task<HttpResponseMessage> ConsultarAsync(
        Guid becaId,
        string? rol,
        string? cedula = null,
        Guid? programa = null,
        bool conActor = true)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/becas/{becaId}");
        if (conActor)
        {
            req.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString("D"));
        }

        if (rol is not null)
        {
            req.Headers.Add("X-Actor-Rol", rol);
        }

        if (cedula is not null)
        {
            req.Headers.Add("X-Actor-Cedula", cedula);
        }

        if (programa is { } id)
        {
            req.Headers.Add("X-Actor-Programas", id.ToString("D"));
        }

        return _client.SendAsync(req);
    }

    [Fact]
    public async Task HU17_2_Titular_Recibe_El_Resumen_Con_Los_Nombres_Json_Del_Contrato()
    {
        var resp = await ConsultarAsync(_becaMaria, "BECARIO", CedulaMaria);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        using var json = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        var raiz = json.RootElement;
        Assert.Equal(_becaMaria, raiz.GetProperty("becaId").GetGuid());
        Assert.Equal(ProgramaIngenieria, raiz.GetProperty("programaId").GetGuid());
        Assert.Equal("Becas Ingeniería", raiz.GetProperty("nombrePrograma").GetString());
        Assert.Equal(UniversidadNorte, raiz.GetProperty("universidadId").GetGuid());
        Assert.Equal(MariaId, raiz.GetProperty("postulanteId").GetGuid());
        Assert.Equal("María Gómez", raiz.GetProperty("nombreTitular").GetString());
        Assert.Equal("2026-2", raiz.GetProperty("codigoPeriodo").GetString());
        Assert.Equal(
            ["2026-1", "2026-2"],
            raiz.GetProperty("periodos").EnumerateArray().Select(p => p.GetString() ?? string.Empty).ToArray());
        Assert.Equal("Activa", raiz.GetProperty("estado").GetString());
        Assert.Equal(2200m, raiz.GetProperty("montoAprobado").GetDecimal());
        Assert.Equal(400m, raiz.GetProperty("montoRecibido").GetDecimal());
        Assert.Equal("USD", raiz.GetProperty("moneda").GetString());
    }

    [Theory]
    [InlineData("POSTULANTE")]
    [InlineData("DIRECCION")]
    [InlineData("FINANZAS")]
    [InlineData("COORDINADOR")]
    public async Task Design5_Y_14_Roles_Autorizados_Reciben_200(string rol)
    {
        var resp = rol switch
        {
            "POSTULANTE" => await ConsultarAsync(_becaMaria, rol, CedulaMaria),
            "COORDINADOR" => await ConsultarAsync(_becaMaria, rol, programa: ProgramaIngenieria),
            _ => await ConsultarAsync(_becaMaria, rol)
        };

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    [Fact]
    public async Task HU17_2_Becario_Ajeno_Y_Coordinador_De_Otro_Programa_Reciben_El_Mismo_404_Que_Una_Beca_Inexistente()
    {
        var inexistente = await ConsultarAsync(Guid.NewGuid(), "DIRECCION");
        var pedro = await ConsultarAsync(_becaMaria, "BECARIO", "V-20111222");
        var coordinadorOtro = await ConsultarAsync(_becaMaria, "COORDINADOR", programa: Guid.NewGuid());
        var evaluador = await ConsultarAsync(_becaMaria, "EVALUADOR", CedulaMaria);

        var detalleInexistente = (await inexistente.Content.ReadFromJsonAsync<ProblemDetails>(JsonOpts))!.Detail;
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("La beca no existe.", detalleInexistente);

        foreach (var resp in new[] { pedro, coordinadorOtro, evaluador })
        {
            Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
            Assert.Equal(detalleInexistente, (await resp.Content.ReadFromJsonAsync<ProblemDetails>(JsonOpts))!.Detail);
        }
    }

    [Fact]
    public async Task Sin_Actor_Recibe_401()
    {
        var resp = await ConsultarAsync(_becaMaria, rol: null, conActor: false);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
    }

    [Theory]
    [InlineData("Jos%C3%A9%20P%C3%A9rez", "José Pérez")]
    [InlineData("Laura Finanzas", "Laura Finanzas")]
    [InlineData("100%", "100%")]
    public void Design13_ActorHttpHelper_Decodifica_El_Nombre_Del_Autor(string cabecera, string esperado)
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers["X-Actor-Usuario-Id"] = Guid.NewGuid().ToString("D");
        contexto.Request.Headers["X-Actor-Rol"] = "FINANZAS";
        contexto.Request.Headers["X-Actor-Nombre"] = cabecera;

        var actor = ActorHttpHelper.Resolver(contexto.Request, new ClaimsPrincipal(new ClaimsIdentity()));

        Assert.Equal(esperado, actor!.Nombre);
    }
}
