using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReporteInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.ReporteInstitucional;

/// <summary>Cola y worker del consolidado institucional (RF-34, tarea 4.5).</summary>
[Collection(ColeccionMongoLectura.Nombre)]
public sealed class ProcesadorReportesInstitucionalesTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly MongoLecturaFixture _mongo;

    public ProcesadorReportesInstitucionalesTests(MongoLecturaFixture mongo) => _mongo = mongo;

    [Fact]
    public async Task Worker_LlevaUnaSolicitudDePreparandoALista()
    {
        await using var factory = new ReporteInstitucionalApiFactory();
        using var client = factory.CreateClient();

        var respuesta = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/reportes/institucional", "DIRECCION", new { desglose = "NINGUNO" }));
        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        var solicitud = await respuesta.Content.ReadFromJsonAsync<ReporteInstitucionalDto>(Web);

        var final = await EsperarEstadoAsync(client, solicitud!.SolicitudId, "LISTO");

        Assert.Equal(0, final.Cifras!.TotalPostulantes);
    }

    [Fact]
    public async Task Worker_AlReiniciar_VuelveAEncolarLasSolicitudesEnPreparacion()
    {
        var nombreBase = $"reinicio_{Guid.NewGuid():N}";
        var colecciones = new ColeccionesConsolidado(_mongo.Cliente.GetDatabase(nombreBase));
        var pendiente = new SolicitudReporteInstitucional(Guid.NewGuid(), TipoDesglose.NINGUNO, null, Guid.NewGuid(),
            EstadoSolicitudInstitucional.PREPARANDO, MensajesConsolidado.ReportePreparando, DateTimeOffset.UtcNow, null, null);
        await new ProyeccionConsolidadoMongo(colecciones).GuardarAsync(pendiente);

        await using var factory = new ReporteInstitucionalApiFactory(_mongo.ConnectionString, nombreBase);
        using var client = factory.CreateClient();

        var final = await EsperarEstadoAsync(client, pendiente.Id, "LISTO");
        Assert.NotNull(final.Cifras);
    }

    internal static async Task<ReporteInstitucionalDto> EsperarEstadoAsync(HttpClient client, Guid solicitudId, string estado)
    {
        ReporteInstitucionalDto? dto = null;
        for (var intento = 0; intento < 100; intento++)
        {
            var r = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(
                HttpMethod.Get, $"/api/v1/reportes/institucional/{solicitudId}", "DIRECCION"));
            dto = await r.Content.ReadFromJsonAsync<ReporteInstitucionalDto>(Web);
            if (dto?.Estado == estado)
            {
                return dto;
            }

            await Task.Delay(100);
        }

        throw new Xunit.Sdk.XunitException($"La solicitud {solicitudId} no llegó a {estado}; último estado: {dto?.Estado}.");
    }
}
