using System.Net;
using System.Text;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.UnitTests;

public sealed class ConsultaBeneficiosPersonaHttpTests
{
    private static IConfiguration CrearConfiguracion(
        string baseUrl = "http://s4.internal",
        string? bearerToken = "token-s3-s4")
    {
        var datos = new Dictionary<string, string?>
        {
            ["Integracion:S4:BaseUrl"] = baseUrl,
            ["Integracion:S4:BearerToken"] = bearerToken,
            ["Integracion:S4:ActorRol"] = "SISTEMA"
        };

        return new ConfigurationBuilder()
            .AddInMemoryCollection(datos)
            .Build();
    }

    [Fact]
    public async Task Parsea_Esquema_Minimo_Sin_Arreglo_Beneficios_Y_Marca_DetalleIncompletoConBecaActiva()
    {
        var postulanteId = Guid.NewGuid();
        var json = """
            {
              "tieneBecaActiva": true,
              "consultadoEnUtc": "2026-10-01T14:00:00Z"
            }
            """;

        Uri? uriCapturada = null;
        string? authCapturado = null;
        var handler = new FakeHttpMessageHandler((req, _) =>
        {
            uriCapturada = req.RequestUri;
            authCapturado = req.Headers.Authorization?.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        });

        var cliente = new ConsultaBeneficiosPersonaHttp(
            new HttpClient(handler),
            CrearConfiguracion(),
            new HttpContextAccessor(),
            new EstadoCircuitoBeneficiosS4());

        var resultado = await cliente.ConsultarBeneficiosVigentesAsync(postulanteId, "2026-2");

        Assert.True(resultado.TieneBecaActiva);
        Assert.Empty(resultado.Beneficios);
        Assert.True(resultado.DetalleIncompletoConBecaActiva);
        Assert.Equal("Bearer token-s3-s4", authCapturado);
        Assert.Equal(
            $"http://s4.internal/internal/v1/beneficios-persona/{postulanteId}/vigentes?codigoPeriodo=2026-2",
            uriCapturada?.ToString());
    }

    [Fact]
    public async Task Parsea_Esquema_Ampliado_Con_Arreglo_Beneficios()
    {
        var postulanteId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var json = $$"""
            {
              "tieneBecaActiva": true,
              "consultadoEnUtc": "2026-10-01T14:00:00Z",
              "beneficios": [
                {
                  "becaId": "{{becaId}}",
                  "ofertaId": null,
                  "programaId": "{{programaId}}",
                  "codigoPeriodo": "2026-2",
                  "alcance": "COMPLETO",
                  "montoPeriodo": 2000.00,
                  "moneda": "USD",
                  "estado": "ACTIVA"
                }
              ]
            }
            """;

        var handler = new FakeHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            }));

        var cliente = new ConsultaBeneficiosPersonaHttp(
            new HttpClient(handler),
            CrearConfiguracion(),
            new HttpContextAccessor(),
            new EstadoCircuitoBeneficiosS4());

        var resultado = await cliente.ConsultarBeneficiosVigentesAsync(postulanteId, "2026-2");

        Assert.True(resultado.TieneBecaActiva);
        Assert.False(resultado.DetalleIncompletoConBecaActiva);
        var beneficio = Assert.Single(resultado.Beneficios);
        Assert.Equal(becaId, beneficio.BecaId);
        Assert.Equal(programaId, beneficio.ProgramaId);
        Assert.Equal("2026-2", beneficio.CodigoPeriodo);
        Assert.Equal("COMPLETO", beneficio.Alcance);
        Assert.Equal(2000.00m, beneficio.MontoPeriodo);
        Assert.Equal("USD", beneficio.Moneda);
        Assert.Equal("ACTIVA", beneficio.Estado);
    }

    [Fact]
    public async Task Reintenta_Hasta_Dos_Veces_En_Error_Transitorio_5xx_Y_Se_Recupera()
    {
        var intentos = 0;
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            intentos++;
            if (intentos < 3)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"tieneBecaActiva":false,"consultadoEnUtc":"2026-10-01T14:00:00Z","beneficios":[]}""",
                    Encoding.UTF8,
                    "application/json")
            });
        });

        var circuito = new EstadoCircuitoBeneficiosS4();
        var cliente = new ConsultaBeneficiosPersonaHttp(
            new HttpClient(handler),
            CrearConfiguracion(),
            new HttpContextAccessor(),
            circuito);

        var resultado = await cliente.ConsultarBeneficiosVigentesAsync(Guid.NewGuid(), "2026-2");

        Assert.Equal(3, intentos);
        Assert.False(resultado.TieneBecaActiva);
        Assert.False(circuito.EstaAbierto());
    }

    [Fact]
    public async Task Falla_Cerrado_FailClosed_Y_Abre_Circuito_Tras_Tres_Fallos_Consecutivos()
    {
        var tiempo = new RelojFakeTimeProvider(new DateTimeOffset(2026, 10, 1, 14, 0, 0, TimeSpan.Zero));
        var llamadasHttp = 0;
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            llamadasHttp++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        });

        var circuito = new EstadoCircuitoBeneficiosS4(tiempo);
        var cliente = new ConsultaBeneficiosPersonaHttp(
            new HttpClient(handler),
            CrearConfiguracion(),
            new HttpContextAccessor(),
            circuito);

        // 3 fallos consecutivos (cada uno intenta 1 + 2 reintentos = 3 llamadas HTTP)
        for (var i = 0; i < 3; i++)
        {
            var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
                cliente.ConsultarBeneficiosVigentesAsync(Guid.NewGuid(), "2026-2"));
            Assert.Equal(ConsultaBeneficiosPersonaHttp.CodigoServicioNoDisponible, ex.Codigo);
        }

        Assert.Equal(9, llamadasHttp);
        Assert.True(circuito.EstaAbierto());

        // Con circuito abierto NO realiza llamadas HTTP y falla cerrado de inmediato
        var exCircuito = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            cliente.ConsultarBeneficiosVigentesAsync(Guid.NewGuid(), "2026-2"));
        Assert.Equal(ConsultaBeneficiosPersonaHttp.CodigoServicioNoDisponible, exCircuito.Codigo);
        Assert.Equal(9, llamadasHttp);

        // Pasados 15 segundos el circuito vuelve a cerrarse
        tiempo.Avanzar(TimeSpan.FromSeconds(16));
        Assert.False(circuito.EstaAbierto());
    }

    [Fact]
    public async Task Error_4xx_No_Reintenta_Y_Falla_Cerrado()
    {
        var llamadas = 0;
        var handler = new FakeHttpMessageHandler((_, _) =>
        {
            llamadas++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
        });

        var cliente = new ConsultaBeneficiosPersonaHttp(
            new HttpClient(handler),
            CrearConfiguracion(),
            new HttpContextAccessor(),
            new EstadoCircuitoBeneficiosS4());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            cliente.ConsultarBeneficiosVigentesAsync(Guid.NewGuid(), "2026-2"));

        Assert.Equal(ConsultaBeneficiosPersonaHttp.CodigoServicioNoDisponible, ex.Codigo);
        Assert.Equal(1, llamadas);
    }

    [Fact]
    public async Task Sin_BaseUrl_Configurada_Falla_Cerrado()
    {
        var handler = new FakeHttpMessageHandler((_, _) =>
            throw new InvalidOperationException("No debería invocar HttpClient sin BaseUrl."));

        var cliente = new ConsultaBeneficiosPersonaHttp(
            new HttpClient(handler),
            CrearConfiguracion(baseUrl: ""),
            new HttpContextAccessor(),
            new EstadoCircuitoBeneficiosS4());

        var ex = await Assert.ThrowsAsync<ExcepcionDeDominio>(() =>
            cliente.ConsultarBeneficiosVigentesAsync(Guid.NewGuid(), "2026-2"));

        Assert.Equal(ConsultaBeneficiosPersonaHttp.CodigoServicioNoDisponible, ex.Codigo);
    }

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _responder;

        public FakeHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
            => _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _responder(request, cancellationToken);
    }

    private sealed class RelojFakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public RelojFakeTimeProvider(DateTimeOffset inicial) => _utcNow = inicial;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Avanzar(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }
}
