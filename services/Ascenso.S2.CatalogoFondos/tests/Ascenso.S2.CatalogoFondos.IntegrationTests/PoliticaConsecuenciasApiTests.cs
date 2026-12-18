using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Calendario;
using Ascenso.S2.CatalogoFondos.Application.CasosDeUso.Programas;
using Ascenso.S2.CatalogoFondos.Domain.Agregados;
using Ascenso.S2.CatalogoFondos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S2.CatalogoFondos.IntegrationTests;

/// <summary>
/// Política de consecuencias del programa sobre la API de S2 (RF-25, HU-25.1 E1, E2, E7 y E9). Cada prueba nombra el
/// escenario de specs/programas/spec.md que verifica.
/// </summary>
public sealed class PoliticaConsecuenciasApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static string Ruta(Guid programaId) => $"/api/v1/programas/{programaId}/politica-consecuencias";

    private static HttpRequestMessage Solicitud(HttpMethod metodo, string ruta, string rol, Guid? programaAsignado = null, object? body = null)
    {
        var req = new HttpRequestMessage(metodo, ruta);
        req.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString());
        req.Headers.Add("X-Actor-Rol", rol);
        if (programaAsignado is not null)
        {
            req.Headers.Add("X-Actor-Programas", programaAsignado.ToString());
        }

        if (body is not null)
        {
            req.Content = JsonContent.Create(body);
        }

        return req;
    }

    private static async Task<Guid> CrearProgramaAsync(HttpClient client, string nombre, bool conCondiciones)
    {
        await client.SendAsync(Solicitud(HttpMethod.Post, "/api/v1/periodos", "DIRECCION", body: new AbrirPeriodoRequest("2026-2")));
        var programa = await (await client.SendAsync(Solicitud(
            HttpMethod.Post,
            "/api/v1/programas",
            "COORDINADOR",
            body: new CrearProgramaRequest(nombre, "2026-2", 20, 8, 2000m, "USD", ModalidadPago.SEMESTRAL, AlcancePrograma.COMPLETO))))
            .Content.ReadFromJsonAsync<ProgramaResumenDto>(JsonOptions);

        if (conCondiciones)
        {
            var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/programas/{programa!.Id}/condiciones");
            req.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString());
            req.Headers.Add("X-Actor-Rol", "COORDINADOR");
            req.Content = new StringContent(
                """{"promedioMinimo":14,"exigeHorasServicio":false,"horasServicio":null,"reportesExigidos":["Entrega del reporte académico"],"duracionMaxPausaMeses":4,"descripcionRenovacion":""}""",
                System.Text.Encoding.UTF8,
                "application/json");
            Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(req)).StatusCode);
        }

        return programa!.Id;
    }

    private static async Task<List<PoliticaConsecuenciasConfiguradaV1>> EventosOutboxAsync(ProgramasBecasApiTests.ProgramasApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogoFondosDbContext>();
        return (await db.OutboxMessages
                .Where(m => m.EventType == ConfigurarPoliticaConsecuenciasHandler.NombreEventoIntegracion)
                .ToListAsync())
            .Select(m => JsonSerializer.Deserialize<PoliticaConsecuenciasConfiguradaV1>(m.PayloadJson, JsonOptions)!)
            .ToList();
    }

    [Fact]
    public async Task HU25_1_E1_PoliticaRegistrada()
    {
        await using var factory = new ProgramasBecasApiTests.ProgramasApiFactory();
        using var client = factory.CreateClient();
        var programa = await CrearProgramaAsync(client, "Becas Ingeniería", conCondiciones: true);

        var respuesta = await client.SendAsync(Solicitud(HttpMethod.Put, Ruta(programa), "COORDINADOR", programa, new
        {
            contempladas = new[] { "LLAMADO_ATENCION", "SUSPENSION" },
            descripcion = "Llamado de atención en la primera falta; suspensión si reincide."
        }));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var dto = await respuesta.Content.ReadFromJsonAsync<PoliticaConsecuenciasDto>(JsonOptions);
        Assert.Equal(["LLAMADO_ATENCION", "SUSPENSION"], dto!.Contempladas);
        Assert.True(dto.TieneCondicionesPermanencia);

        // Persistida: se relee con un contexto nuevo.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogoFondosDbContext>();
            var releido = await db.Programas.AsNoTracking().SingleAsync(p => p.Id == programa);
            Assert.Equal([Consecuencia.LLAMADO_ATENCION, Consecuencia.SUSPENSION], releido.PoliticaConsecuencias!.Contempladas);
            Assert.Equal("Llamado de atención en la primera falta; suspensión si reincide.", releido.PoliticaConsecuencias.Descripcion);
        }

        var evento = Assert.Single(await EventosOutboxAsync(factory));
        Assert.Equal(programa, evento.ProgramaId);
        Assert.Equal(["LLAMADO_ATENCION", "SUSPENSION"], evento.Contempladas);

        var consulta = await client.SendAsync(Solicitud(HttpMethod.Get, Ruta(programa), "COORDINADOR", programa));
        Assert.Equal(["LLAMADO_ATENCION", "SUSPENSION"], (await consulta.Content.ReadFromJsonAsync<PoliticaConsecuenciasDto>(JsonOptions))!.Contempladas);
    }

    [Fact]
    public async Task HU25_1_E2_NingunaConsecuenciaMarcada()
    {
        await using var factory = new ProgramasBecasApiTests.ProgramasApiFactory();
        using var client = factory.CreateClient();
        var programa = await CrearProgramaAsync(client, "Becas Ingeniería", conCondiciones: true);

        var respuesta = await client.SendAsync(Solicitud(HttpMethod.Put, Ruta(programa), "COORDINADOR", programa, new
        {
            contempladas = Array.Empty<string>(),
            descripcion = "Sin consecuencias"
        }));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Contains("Marca al menos una consecuencia de la política del programa.", await respuesta.Content.ReadAsStringAsync());
        Assert.Empty(await EventosOutboxAsync(factory));
    }

    [Fact]
    public async Task HU25_1_E7_CoordinadorDeOtroPrograma()
    {
        await using var factory = new ProgramasBecasApiTests.ProgramasApiFactory();
        using var client = factory.CreateClient();
        var ingenieria = await CrearProgramaAsync(client, "Becas Ingeniería", conCondiciones: true);
        var salud = Guid.NewGuid(); // Carla coordina "Becas Salud", no "Becas Ingeniería"

        var ver = await client.SendAsync(Solicitud(HttpMethod.Get, Ruta(ingenieria), "COORDINADOR", salud));
        var modificar = await client.SendAsync(Solicitud(HttpMethod.Put, Ruta(ingenieria), "COORDINADOR", salud, new
        {
            contempladas = new[] { "REVOCACION" },
            descripcion = "Intento ajeno"
        }));

        Assert.Equal(HttpStatusCode.Forbidden, ver.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, modificar.StatusCode);
        Assert.Empty(await EventosOutboxAsync(factory));
    }

    [Fact]
    public async Task HU25_1_E9_ProgramaSinCondicionesDePermanencia()
    {
        await using var factory = new ProgramasBecasApiTests.ProgramasApiFactory();
        using var client = factory.CreateClient();
        var programa = await CrearProgramaAsync(client, "Becas Ingeniería", conCondiciones: false);

        var abrir = await client.SendAsync(Solicitud(HttpMethod.Get, Ruta(programa), "COORDINADOR", programa));
        Assert.Equal(HttpStatusCode.OK, abrir.StatusCode);
        var dto = await abrir.Content.ReadFromJsonAsync<PoliticaConsecuenciasDto>(JsonOptions);
        Assert.False(dto!.TieneCondicionesPermanencia);
        Assert.Equal("Este programa no tiene condiciones de permanencia definidas.", dto.MensajeSinCondiciones);
        Assert.Equal($"/api/v1/programas/{programa}/condiciones", dto.RutaConfiguracionPrograma);

        var guardar = await client.SendAsync(Solicitud(HttpMethod.Put, Ruta(programa), "COORDINADOR", programa, new
        {
            contempladas = new[] { "SUSPENSION" },
            descripcion = "Suspensión"
        }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, guardar.StatusCode);
        Assert.Contains("Este programa no tiene condiciones de permanencia definidas.", await guardar.Content.ReadAsStringAsync());
        Assert.Empty(await EventosOutboxAsync(factory));
    }

    [Fact]
    public async Task HU25_1_LaPoliticaGuardadaReemplazaALaAnterior()
    {
        await using var factory = new ProgramasBecasApiTests.ProgramasApiFactory();
        using var client = factory.CreateClient();
        var programa = await CrearProgramaAsync(client, "Becas Ingeniería", conCondiciones: true);

        await client.SendAsync(Solicitud(HttpMethod.Put, Ruta(programa), "COORDINADOR", programa, new
        {
            contempladas = new[] { "LLAMADO_ATENCION", "REVOCACION" },
            descripcion = "Antes"
        }));
        var respuesta = await client.SendAsync(Solicitud(HttpMethod.Put, Ruta(programa), "DIRECCION", body: new
        {
            contempladas = new[] { "LLAMADO_ATENCION" },
            descripcion = "Después"
        }));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(["LLAMADO_ATENCION"], (await respuesta.Content.ReadFromJsonAsync<PoliticaConsecuenciasDto>(JsonOptions))!.Contempladas);
        var eventos = await EventosOutboxAsync(factory);
        Assert.Equal(2, eventos.Count);
        Assert.Contains(eventos, e => e.Contempladas.SequenceEqual(["LLAMADO_ATENCION"]));
    }

    [Fact]
    public async Task ConsecuenciaDesconocida_SeRechaza()
    {
        await using var factory = new ProgramasBecasApiTests.ProgramasApiFactory();
        using var client = factory.CreateClient();
        var programa = await CrearProgramaAsync(client, "Becas Ingeniería", conCondiciones: true);

        var respuesta = await client.SendAsync(Solicitud(HttpMethod.Put, Ruta(programa), "COORDINADOR", programa, new
        {
            contempladas = new[] { "MULTA" },
            descripcion = "x"
        }));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, respuesta.StatusCode);
        Assert.Contains("CONSECUENCIA_DESCONOCIDA", await respuesta.Content.ReadAsStringAsync());
    }
}
