using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReporteInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.ReporteInstitucional;

/// <summary>Rutas del reporte consolidado institucional con el adaptador en memoria (RF-34, tareas 5.1 y 5.2).</summary>
public sealed class ReporteInstitucionalApiTests
{
    private const string Ruta = "/api/v1/reportes/institucional";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset T0 = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Escenario1_DireccionVeLaVistaGeneral()
    {
        await using var factory = new ReporteInstitucionalApiFactory();
        var programaA = Guid.NewGuid();
        var programaB = Guid.NewGuid();
        var postulaciones = Enumerable.Range(0, 120)
            .Select(i => new HechoPostulacion(Guid.NewGuid(), Guid.NewGuid(), i % 2 == 0 ? programaA : programaB, "2026-1", Guid.NewGuid(), "Medicina", T0))
            .ToList();
        var becas = postulaciones.Take(30)
            .Select(p => new HechoBeca(Guid.NewGuid(), p.PostulanteId, p.ProgramaId, p.PostulacionId, null,
                [new TransicionBeca("2026-1", EstadoBecaProyectado.Activa, T0, Guid.NewGuid())]))
            .ToList();
        var pagos = becas.Take(24).Select(b => new HechoPago(Guid.NewGuid(), b.BecaId, b.ProgramaId, "2026-1", 500m, "USD", true, null)).ToList();
        var aportes = new[] { new HechoAporte(Guid.NewGuid(), programaA, "2026-1", 30_000m, "USD"), new HechoAporte(Guid.NewGuid(), programaB, "2026-1", 20_000m, "USD") };
        factory.Services.GetRequiredService<ConsolidadoInstitucionalEnMemoria>()
            .Sembrar(new DatosConsolidado(postulaciones, becas, pagos, aportes, "2026-1"), ["2026-1"]);
        using var client = factory.CreateClient();

        var r = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "DIRECCION"));
        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        var solicitud = await r.Content.ReadFromJsonAsync<ReporteInstitucionalDto>(Web);
        var listo = await ProcesadorReportesInstitucionalesTests.EsperarEstadoAsync(client, solicitud!.SolicitudId, "LISTO");

        Assert.Equal(120, listo.Cifras!.TotalPostulantes);
        Assert.Equal(30, listo.Cifras.BecariosActivos);
        Assert.Equal(50_000m, Assert.Single(listo.Cifras.PresupuestoGestionado!).Monto);
        Assert.Equal(12_000m, Assert.Single(listo.Cifras.PresupuestoDesembolsado!).Monto);
    }

    [Fact]
    public async Task Escenario7_CoordinadoraRecibeAccesoDenegadoSinCifras()
    {
        await using var factory = new ReporteInstitucionalApiFactory();
        using var client = factory.CreateClient();

        var solicitar = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "COORDINADOR", new { desglose = "NINGUNO" }));
        Assert.Equal(HttpStatusCode.Forbidden, solicitar.StatusCode);
        var problema = await solicitar.Content.ReadFromJsonAsync<ProblemDetails>(Web);
        Assert.Equal(PoliticaAutorizacionInstitucional.MensajeAccesoDenegado, problema!.Detail);

        var deDireccion = await (await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "DIRECCION")))
            .Content.ReadFromJsonAsync<ReporteInstitucionalDto>(Web);
        var consultar = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Get, $"{Ruta}/{deDireccion!.SolicitudId}", "COORDINADOR"));
        Assert.Equal(HttpStatusCode.Forbidden, consultar.StatusCode);
        Assert.DoesNotContain("totalPostulantes", await consultar.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Escenario8_PeriodoQueNoExisteEnElCalendario_404SinCifras()
    {
        await using var factory = new ReporteInstitucionalApiFactory();
        factory.Services.GetRequiredService<ConsolidadoInstitucionalEnMemoria>().Sembrar(DatosConsolidado.Vacios, ["2026-1", "2026-2"]);
        using var client = factory.CreateClient();

        var r = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "DIRECCION", new { desglose = "PERIODO", valor = "2028-1" }));

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        var problema = await r.Content.ReadFromJsonAsync<ProblemDetails>(Web);
        Assert.Equal("El periodo 2028-1 no existe en el calendario académico.", problema!.Detail);
        Assert.Equal("PERIODO_INEXISTENTE", ((JsonElement)problema.Extensions["code"]!).GetString());
    }

    [Fact]
    public async Task Escenario10_ReporteEnPreparacion_SeIndicaYLaPlataformaSigueRespondiendo()
    {
        var bloqueada = new ProyeccionBloqueada();
        await using var factory = new ReporteInstitucionalApiFactory(proyeccionOverride: bloqueada);
        using var client = factory.CreateClient();

        var r = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "DIRECCION"));
        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        var solicitud = await r.Content.ReadFromJsonAsync<ReporteInstitucionalDto>(Web);
        Assert.Equal("PREPARANDO", solicitud!.Estado);
        Assert.Equal("El reporte se está preparando.", solicitud.Mensaje);
        await bloqueada.CalculoIniciado.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var otraPantalla = await client.GetAsync("/health");
        var consulta = await (await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Get, $"{Ruta}/{solicitud.SolicitudId}", "DIRECCION")))
            .Content.ReadFromJsonAsync<ReporteInstitucionalDto>(Web);

        Assert.Equal(HttpStatusCode.OK, otraPantalla.StatusCode);
        Assert.Equal("El reporte se está preparando.", consulta!.Mensaje);

        bloqueada.Liberar();
        await ProcesadorReportesInstitucionalesTests.EsperarEstadoAsync(client, solicitud.SolicitudId, "LISTO");
    }

    [Fact]
    public async Task Escenario3_MientrasSeGeneraElReporte_OtrasOperacionesDeS6SeCompletanSinEsperar()
    {
        var bloqueada = new ProyeccionBloqueada();
        await using var factory = new ReporteInstitucionalApiFactory(proyeccionOverride: bloqueada);
        using var client = factory.CreateClient();

        await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "DIRECCION"));
        await bloqueada.CalculoIniciado.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var cronometro = Stopwatch.StartNew();
        var escritura = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(
            HttpMethod.Post, "/api/v1/consentimientos-donantes", "BECARIO",
            new RegistrarConsentimientoRequest(Guid.NewGuid(), true)));
        var otroReporte = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "DIRECCION"));
        cronometro.Stop();

        Assert.Equal(HttpStatusCode.OK, escritura.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, otroReporte.StatusCode);
        Assert.True(cronometro.Elapsed < TimeSpan.FromSeconds(5), $"Las operaciones tardaron {cronometro.Elapsed}.");
        Assert.False(bloqueada.Liberado);

        bloqueada.Liberar();
    }

    [Fact]
    public async Task SinMongoConfigurado_S6Arranca_YElReporteRespondeServicioNoDisponible()
    {
        await using var factory = new ReporteInstitucionalApiFactory(lecturaEnMemoria: false);
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);

        var solicitar = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "DIRECCION", new { desglose = "NINGUNO" }));
        var solicitarPeriodo = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "DIRECCION", new { desglose = "PERIODO", valor = "2026-1" }));
        var consultar = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Get, $"{Ruta}/{Guid.NewGuid()}", "DIRECCION"));

        foreach (var respuesta in new[] { solicitar, solicitarPeriodo, consultar })
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, respuesta.StatusCode);
            var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>(Web);
            Assert.Equal("La información no está disponible en este momento. Intenta más tarde.", problema!.Detail);
            Assert.Equal("LECTURA_NO_DISPONIBLE", ((JsonElement)problema.Extensions["code"]!).GetString());
        }

        // La autorización se sigue aplicando antes: otro rol recibe 403, no 503.
        var coordinadora = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, Ruta, "COORDINADOR"));
        Assert.Equal(HttpStatusCode.Forbidden, coordinadora.StatusCode);
    }

    /// <summary>Lectura que se queda calculando hasta que la prueba la libera (worker bloqueado).</summary>
    private sealed class ProyeccionBloqueada : IProyeccionConsolidadoInstitucional
    {
        private readonly TaskCompletionSource _liberar = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource CalculoIniciado { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool Liberado => _liberar.Task.IsCompleted;

        public void Liberar() => _liberar.TrySetResult();

        public Task<bool> ExistePeriodoAsync(string codigoPeriodo, CancellationToken ct = default) => Task.FromResult(true);

        public async Task<DatosConsolidado> CargarHechosAsync(CriterioDesglose criterio, CancellationToken ct = default)
        {
            CalculoIniciado.TrySetResult();
            await _liberar.Task.WaitAsync(ct);
            return DatosConsolidado.Vacios;
        }
    }
}
