using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Gateway.Middleware;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using Yarp.ReverseProxy.Forwarder;

namespace Ascenso.Gateway.Tests;

public sealed class GatewayRoutingTests
{
    private const string ClaveFirmaPrueba = "clave-pruebas-gateway-jwt-hs256-minimo-32-caracteres";
    private static readonly Guid UsuarioPruebaId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ProgramaPruebaId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid UniversidadPruebaId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public async Task Health_Retorna200YPropagaCorrelationId()
    {
        using var factory = new GatewayTestFactory();
        using var client = factory.CreateClient();

        // Sin encabezado: el Gateway genera uno nuevo y lo devuelve en la respuesta.
        var respuestaGenerada = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, respuestaGenerada.StatusCode);
        Assert.True(respuestaGenerada.Headers.TryGetValues(CorrelationIdMiddleware.HeaderName, out var valoresGenerados));
        Assert.False(string.IsNullOrWhiteSpace(valoresGenerados.Single()));

        var cuerpo = await respuestaGenerada.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", cuerpo.GetProperty("status").GetString());
        Assert.Equal("Ascenso.Gateway", cuerpo.GetProperty("service").GetString());

        // Con encabezado explícito: lo conserva tal cual.
        const string correlationId = "corr-gateway-test-001";
        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/health");
        peticion.Headers.Add(CorrelationIdMiddleware.HeaderName, correlationId);

        var respuestaEco = await client.SendAsync(peticion);
        Assert.Equal(HttpStatusCode.OK, respuestaEco.StatusCode);
        Assert.Equal(correlationId, respuestaEco.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());
    }

    [Theory]
    [InlineData("/internal/v1/fondos/reservas")]
    [InlineData("/internal/v1/otp/validar-y-consumir")]
    [InlineData("/INTERNAL/v1/reservas/123/vinculo")]
    [InlineData("/api/v1/programas/%2e%2e/internal/v1/fondos/reservas")]
    [InlineData("/api/v1/programas/..%5Cinternal/v1/fondos/reservas")]
    public async Task FronteraPrivada_BloqueaRutasInternasYTraversalCon403ProblemJson(string ruta)
    {
        using var factory = new GatewayTestFactory();
        using var client = factory.CreateClient();

        var respuesta = await client.GetAsync(ruta);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);

        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(403, problema.GetProperty("status").GetInt32());
        Assert.Equal(FronteraPrivadaMiddleware.CodigoBloqueo, problema.GetProperty("code").GetString());
        Assert.Empty(factory.Handler.SolicitudesCapturadas);
    }

    [Theory]
    [InlineData("/api/v1/tipos-usuario", "http://s1-identidad:5101/api/v1/tipos-usuario", true)]
    [InlineData("/api/v1/auth/login", "http://s1-identidad:5101/api/v1/auth/login", false)]
    [InlineData("/api/v1/programas", "http://s2-catalogo-fondos:5102/api/v1/programas", true)]
    [InlineData("/api/v1/programas/abc/presupuesto?soloActivos=true", "http://s2-catalogo-fondos:5102/api/v1/programas/abc/presupuesto?soloActivos=true", true)]
    [InlineData("/api/v1/ciclos/123/ventana?universidadId=abc", "http://s3-postulacion-evaluacion:5103/api/v1/ciclos/123/ventana?universidadId=abc", true)]
    [InlineData("/api/v1/convocatorias/vigentes", "http://s3-postulacion-evaluacion:5103/api/v1/convocatorias/vigentes", true)]
    [InlineData("/api/v1/becas/123/desembolsos", "http://s4-becas:5104/api/v1/becas/123/desembolsos", true)]
    [InlineData("/api/v1/seguimiento/becarios", "http://s5-seguimiento:5105/api/v1/seguimiento/becarios", true)]
    [InlineData("/api/v1/seguimiento/plazos-reporte?programaId=abc&codigoPeriodo=2026-2", "http://s5-seguimiento:5105/api/v1/seguimiento/plazos-reporte?programaId=abc&codigoPeriodo=2026-2", true)]
    [InlineData("/api/v1/seguimiento/alertas-entrega-tardia", "http://s5-seguimiento:5105/api/v1/seguimiento/alertas-entrega-tardia", true)]
    [InlineData("/api/v1/reportes-academicos?becaId=abc", "http://s5-seguimiento:5105/api/v1/reportes-academicos?becaId=abc", true)]
    [InlineData("/api/v1/universidades/123/reportes-academicos", "http://s5-seguimiento:5105/api/v1/universidades/123/reportes-academicos", true)]
    [InlineData("/api/v1/universidades/123/reportes-academicos/lotes/456", "http://s5-seguimiento:5105/api/v1/universidades/123/reportes-academicos/lotes/456", true)]
    [InlineData("/api/v1/universidades", "http://s2-catalogo-fondos:5102/api/v1/universidades", true)]
    [InlineData("/api/v1/universidades/123/convenio", "http://s2-catalogo-fondos:5102/api/v1/universidades/123/convenio", true)]
    [InlineData("/api/v1/universidades/123/carreras", "http://s2-catalogo-fondos:5102/api/v1/universidades/123/carreras", true)]
    [InlineData("/api/v1/reportes/impacto", "http://s6-comunicaciones:5106/api/v1/reportes/impacto", true)]
    [InlineData("/api/v1/lineas-tiempo/becas/123", "http://s6-comunicaciones:5106/api/v1/lineas-tiempo/becas/123", true)]
    [InlineData("/api/v1/lineas-tiempo/becas?pagina=2", "http://s6-comunicaciones:5106/api/v1/lineas-tiempo/becas?pagina=2", true)]
    [InlineData("/hubs/notificaciones", "http://s6-comunicaciones:5106/hubs/notificaciones", true)]
    public async Task Yarp_EnrutaPorPrefijoHaciaElMicroservicioCorrecto(
        string rutaEntrante,
        string destinoEsperado,
        bool requiereToken)
    {
        using var factory = new GatewayTestFactory();
        using var client = factory.CreateClient();

        using var peticion = new HttpRequestMessage(HttpMethod.Get, rutaEntrante);
        if (requiereToken)
        {
            peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CrearJwtSesionValido());
        }

        var respuesta = await client.SendAsync(peticion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var capturada = Assert.Single(factory.Handler.SolicitudesCapturadas);
        Assert.Equal(destinoEsperado, capturada.Uri);
    }

    [Fact]
    public async Task H8_ReconstruyeCabecerasActorDesdeJwtVerificado_YDescartaCabecerasFalsificadasDelCliente()
    {
        using var factory = new GatewayTestFactory();
        using var client = factory.CreateClient();

        var jwtCoordinador = CrearJwtSesionValido(
            usuarioId: UsuarioPruebaId,
            roles: ["COORDINADOR"],
            nombre: "Laura Peña",
            cedula: "V-20111222",
            programas: [ProgramaPruebaId]);
        const string correlationId = "corr-propagacion-s2";

        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/v1/donantes");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jwtCoordinador);
        peticion.Headers.Add(CorrelationIdMiddleware.HeaderName, correlationId);

        // Intento de suplantación de identidad y escalamiento de privilegios por cabeceras entrantes
        peticion.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString("D"));
        peticion.Headers.Add("X-Actor-Rol", "DIRECCION");
        peticion.Headers.Add("X-Actor-Universidad-Id", UniversidadPruebaId.ToString("D"));
        peticion.Headers.Add("X-Actor-Programas", Guid.NewGuid().ToString("D"));
        peticion.Headers.Add("X-Actor-Custom-Spoof", "malicioso");

        var respuesta = await client.SendAsync(peticion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(correlationId, respuesta.Headers.GetValues(CorrelationIdMiddleware.HeaderName).Single());

        var capturada = Assert.Single(factory.Handler.SolicitudesCapturadas);
        Assert.Equal("http://s2-catalogo-fondos:5102/api/v1/donantes", capturada.Uri);
        Assert.Equal($"Bearer {jwtCoordinador}", capturada.Headers["Authorization"]);
        Assert.Equal(correlationId, capturada.Headers[CorrelationIdMiddleware.HeaderName]);

        // Cabeceras reconstruidas exclusivamente desde el JWT firmado
        Assert.Equal(UsuarioPruebaId.ToString("D"), capturada.Headers["X-Actor-Usuario-Id"]);
        Assert.Equal("COORDINADOR", capturada.Headers["X-Actor-Rol"]);
        Assert.Equal(Uri.EscapeDataString("Laura Peña"), capturada.Headers["X-Actor-Nombre"]);
        Assert.Equal("V-20111222", capturada.Headers["X-Actor-Cedula"]);
        Assert.Equal(ProgramaPruebaId.ToString("D"), capturada.Headers["X-Actor-Programas"]);
        Assert.False(capturada.Headers.ContainsKey("X-Actor-Universidad-Id"));
        Assert.False(capturada.Headers.ContainsKey("X-Actor-Custom-Spoof"));
    }

    [Fact]
    public async Task H8_RechazaCon401_PeticionSinTokenAunqueTraigaCabecerasActor()
    {
        using var factory = new GatewayTestFactory();
        using var client = factory.CreateClient();

        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/v1/donantes");
        peticion.Headers.Add("X-Actor-Usuario-Id", UsuarioPruebaId.ToString("D"));
        peticion.Headers.Add("X-Actor-Rol", "DIRECCION");

        var respuesta = await client.SendAsync(peticion);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(AutenticacionYSaneamientoMiddleware.CodigoNoAutenticado, problema.GetProperty("code").GetString());
        Assert.Empty(factory.Handler.SolicitudesCapturadas);
    }

    [Theory]
    [InlineData("otra_clave")]
    [InlineData("expirado")]
    [InlineData("alg_none")]
    [InlineData("alterado")]
    [InlineData("issuer_invalido")]
    public async Task H8_RechazaCon401_TokensConFirmaInvalida_Alterados_SinFirma_OExpirados(string escenario)
    {
        using var factory = new GatewayTestFactory();
        using var client = factory.CreateClient();

        var token = escenario switch
        {
            "otra_clave" => CrearJwtSesionValido(clave: "otra-clave-distinta-no-autorizada-de-32-chars"),
            "expirado" => CrearJwtSesionValido(expUtc: DateTimeOffset.UtcNow.AddMinutes(-10)),
            "alg_none" => CrearJwtSinFirma(),
            "alterado" => AlterarPayloadJwt(CrearJwtSesionValido()),
            "issuer_invalido" => CrearJwtSesionValido(issuer: "otro-emisor"),
            _ => throw new ArgumentOutOfRangeException(nameof(escenario))
        };

        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/v1/programas");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        peticion.Headers.Add("X-Actor-Rol", "DIRECCION");

        var respuesta = await client.SendAsync(peticion);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(AutenticacionYSaneamientoMiddleware.CodigoTokenInvalido, problema.GetProperty("code").GetString());
        Assert.Empty(factory.Handler.SolicitudesCapturadas);
    }

    [Fact]
    public async Task H8_RutaPublicaAuth_PasaSinJwt_PeroEliminaCabecerasActorEntrantes()
    {
        using var factory = new GatewayTestFactory();
        using var client = factory.CreateClient();

        using var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login");
        peticion.Headers.Add("X-Actor-Rol", "DIRECCION");
        peticion.Headers.Add("X-Actor-Usuario-Id", UsuarioPruebaId.ToString("D"));

        var respuesta = await client.SendAsync(peticion);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var capturada = Assert.Single(factory.Handler.SolicitudesCapturadas);
        Assert.DoesNotContain(capturada.Headers.Keys, k => k.StartsWith("X-Actor-", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task H8_RutaUniversidadApi_ReenviaBearerKeycloakAS5_SinCabecerasActor_YExigeBearer()
    {
        using var factory = new GatewayTestFactory();
        using var client = factory.CreateClient();

        // Sin Bearer -> 401
        var respSinToken = await client.GetAsync("/api/v1/universidades/123/reportes-academicos/lotes/456");
        Assert.Equal(HttpStatusCode.Unauthorized, respSinToken.StatusCode);
        Assert.Empty(factory.Handler.SolicitudesCapturadas);

        // Con Bearer RS256 (Keycloak) y cabecera X-Actor-* falsificada -> S5 recibe Bearer sin X-Actor-*
        using var peticion = new HttpRequestMessage(HttpMethod.Post, "/api/v1/universidades/123/reportes-academicos");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "header.payload.firma-rs256-keycloak");
        peticion.Headers.Add("X-Actor-Rol", "DIRECCION");

        var respConToken = await client.SendAsync(peticion);
        Assert.Equal(HttpStatusCode.OK, respConToken.StatusCode);

        var capturada = Assert.Single(factory.Handler.SolicitudesCapturadas);
        Assert.Equal("http://s5-seguimiento:5105/api/v1/universidades/123/reportes-academicos", capturada.Uri);
        Assert.Equal("Bearer header.payload.firma-rs256-keycloak", capturada.Headers["Authorization"]);
        Assert.DoesNotContain(capturada.Headers.Keys, k => k.StartsWith("X-Actor-", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task H8_EnProduccionSinSigningKey_FallaCerradoCon503()
    {
        using var factory = new GatewayTestFactory(signingKey: "");
        using var client = factory.CreateClient();

        using var peticion = new HttpRequestMessage(HttpMethod.Get, "/api/v1/programas");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", CrearJwtSesionValido());

        var respuesta = await client.SendAsync(peticion);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(AutenticacionYSaneamientoMiddleware.CodigoAuthNoConfigurada, problema.GetProperty("code").GetString());
        Assert.Empty(factory.Handler.SolicitudesCapturadas);
    }

    [Fact]
    public async Task H8_HubsSignalR_AceptaAccessTokenEnQueryString()
    {
        using var factory = new GatewayTestFactory();
        using var client = factory.CreateClient();

        var jwt = CrearJwtSesionValido(usuarioId: UsuarioPruebaId, roles: ["BECARIO"]);
        var respuesta = await client.GetAsync($"/hubs/notificaciones?access_token={Uri.EscapeDataString(jwt)}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var capturada = Assert.Single(factory.Handler.SolicitudesCapturadas);
        Assert.Equal(UsuarioPruebaId.ToString("D"), capturada.Headers["X-Actor-Usuario-Id"]);
        Assert.Equal("BECARIO", capturada.Headers["X-Actor-Rol"]);
    }

    [Fact]
    public void Configuracion_NoDeclaraNingunaRutaInterna()
    {
        using var factory = new GatewayTestFactory();
        var config = factory.Services.GetRequiredService<IConfiguration>();
        var rutas = config.GetSection("ReverseProxy:Routes").GetChildren().ToList();

        Assert.NotEmpty(rutas);
        foreach (var ruta in rutas)
        {
            var path = ruta["Match:Path"] ?? string.Empty;
            Assert.False(
                FronteraPrivadaMiddleware.EsRutaPrivadaOInsegura(path),
                $"La ruta '{ruta.Key}' expone un patrón privado o inseguro: '{path}'.");
        }
    }

    private static string CrearJwtSesionValido(
        Guid? usuarioId = null,
        string[]? roles = null,
        string? nombre = "Usuario Prueba",
        string? cedula = "V-25000001",
        Guid? universidadId = null,
        Guid[]? programas = null,
        string? clave = null,
        string issuer = "ascenso-s1-identidad",
        string audience = "ascenso-plataforma",
        DateTimeOffset? expUtc = null)
    {
        var ahora = DateTimeOffset.UtcNow;
        var headerJson = JsonSerializer.Serialize(new { alg = "HS256", typ = "JWT" });
        var payloadJson = JsonSerializer.Serialize(new
        {
            sub = (usuarioId ?? UsuarioPruebaId).ToString("D"),
            name = nombre,
            cedula,
            universidad_id = universidadId?.ToString("D"),
            programas_asignados = (programas ?? Array.Empty<Guid>()).Select(p => p.ToString("D")).ToArray(),
            iss = issuer,
            aud = audience,
            iat = ahora.ToUnixTimeSeconds(),
            exp = (expUtc ?? ahora.AddHours(1)).ToUnixTimeSeconds(),
            roles = roles ?? ["DIRECCION"]
        });

        var headerB64 = Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
        var payloadB64 = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        var contenido = $"{headerB64}.{payloadB64}";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(clave ?? ClaveFirmaPrueba));
        var firma = Base64UrlEncode(hmac.ComputeHash(Encoding.UTF8.GetBytes(contenido)));
        return $"{contenido}.{firma}";
    }

    private static string CrearJwtSinFirma()
    {
        var header = Base64UrlEncode(Encoding.UTF8.GetBytes("""{"alg":"none","typ":"JWT"}"""));
        var payload = Base64UrlEncode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            sub = UsuarioPruebaId.ToString("D"),
            iss = "ascenso-s1-identidad",
            aud = "ascenso-plataforma",
            exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
            roles = new[] { "DIRECCION" }
        })));
        return $"{header}.{payload}.sinfirma";
    }

    private static string AlterarPayloadJwt(string jwtValido)
    {
        var partes = jwtValido.Split('.');
        var payloadAlterado = Base64UrlEncode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            sub = Guid.NewGuid().ToString("D"),
            iss = "ascenso-s1-identidad",
            aud = "ascenso-plataforma",
            exp = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
            roles = new[] { "DIRECCION" }
        })));
        return $"{partes[0]}.{payloadAlterado}.{partes[2]}";
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed record SolicitudCapturada(string Uri, Dictionary<string, string> Headers);

    private sealed class CapturandoHttpMessageHandler : HttpMessageHandler
    {
        public ConcurrentQueue<SolicitudCapturada> SolicitudesCapturadas { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var headers = request.Headers.ToDictionary(
                h => h.Key,
                h => string.Join(",", h.Value),
                StringComparer.OrdinalIgnoreCase);

            SolicitudesCapturadas.Enqueue(new SolicitudCapturada(
                request.RequestUri?.AbsoluteUri ?? string.Empty,
                headers));

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"ok\":true}")
            };
            return Task.FromResult(response);
        }
    }

    private sealed class CapturandoForwarderHttpClientFactory(CapturandoHttpMessageHandler handler) : IForwarderHttpClientFactory
    {
        public HttpMessageInvoker CreateClient(ForwarderHttpClientContext context) =>
            new(handler, disposeHandler: false);
    }

    private sealed class GatewayTestFactory(string? signingKey = ClaveFirmaPrueba) : WebApplicationFactory<Program>
    {
        public CapturandoHttpMessageHandler Handler { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Usa entorno Production para validar los destinos declarativos de appsettings.json (s1-identidad..s6-comunicaciones).
            builder.UseEnvironment("Production");
            builder.UseSetting("SesionToken:SigningKey", signingKey ?? string.Empty);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IForwarderHttpClientFactory>();
                services.AddSingleton<IForwarderHttpClientFactory>(new CapturandoForwarderHttpClientFactory(Handler));
            });
        }
    }
}
