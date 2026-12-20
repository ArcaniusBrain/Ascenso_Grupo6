using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Ascenso.SharedKernel.ValueObjects;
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
/// Pruebas HTTP de GET /api/v1/desembolsos y GET /api/v1/becas/calendarios (mostrar-desembolsos-pagos D2;
/// HU-19.1 paso 1, HU-20.1 paso 1 y FA-7).
/// </summary>
public sealed class BandejaDesembolsosApiTests : IAsyncLifetime
{
    private static readonly Guid MariaId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid LuciaId = Guid.Parse("23232323-2222-2222-2222-222222222222");
    private static readonly Guid LuisId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid FinanzasId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid CarlaId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid ProgramaIngenieria = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid ProgramaSalud = Guid.Parse("67676767-6666-6666-6666-666666666666");
    private static readonly Guid ProgramaArte = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid UniversidadUcab = Guid.Parse("88888888-8888-8888-8888-888888888888");
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private SqliteConnection _conexion = null!;
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;
    private Guid _becaLuis;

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
                    new RelojFijoIntegracion(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(-4))));
            });
        });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        await db.Database.EnsureCreatedAsync();

        db.ReferenciasPersonas.AddRange(
            new ReferenciaPersona(MariaId, "V-20333444", "María Gómez"),
            new ReferenciaPersona(LuciaId, "V-20555666", "Lucía Torres"),
            new ReferenciaPersona(LuisId, "V-20111222", "Luis Pérez"));
        db.ReferenciasUniversidades.Add(new ReferenciaUniversidad(UniversidadUcab, "UCAB"));
        db.ReferenciasProgramas.AddRange(
            new ReferenciaPrograma(ProgramaIngenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.DirectoUniversidad, montoPorPeriodo: 1200m),
            new ReferenciaPrograma(ProgramaSalud, "Becas Salud", Alcance.Completo, ModalidadPago.Mensual, montoPorPeriodo: 750m),
            new ReferenciaPrograma(ProgramaArte, "Becas Arte", Alcance.Parcial, ModalidadPago.Mensual, montoPorPeriodo: 1800m));

        var periodo = new CodigoPeriodo("2026-2");
        db.Becas.AddRange(
            new Beca(
                Guid.NewGuid(), MariaId, ProgramaIngenieria, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo,
                ModalidadPago.DirectoUniversidad,
                [new TramoBeca(Guid.NewGuid(), periodo, new Dinero(1200m, "USD"), OrigenTramo.Oferta)],
                universidadId: UniversidadUcab,
                desembolsos:
                [
                    new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 12, 15), new Dinero(500m, "USD"),
                        DestinatarioDesembolso.Universidad, EstadoDesembolso.Programado)
                ]),
            new Beca(
                Guid.NewGuid(), LuciaId, ProgramaSalud, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Completo,
                ModalidadPago.Mensual,
                [new TramoBeca(Guid.NewGuid(), periodo, new Dinero(750m, "USD"), OrigenTramo.Oferta)],
                universidadId: UniversidadUcab,
                desembolsos:
                [
                    new Desembolso(Guid.NewGuid(), periodo, new DateOnly(2026, 12, 10), new Dinero(375m, "USD"),
                        DestinatarioDesembolso.Becario, EstadoDesembolso.Programado)
                ]));

        _becaLuis = Guid.NewGuid();
        db.Becas.Add(new Beca(
            _becaLuis, LuisId, ProgramaArte, Guid.NewGuid(), EstadoBeca.Activa, Alcance.Parcial,
            ModalidadPago.Mensual,
            [new TramoBeca(Guid.NewGuid(), periodo, new Dinero(1800m, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab));
        await db.SaveChangesAsync();

        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _conexion.DisposeAsync();
    }

    private static HttpRequestMessage CrearRequest(string url, Guid? usuarioId = null, string? rol = null, Guid? programa = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        if (usuarioId is { } uid)
        {
            req.Headers.Add("X-Actor-Usuario-Id", uid.ToString("D"));
        }

        if (!string.IsNullOrWhiteSpace(rol))
        {
            req.Headers.Add("X-Actor-Rol", rol);
        }

        if (programa is { } pid)
        {
            req.Headers.Add("X-Actor-Programas", pid.ToString("D"));
        }

        return req;
    }

    [Fact]
    public async Task DesembolsosDelMes_FinanzasVeAmbosProgramadosConBecarioProgramaFechaMontoYDestinatario()
    {
        var respuesta = await _client.SendAsync(CrearRequest(
            "/api/v1/desembolsos?desde=2026-12-01&hasta=2026-12-31&estado=Programado",
            FinanzasId,
            "FINANZAS"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var filas = await respuesta.Content.ReadFromJsonAsync<List<DesembolsoBandejaDto>>(JsonOpts);
        Assert.Equal(2, filas!.Count);

        Assert.Equal("Lucía Torres", filas[0].BecarioNombre);
        Assert.Equal("Becas Salud", filas[0].ProgramaNombre);
        Assert.Equal(new DateOnly(2026, 12, 10), filas[0].FechaPrevista);
        Assert.Equal(375m, filas[0].Monto);
        Assert.Equal("Lucía Torres", filas[0].DestinatarioNombre);
        Assert.Equal("Programado", filas[0].Estado);

        Assert.Equal("María Gómez", filas[1].BecarioNombre);
        Assert.Equal("Becas Ingeniería", filas[1].ProgramaNombre);
        Assert.Equal(500m, filas[1].Monto);
        Assert.Equal("UCAB", filas[1].DestinatarioNombre);

        // Finanzas con programas asignados solo ve los suyos.
        var acotada = await _client.SendAsync(CrearRequest(
            "/api/v1/desembolsos?desde=2026-12-01&hasta=2026-12-31",
            FinanzasId,
            "FINANZAS",
            ProgramaSalud));
        var filasAcotadas = await acotada.Content.ReadFromJsonAsync<List<DesembolsoBandejaDto>>(JsonOpts);
        Assert.Equal("Lucía Torres", Assert.Single(filasAcotadas!).BecarioNombre);
    }

    [Fact]
    public async Task BecaSinCalendario_FinanzasLaVeConCeroDeLoAprobado()
    {
        var respuesta = await _client.SendAsync(CrearRequest(
            "/api/v1/becas/calendarios?periodo=2026-2&soloIncompletos=true",
            FinanzasId,
            "FINANZAS"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var filas = await respuesta.Content.ReadFromJsonAsync<List<CalendarioBecaResumenDto>>(JsonOpts);
        var luis = Assert.Single(filas!, f => f.BecaId == _becaLuis);
        Assert.Equal("Luis Pérez", luis.BecarioNombre);
        Assert.Equal(0m, luis.TotalProgramado);
        Assert.Equal(1800m, luis.MontoAprobado);
    }

    [Fact]
    public async Task UnaCoordinadoraNoEncuentraLaBandeja_Recibe403SinDesembolsos()
    {
        var desembolsos = await _client.SendAsync(CrearRequest(
            "/api/v1/desembolsos?desde=2026-12-01&hasta=2026-12-31",
            CarlaId,
            "COORDINADOR",
            ProgramaSalud));
        var calendarios = await _client.SendAsync(CrearRequest(
            "/api/v1/becas/calendarios?periodo=2026-2",
            CarlaId,
            "COORDINADOR",
            ProgramaSalud));

        Assert.Equal(HttpStatusCode.Forbidden, desembolsos.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, calendarios.StatusCode);
        var problema = await desembolsos.Content.ReadFromJsonAsync<ProblemDetails>(JsonOpts);
        Assert.Equal(MensajesBeca.AccesoDenegadoCalendario, problema!.Detail);
        Assert.DoesNotContain("Lucía", await desembolsos.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SinActorOConRangoInvalido_Retorna401Y400()
    {
        var sinActor = await _client.SendAsync(CrearRequest("/api/v1/desembolsos?desde=2026-12-01&hasta=2026-12-31"));
        Assert.Equal(HttpStatusCode.Unauthorized, sinActor.StatusCode);

        var sinRango = await _client.SendAsync(CrearRequest("/api/v1/desembolsos", FinanzasId, "FINANZAS"));
        Assert.Equal(HttpStatusCode.BadRequest, sinRango.StatusCode);

        var sinPeriodo = await _client.SendAsync(CrearRequest("/api/v1/becas/calendarios", FinanzasId, "FINANZAS"));
        Assert.Equal(HttpStatusCode.BadRequest, sinPeriodo.StatusCode);
    }
}
