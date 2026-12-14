using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Messaging.Outbox;
using Ascenso.S4.Becas.Application.CasosDeUso.Desembolsos;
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
/// Pruebas HTTP E2E para GET y PUT /api/v1/becas/{becaId}/calendario-desembolsos (RF-19, HU-19.1).
/// </summary>
public sealed class CalendarioDesembolsosApiTests : IAsyncLifetime
{
    private static readonly Guid LuisId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MariaId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid FinanzasId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid CoordinadorId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid ProgramaArte = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid ProgramaIngenieria = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid ProgramaSinConfig = Guid.Parse("77777777-7777-7777-7777-777777777777");
    private static readonly Guid UniversidadUcab = Guid.Parse("88888888-8888-8888-8888-888888888888");

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly RelojFijoIntegracion _reloj = new(new DateTimeOffset(2026, 9, 15, 10, 0, 0, TimeSpan.FromHours(-4)));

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
                services.AddDbContext<BecaDbContext>((sp, options) =>
                {
                    options.UseSqlite(_conexion);
                    options.AddInterceptors(sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>());
                });
                services.RemoveAll<IRelojNegocio>();
                services.AddSingleton<IRelojNegocio>(_reloj);
            });
        });

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
            await db.Database.EnsureCreatedAsync();

            db.ReferenciasPersonas.AddRange(
                new ReferenciaPersona(LuisId, "V-20111222", "Luis Pérez"),
                new ReferenciaPersona(MariaId, "V-20333444", "María Gómez"));
            db.ReferenciasUniversidades.Add(new ReferenciaUniversidad(UniversidadUcab, "UCAB"));
            db.ReferenciasProgramas.AddRange(
                new ReferenciaPrograma(ProgramaArte, "Becas Arte", Alcance.Parcial, ModalidadPago.Mensual, montoPorPeriodo: 1800m),
                new ReferenciaPrograma(ProgramaIngenieria, "Becas Ingeniería", Alcance.Completo, ModalidadPago.DirectoUniversidad, montoPorPeriodo: 1200m),
                new ReferenciaPrograma(ProgramaSinConfig, "Becas Nuevas", Alcance.Parcial, modalidad: null, montoPorPeriodo: null));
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

    private async Task<Guid> SembrarBecaAsync(
        Guid postulanteId,
        Guid programaId,
        EstadoBeca estado = EstadoBeca.Activa,
        ModalidadPago modalidad = ModalidadPago.Mensual,
        decimal montoAprobado = 1800m,
        string periodo = "2026-2")
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecaDbContext>();
        var beca = new Beca(
            Guid.NewGuid(),
            postulanteId,
            programaId,
            Guid.NewGuid(),
            estado,
            Alcance.Completo,
            modalidad,
            [new TramoBeca(Guid.NewGuid(), new CodigoPeriodo(periodo), new Dinero(montoAprobado, "USD"), OrigenTramo.Oferta)],
            universidadId: UniversidadUcab);

        db.Becas.Add(beca);
        await db.SaveChangesAsync();
        return beca.Id;
    }

    private static HttpRequestMessage CrearRequest(
        HttpMethod method,
        string url,
        Guid? usuarioId = null,
        string? rol = null,
        Guid? programaAsignado = null,
        string? cedula = null,
        object? body = null,
        string? ifMatch = null)
    {
        var req = new HttpRequestMessage(method, url);
        if (usuarioId is { } uid)
        {
            req.Headers.Add("X-Actor-Usuario-Id", uid.ToString("D"));
        }

        if (!string.IsNullOrWhiteSpace(rol))
        {
            req.Headers.Add("X-Actor-Rol", rol);
        }

        if (programaAsignado is { } pid)
        {
            req.Headers.Add("X-Actor-Programas", pid.ToString("D"));
        }

        if (!string.IsNullOrWhiteSpace(cedula))
        {
            req.Headers.Add("X-Actor-Cedula", cedula);
        }

        if (!string.IsNullOrWhiteSpace(ifMatch))
        {
            req.Headers.Add("If-Match", ifMatch);
        }

        if (body is not null)
        {
            req.Content = JsonContent.Create(body);
        }

        return req;
    }

    [Fact]
    public async Task SinActorOBecaInexistente_Retorna401Y404()
    {
        var becaId = await SembrarBecaAsync(LuisId, ProgramaArte);

        var sinActorGet = await _client.SendAsync(CrearRequest(HttpMethod.Get, $"/api/v1/becas/{becaId}/calendario-desembolsos"));
        var sinActorPut = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaId}/calendario-desembolsos",
            body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-10-01", monto = 300m } } }));

        Assert.Equal(HttpStatusCode.Unauthorized, sinActorGet.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, sinActorPut.StatusCode);

        var notFound = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{Guid.NewGuid()}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS"));
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
    }

    [Fact]
    public async Task Autorizacion_Retorna403ParaBecarioAjenoCoordinadorYFinanzasFueraDePrograma()
    {
        var becaMaria = await SembrarBecaAsync(MariaId, ProgramaIngenieria, modalidad: ModalidadPago.DirectoUniversidad, montoAprobado: 1200m);

        // E9: Luis no puede ver el calendario de María.
        var luisConsultaMaria = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            LuisId,
            "BECARIO",
            cedula: "V-20111222"));
        Assert.Equal(HttpStatusCode.Forbidden, luisConsultaMaria.StatusCode);

        // Coordinador asignado no puede editar (solo consultar).
        var coordConsulta = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            CoordinadorId,
            "COORDINADOR",
            ProgramaIngenieria));
        Assert.Equal(HttpStatusCode.OK, coordConsulta.StatusCode);

        var coordEdita = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            CoordinadorId,
            "COORDINADOR",
            ProgramaIngenieria,
            body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-10-01", monto = 1200m } } }));
        Assert.Equal(HttpStatusCode.Forbidden, coordEdita.StatusCode);

        // Finanzas con X-Actor-Programas distinto al de la beca -> 403.
        var finanzasOtroPrograma = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS",
            ProgramaArte,
            body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-10-01", monto = 1200m } } }));
        Assert.Equal(HttpStatusCode.Forbidden, finanzasOtroPrograma.StatusCode);
    }

    [Fact]
    public async Task FlujoCompleto_MensualDirectoUniversidadYEdicionConIfMatch()
    {
        // E1 y E4: Mensual al becario + consulta del titular.
        var becaLuis = await SembrarBecaAsync(LuisId, ProgramaArte, EstadoBeca.Activa, ModalidadPago.Mensual, 1800m);
        var cuotasMensuales = Enumerable.Range(1, 6)
            .Select(i => new { fechaPrevista = new DateOnly(2026, 6 + i, 5), monto = 300m })
            .ToArray();

        var putLuis = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaLuis}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS",
            body: new { codigoPeriodo = "2026-2", versionEsperada = 0, desembolsos = cuotasMensuales }));
        Assert.Equal(HttpStatusCode.OK, putLuis.StatusCode);
        Assert.Equal("\"1\"", putLuis.Headers.ETag?.Tag);

        var dtoLuis = await putLuis.Content.ReadFromJsonAsync<CalendarioDesembolsosDto>(JsonOpts);
        Assert.Equal(6, dtoLuis!.Desembolsos.Count);
        Assert.All(dtoLuis.Desembolsos, d =>
        {
            Assert.Equal("Becario", d.Destinatario);
            Assert.Equal("Luis Pérez", d.DestinatarioNombre);
        });

        var getLuisTitular = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{becaLuis}/calendario-desembolsos",
            LuisId,
            "BECARIO",
            cedula: "V-20111222"));
        Assert.Equal(HttpStatusCode.OK, getLuisTitular.StatusCode);
        Assert.Equal("\"1\"", getLuisTitular.Headers.ETag?.Tag);

        // E2: Pago directo a universidad muestra "UCAB" como destinataria.
        var becaMaria = await SembrarBecaAsync(MariaId, ProgramaIngenieria, EstadoBeca.Activa, ModalidadPago.DirectoUniversidad, 1200m);
        var putMaria = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS",
            ifMatch: "\"0\"",
            body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-09-25", monto = 1200m } } }));
        Assert.Equal(HttpStatusCode.OK, putMaria.StatusCode);
        var dtoMaria = await putMaria.Content.ReadFromJsonAsync<CalendarioDesembolsosDto>(JsonOpts);
        var pagoUcab = Assert.Single(dtoMaria!.Desembolsos);
        Assert.Equal("Universidad", pagoUcab.Destinatario);
        Assert.Equal("UCAB", pagoUcab.DestinatarioNombre);

        // E12: edición con If-Match desactualizado ("0") devuelve 409 Conflict.
        var conflicto = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS",
            ifMatch: "\"0\"",
            body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-10-15", monto = 1200m } } }));
        Assert.Equal(HttpStatusCode.Conflict, conflicto.StatusCode);
    }

    [Fact]
    public async Task EstadosNoActivosYReglas422_RetornanProblemDetailsEsperadosYConservanCalendario()
    {
        // E3, E7, E8, E11, E13 -> 409 Conflict
        foreach (var (estado, codigoEsperado) in new[]
        {
            (EstadoBeca.Otorgada, "BECA_NO_ACTIVA"),
            (EstadoBeca.Suspendida, "BECA_SUSPENDIDA"),
            (EstadoBeca.Revocada, "BECA_REVOCADA"),
            (EstadoBeca.Concluida, "BECA_CONCLUIDA"),
            (EstadoBeca.Inactiva, "BECA_INACTIVA")
        })
        {
            var id = await SembrarBecaAsync(MariaId, ProgramaIngenieria, estado, ModalidadPago.DirectoUniversidad, 1200m);
            var resp = await _client.SendAsync(CrearRequest(
                HttpMethod.Put,
                $"/api/v1/becas/{id}/calendario-desembolsos",
                FinanzasId,
                "FINANZAS",
                body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-10-01", monto = 600m } } }));
            Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
            var prob = await resp.Content.ReadFromJsonAsync<ProblemDetails>(JsonOpts);
            Assert.Equal(codigoEsperado, prob!.Extensions["code"]?.ToString());
        }

        // E10 -> 422 PROGRAMA_SIN_MONTO_NI_MODALIDAD
        var becaSinConfig = await SembrarBecaAsync(MariaId, ProgramaSinConfig, EstadoBeca.Activa, ModalidadPago.PorPeriodo, 1200m);
        var respSinConfig = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaSinConfig}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS",
            body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-10-01", monto = 600m } } }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, respSinConfig.StatusCode);
        var probSinConfig = await respSinConfig.Content.ReadFromJsonAsync<ProblemDetails>(JsonOpts);
        Assert.Equal("El programa no tiene monto ni modalidad de pago definidos.", probSinConfig!.Detail);

        // E5 y E6 -> 422 CALENDARIO_SUPERA_APROBADO conservando el calendario previo (1200).
        var becaMaria = await SembrarBecaAsync(MariaId, ProgramaIngenieria, EstadoBeca.Activa, ModalidadPago.DirectoUniversidad, 1200m);
        var exceso = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS",
            body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-10-01", monto = 1500m } } }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, exceso.StatusCode);
        var probExceso = await exceso.Content.ReadFromJsonAsync<ProblemDetails>(JsonOpts);
        Assert.Equal("El total programado para 2026-2 (1.500) supera lo aprobado en la oferta (1.200).", probExceso!.Detail);

        // Guardar 1200 válidos, luego intentar editar con 1300 -> 422 y BD conserva 1200.
        var ok1200 = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS",
            body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-10-01", monto = 1200m } } }));
        Assert.Equal(HttpStatusCode.OK, ok1200.StatusCode);

        var edicionExceso = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS",
            body: new
            {
                codigoPeriodo = "2026-2",
                desembolsos = new[]
                {
                    new { fechaPrevista = "2026-10-01", monto = 1200m },
                    new { fechaPrevista = "2026-11-01", monto = 100m }
                }
            }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, edicionExceso.StatusCode);

        var consultaPosterior = await _client.SendAsync(CrearRequest(
            HttpMethod.Get,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS"));
        var dtoPosterior = await consultaPosterior.Content.ReadFromJsonAsync<CalendarioDesembolsosDto>(JsonOpts);
        Assert.Equal(1200m, Assert.Single(dtoPosterior!.Desembolsos).Monto);

        // Monto 0 -> 422 DESEMBOLSO_MONTO_INVALIDO
        var montoCero = await _client.SendAsync(CrearRequest(
            HttpMethod.Put,
            $"/api/v1/becas/{becaMaria}/calendario-desembolsos",
            FinanzasId,
            "FINANZAS",
            body: new { codigoPeriodo = "2026-2", desembolsos = new[] { new { fechaPrevista = "2026-10-01", monto = 0m } } }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, montoCero.StatusCode);
    }
}
