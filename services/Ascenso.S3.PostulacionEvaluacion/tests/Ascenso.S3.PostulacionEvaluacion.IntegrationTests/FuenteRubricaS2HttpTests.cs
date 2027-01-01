using System.Net;
using System.Net.Http.Json;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.IntegrationTests;

/// <summary>
/// Pruebas de integración del cliente resiliente S3 -> S2 <see cref="FuenteRubricaS2Http"/> (RF-07 · HU-07.2).
/// </summary>
public sealed class FuenteRubricaS2HttpTests
{
    [Fact]
    public async Task FuenteRubricaS2Http_ObtieneRubricaVigente_ReintentaEn5xx_YDevuelveNullEn404OSinBaseUrl()
    {
        var programaId = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var criterio1 = Guid.NewGuid();
        var criterio2 = Guid.NewGuid();

        // 1. Sin BaseUrl configurada -> null (S3 responde 503 RUBRICA_NO_DISPONIBLE)
        var sinUrl = new FuenteRubricaS2Http(
            new HttpClient(new StubHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK))),
            new ConfigurationBuilder().Build(),
            new HttpContextAccessor(),
            new EstadoCircuitoCatalogoS2());
        Assert.Null(await sinUrl.VigenteAsync(programaId, cicloId, CancellationToken.None));

        // 2. Primer intento 503, segundo intento 200 OK con rúbrica válida de S2
        var intentos = 0;
        var handlerExito = new StubHandler((req, _) =>
        {
            intentos++;
            Assert.Equal($"/api/v1/programas/{programaId}/rubrica", req.RequestUri!.AbsolutePath);
            if (intentos == 1)
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    programaId,
                    version = 2,
                    metodoConsolidacion = "PROMEDIO",
                    umbralDiscrepancia = 20m,
                    criterios = new[]
                    {
                        new { id = criterio1, nombre = "Mérito académico", peso = 60m, minimo = 0m, maximo = 10m },
                        new { id = criterio2, nombre = "Ensayo", peso = 40m, minimo = 0m, maximo = 10m }
                    }
                })
            };
        });

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Integracion:S2:BaseUrl"] = "http://s2.local" })
            .Build();

        var clienteOk = new FuenteRubricaS2Http(
            new HttpClient(handlerExito),
            config,
            new HttpContextAccessor(),
            new EstadoCircuitoCatalogoS2());

        var rubrica = await clienteOk.VigenteAsync(programaId, cicloId, CancellationToken.None);
        Assert.NotNull(rubrica);
        Assert.Equal(2, intentos);
        Assert.Equal(cicloId, rubrica.CicloId);
        Assert.Equal(2, rubrica.Version);
        Assert.Equal("PROMEDIO", rubrica.Metodo);
        Assert.Equal(20m, rubrica.Umbral);
        Assert.Equal(2, rubrica.Criterios.Count);

        // 3. 404 NotFound -> devuelve null sin reintentar
        var intentos404 = 0;
        var cliente404 = new FuenteRubricaS2Http(
            new HttpClient(new StubHandler((_, _) =>
            {
                intentos404++;
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            })),
            config,
            new HttpContextAccessor(),
            new EstadoCircuitoCatalogoS2());

        Assert.Null(await cliente404.VigenteAsync(programaId, cicloId, CancellationToken.None));
        Assert.Equal(1, intentos404);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request, cancellationToken));
    }
}
