using System.Net;
using System.Text;
using System.Text.Json;
using Ascenso.S4.Becas.Application.Puertos;
using Ascenso.S4.Becas.Domain.Agregados;
using Ascenso.S4.Becas.Infrastructure.Integracion;
using Ascenso.SharedKernel.Seguridad;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>Adaptador S4 → S1 del código de un solo uso (RF-22, ADR-02 llamada 3, fail closed).</summary>
public sealed class ValidadorOtpS1HttpTests
{
    private static readonly Guid Usuario = Guid.NewGuid();
    private static readonly Guid Beca = Guid.NewGuid();
    private static readonly Guid Challenge = Guid.NewGuid();
    private static readonly Guid Operacion = Guid.NewGuid();

    private static (ValidadorOtpS1Http Validador, ManejadorFalso Manejador) Crear(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> responder,
        string? baseUrl = "http://s1-identidad:5101",
        string? token = "token-de-prueba")
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ValidadorOtpS1Http.ClaveBaseUrl] = baseUrl,
                [ProveedorTokenServicioKeycloak.ClaveTokenEstatico] = token
            })
            .Build();

        var manejador = new ManejadorFalso(responder);
        var proveedor = new ProveedorTokenServicioKeycloak(
            new FabricaHttpNoUsada(), config, TimeProvider.System, NullLogger<ProveedorTokenServicioKeycloak>.Instance);
        var validador = new ValidadorOtpS1Http(new HttpClient(manejador), config, proveedor, NullLogger<ValidadorOtpS1Http>.Instance);
        return (validador, manejador);
    }

    private static Task<HttpResponseMessage> Responder(HttpStatusCode estado, object? cuerpo = null) =>
        Task.FromResult(new HttpResponseMessage(estado)
        {
            Content = new StringContent(cuerpo is null ? "{}" : JsonSerializer.Serialize(cuerpo), Encoding.UTF8, "application/json")
        });

    private static Task Invocar(ValidadorOtpS1Http validador) =>
        validador.ValidarYConsumirAsync(Usuario, TipoOperacionSensible.REVOCAR_BECA, Beca, Challenge, "123456", Operacion);

    [Fact]
    public async Task CodigoConsumido_EnviaLaSolicitudConTokenDeServicio()
    {
        var (validador, manejador) = Crear(_ => Responder(HttpStatusCode.OK, new { consumido = true, challengeId = Challenge }));

        await Invocar(validador);

        var solicitud = Assert.Single(manejador.Solicitudes);
        Assert.Equal(HttpMethod.Post, solicitud.Metodo);
        Assert.Equal("http://s1-identidad:5101/internal/v1/otp/validar-y-consumir", solicitud.Url);
        Assert.Equal("Bearer token-de-prueba", solicitud.Autorizacion);

        using var json = JsonDocument.Parse(solicitud.Cuerpo);
        Assert.Equal(Usuario, json.RootElement.GetProperty("usuarioId").GetGuid());
        Assert.Equal((int)TipoOperacionSensible.REVOCAR_BECA, json.RootElement.GetProperty("operacion").GetInt32());
        Assert.Equal(Beca.ToString("D"), json.RootElement.GetProperty("recursoId").GetString());
        Assert.Equal(Challenge, json.RootElement.GetProperty("challengeId").GetGuid());
        Assert.Equal(Operacion, json.RootElement.GetProperty("operationId").GetGuid());
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.Conflict)]
    public async Task HU22_1_E3_CodigoInvalidoExpiradoOReutilizado(HttpStatusCode estado)
    {
        var (validador, _) = Crear(_ => Responder(estado, new { detail = "El código no es válido." }));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Invocar(validador));

        Assert.Equal(ErroresOtp.CodigoInvalido, ex.Codigo);
        Assert.Equal("El código no es válido. Solicita uno nuevo.", ex.Message);
    }

    [Fact]
    public async Task RespuestaOkSinConsumir_EsCodigoInvalido()
    {
        var (validador, _) = Crear(_ => Responder(HttpStatusCode.OK, new { consumido = false, challengeId = Challenge }));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Invocar(validador));

        Assert.Equal(ErroresOtp.CodigoInvalido, ex.Codigo);
    }

    [Fact]
    public async Task HU22_1_FA7_TercerIntento_PropagaElBloqueoDeS1()
    {
        const string mensaje = "Superaste los 3 intentos fallidos para esta operación. Debes esperar 1 hora antes de volver a intentarlo.";
        var (validador, _) = Crear(_ => Responder(HttpStatusCode.TooManyRequests, new { detail = mensaje }));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Invocar(validador));

        Assert.Equal(ErroresOtp.CodigoBloqueado, ex.Codigo);
        Assert.Equal(mensaje, ex.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task ErroresDeS1_SonFailClosed(HttpStatusCode estado)
    {
        var (validador, _) = Crear(_ => Responder(estado));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Invocar(validador));

        Assert.Equal(ErroresOtp.CodigoNoDisponible, ex.Codigo);
        Assert.Equal(MensajesBeca.VerificacionCodigoNoDisponible, ex.Message);
    }

    [Fact]
    public async Task S1NoResponde_EsFailClosed()
    {
        var (validador, _) = Crear(_ => throw new HttpRequestException("conexión rechazada"));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Invocar(validador));

        Assert.Equal(ErroresOtp.CodigoNoDisponible, ex.Codigo);
    }

    [Fact]
    public async Task Timeout_EsFailClosed()
    {
        // HttpClient señala el vencimiento del timeout con TaskCanceledException.
        var (validador, _) = Crear(_ => throw new TaskCanceledException("timeout simulado"));

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Invocar(validador));

        Assert.Equal(ErroresOtp.CodigoNoDisponible, ex.Codigo);
    }

    [Theory]
    [InlineData(null, "token")]
    [InlineData("http://s1-identidad:5101", null)]
    public async Task SinConfiguracion_EsFailClosedYNoLlamaAS1(string? baseUrl, string? token)
    {
        var (validador, manejador) = Crear(_ => Responder(HttpStatusCode.OK, new { consumido = true }), baseUrl, token);

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() => Invocar(validador));

        Assert.Equal(ErroresOtp.CodigoNoDisponible, ex.Codigo);
        Assert.Empty(manejador.Solicitudes);
    }

    [Fact]
    public async Task ProveedorToken_PideClientCredentialsAKeycloakYLoGuardaEnCache()
    {
        var manejador = new ManejadorFalso(_ => Responder(HttpStatusCode.OK, new { access_token = "jwt-servicio", expires_in = 300 }));
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ProveedorTokenServicioKeycloak.ClaveTokenEndpoint] = "http://keycloak:8080/realms/ascenso/protocol/openid-connect/token",
                [ProveedorTokenServicioKeycloak.ClaveClientId] = "ascenso-s4-becas",
                [ProveedorTokenServicioKeycloak.ClaveClientSecret] = "secreto-de-prueba"
            })
            .Build();
        var proveedor = new ProveedorTokenServicioKeycloak(
            new FabricaHttpFija(manejador), config, TimeProvider.System, NullLogger<ProveedorTokenServicioKeycloak>.Instance);

        var primero = await proveedor.ObtenerTokenAsync();
        var segundo = await proveedor.ObtenerTokenAsync();

        Assert.Equal("jwt-servicio", primero);
        Assert.Equal(primero, segundo);
        var solicitud = Assert.Single(manejador.Solicitudes);
        Assert.Contains("grant_type=client_credentials", solicitud.Cuerpo);
        Assert.Contains("client_id=ascenso-s4-becas", solicitud.Cuerpo);
        Assert.Contains("scope=otp.consumir", solicitud.Cuerpo);
    }

    [Fact]
    public async Task ProveedorToken_SinConfiguracion_NoDevuelveToken()
    {
        var proveedor = new ProveedorTokenServicioKeycloak(
            new FabricaHttpNoUsada(), new ConfigurationBuilder().Build(), TimeProvider.System, NullLogger<ProveedorTokenServicioKeycloak>.Instance);

        Assert.Null(await proveedor.ObtenerTokenAsync());
    }

    private sealed class FabricaHttpFija(HttpMessageHandler manejador) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(manejador, disposeHandler: false);
    }

    private sealed record SolicitudCapturada(HttpMethod Metodo, string Url, string? Autorizacion, string Cuerpo);

    private sealed class ManejadorFalso(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public List<SolicitudCapturada> Solicitudes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var cuerpo = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Solicitudes.Add(new SolicitudCapturada(request.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(), cuerpo));
            return await responder(request);
        }
    }

    private sealed class FabricaHttpNoUsada : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("No debe pedirse un token a Keycloak con token estático.");
    }
}
