using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S2.CatalogoFondos.IntegrationTests;

/// <summary>
/// Pruebas de integración HTTP para la plantilla de rúbrica de evaluación por programa en S2
/// (<c>GET/PUT /api/v1/programas/{programaId}/rubrica</c>, RF-07 · HU-07.1 E1–E8).
/// </summary>
public sealed class RubricaProgramaApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task HU07_1_Escenarios1A8_ConfigurarConsultarYVersionarRubrica()
    {
        await using var factory = new RubricaApiFactory();
        using var client = factory.CreateClient();

        // Abrir periodo y crear programa de prueba
        Assert.Equal(
            HttpStatusCode.Created,
            (await client.SendAsync(CrearSolicitud(HttpMethod.Post, "/api/v1/periodos", "DIRECCION", body: new AbrirPeriodoRequest("2026-2")))).StatusCode);

        var rProg = await client.SendAsync(CrearSolicitud(
            HttpMethod.Post,
            "/api/v1/programas",
            "DIRECCION",
            body: new CrearProgramaRequest("Becas Ingeniería", "2026-2", 20, 8, 2000m, "USD", ModalidadPago.DIRECTO_UNIVERSIDAD, AlcancePrograma.COMPLETO)));
        Assert.Equal(HttpStatusCode.Created, rProg.StatusCode);
        var programa = await rProg.Content.ReadFromJsonAsync<ProgramaResumenDto>(JsonOptions);
        Assert.NotNull(programa);

        // Verificar que la creación del programa registró ProgramaActualizado.v1 en el Outbox de S2
        using (var scopeOutbox = factory.Services.CreateScope())
        {
            var dbOutbox = scopeOutbox.ServiceProvider.GetRequiredService<CatalogoFondosDbContext>();
            Assert.True(await dbOutbox.OutboxMessages.AnyAsync(o => o.EventType == CrearProgramaHandler.NombreEventoIntegracion));
        }

        var ruta = $"/api/v1/programas/{programa.Id}/rubrica";

        // Sin rúbrica configurada -> 404 RUBRICA_NO_CONFIGURADA
        var rSinRubrica = await client.SendAsync(CrearSolicitud(HttpMethod.Get, ruta, "DIRECCION"));
        Assert.Equal(HttpStatusCode.NotFound, rSinRubrica.StatusCode);

        // HU-07.1 E5: Finanzas no puede modificar rúbricas -> 403 con mensaje literal
        var rFinanzas = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            ruta,
            "FINANZAS",
            body: new ConfigurarRubricaProgramaRequest([new(null, "Ensayo", 100m, 0m, 10m)])));
        Assert.Equal(HttpStatusCode.Forbidden, rFinanzas.StatusCode);
        Assert.Contains("Tu rol no permite modificar rúbricas de evaluación.", await rFinanzas.Content.ReadAsStringAsync());

        // HU-07.1 E7: Coordinador de otro programa -> 403 con mensaje literal
        var rOtroCoord = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            ruta,
            "COORDINADOR",
            programasAsignados: [Guid.NewGuid()],
            body: new ConfigurarRubricaProgramaRequest([new(null, "Ensayo", 100m, 0m, 10m)])));
        Assert.Equal(HttpStatusCode.Forbidden, rOtroCoord.StatusCode);
        Assert.Contains("No tienes permiso para gestionar este programa.", await rOtroCoord.Content.ReadAsStringAsync());

        // HU-07.1 E2 y E6: rango inválido (min > max y min == max)
        var rRangoInv = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            ruta,
            "COORDINADOR",
            programasAsignados: [programa.Id],
            body: new ConfigurarRubricaProgramaRequest([new(null, "Ensayo", 100m, 10m, 0m)])));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rRangoInv.StatusCode);
        Assert.Contains("El valor mínimo del rango debe ser menor que el máximo.", await rRangoInv.Content.ReadAsStringAsync());

        var rRangoIgual = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            ruta,
            "COORDINADOR",
            programasAsignados: [programa.Id],
            body: new ConfigurarRubricaProgramaRequest([new(null, "Entrevista", 100m, 5m, 5m)])));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rRangoIgual.StatusCode);
        Assert.Contains("El valor mínimo del rango debe ser menor que el máximo.", await rRangoIgual.Content.ReadAsStringAsync());

        // HU-07.1 E3 y E4: suma menor (90 %) y suma mayor (110 %)
        var rSumaMenor = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            ruta,
            "COORDINADOR",
            programasAsignados: [programa.Id],
            body: new ConfigurarRubricaProgramaRequest(
            [
                new(null, "Mérito académico", 40m, 0m, 10m),
                new(null, "Necesidad socioeconómica", 30m, 0m, 10m),
                new(null, "Ensayo", 20m, 0m, 10m)
            ])));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rSumaMenor.StatusCode);
        Assert.Contains("Los pesos suman 90 %. Deben sumar 100 %.", await rSumaMenor.Content.ReadAsStringAsync());

        var rSumaMayor = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            ruta,
            "COORDINADOR",
            programasAsignados: [programa.Id],
            body: new ConfigurarRubricaProgramaRequest(
            [
                new(null, "Mérito académico", 50m, 0m, 10m),
                new(null, "Necesidad socioeconómica", 40m, 0m, 10m),
                new(null, "Ensayo", 20m, 0m, 10m)
            ])));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rSumaMayor.StatusCode);
        Assert.Contains("Los pesos suman 110 %. Deben sumar 100 %.", await rSumaMayor.Content.ReadAsStringAsync());

        // HU-07.1 E8: criterio sin nombre
        var rSinNombre = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            ruta,
            "COORDINADOR",
            programasAsignados: [programa.Id],
            body: new ConfigurarRubricaProgramaRequest([new(null, "   ", 100m, 0m, 10m)])));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rSinNombre.StatusCode);
        Assert.Contains("El criterio necesita un nombre.", await rSinNombre.Content.ReadAsStringAsync());

        // HU-07.1 E1: rúbrica válida con pesos que suman 100 % -> versión 1
        var rOk1 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            ruta,
            "COORDINADOR",
            programasAsignados: [programa.Id],
            body: new ConfigurarRubricaProgramaRequest(
            [
                new(null, "Mérito académico", 40m, 0m, 10m),
                new(null, "Necesidad socioeconómica", 40m, 0m, 10m),
                new(null, "Ensayo", 20m, 0m, 10m)
            ],
            MetodoConsolidacion: "PROMEDIO",
            UmbralDiscrepancia: 20m)));
        Assert.Equal(HttpStatusCode.OK, rOk1.StatusCode);
        var rubricaV1 = await rOk1.Content.ReadFromJsonAsync<RubricaProgramaDto>(JsonOptions);
        Assert.NotNull(rubricaV1);
        Assert.Equal(1, rubricaV1.Version);
        Assert.Equal("PROMEDIO", rubricaV1.MetodoConsolidacion);
        Assert.Equal(20m, rubricaV1.UmbralDiscrepancia);
        Assert.Equal(3, rubricaV1.Criterios.Count);

        // GET devuelve la rúbrica persistida (para S3 / Dirección / Coordinador)
        var rGet = await client.SendAsync(CrearSolicitud(HttpMethod.Get, ruta, "DIRECCION"));
        Assert.Equal(HttpStatusCode.OK, rGet.StatusCode);
        var rubricaLeida = await rGet.Content.ReadFromJsonAsync<RubricaProgramaDto>(JsonOptions);
        Assert.NotNull(rubricaLeida);
        Assert.Equal(1, rubricaLeida.Version);
        Assert.Equal(3, rubricaLeida.Criterios.Count);

        // Segunda actualización incrementa versión de rúbrica a 2
        var rOk2 = await client.SendAsync(CrearSolicitud(
            HttpMethod.Put,
            ruta,
            "DIRECCION",
            body: new ConfigurarRubricaProgramaRequest(
            [
                new(rubricaV1.Criterios[0].Id, "Mérito académico", 50m, 0m, 10m),
                new(rubricaV1.Criterios[1].Id, "Necesidad socioeconómica", 50m, 0m, 10m)
            ],
            MetodoConsolidacion: "PROMEDIO",
            UmbralDiscrepancia: 15m)));
        Assert.Equal(HttpStatusCode.OK, rOk2.StatusCode);
        var rubricaV2 = await rOk2.Content.ReadFromJsonAsync<RubricaProgramaDto>(JsonOptions);
        Assert.NotNull(rubricaV2);
        Assert.Equal(2, rubricaV2.Version);
        Assert.Equal(2, rubricaV2.Criterios.Count);
    }

    private static HttpRequestMessage CrearSolicitud(
        HttpMethod method,
        string url,
        string rol,
        Guid[]? programasAsignados = null,
        object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString());
        req.Headers.Add("X-Actor-Rol", rol);
        if (programasAsignados is { Length: > 0 })
        {
            req.Headers.Add("X-Actor-Programas", string.Join(",", programasAsignados));
        }

        if (body is not null)
        {
            req.Content = JsonContent.Create(body);
        }

        return req;
    }

    private sealed class RubricaApiFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ascenso_s2_rubrica_{Guid.NewGuid():N}.db");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            SQLitePCL.Batteries_V2.Init();
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<CatalogoFondosDbContext>>();
                services.RemoveAll<CatalogoFondosDbContext>();
                services.AddDbContext<CatalogoFondosDbContext>(opt => opt.UseSqlite($"Data Source={_dbPath}"));

                using var sp = services.BuildServiceProvider();
                using var scope = sp.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<CatalogoFondosDbContext>();
                db.Database.EnsureCreated();
            });
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            SqliteConnection.ClearAllPools();
            if (File.Exists(_dbPath))
            {
                try { File.Delete(_dbPath); } catch { }
            }
        }
    }
}
