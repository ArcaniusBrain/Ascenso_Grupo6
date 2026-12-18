using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Contracts.Eventos;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReporteInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.IntegrationTests.LecturaMongo;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.ReporteInstitucional;

/// <summary>
/// Extremo a extremo en S6 (tarea 7.1): eventos simulados → proyector → MongoDB → solicitud → worker → cifras.
/// </summary>
[Collection(ColeccionMongoLectura.Nombre)]
public sealed class ReporteInstitucionalExtremoAExtremoTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset Inicio2026_1 = new(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Inicio2026_2 = new(2026, 7, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly MongoLecturaFixture _mongo;

    public ReporteInstitucionalExtremoAExtremoTests(MongoLecturaFixture mongo) => _mongo = mongo;

    [Fact]
    public async Task Escenario1_VistaGeneral_DesdeEventos()
    {
        await using var factory = CrearFactory();
        using var client = factory.CreateClient();
        var programaA = Guid.NewGuid();
        var programaB = Guid.NewGuid();

        await Publicar(factory, "PeriodoMarcadoActual.v1", new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-1", null), Inicio2026_1);
        var becas = new List<(Guid BecaId, Guid ProgramaId)>();
        for (var i = 0; i < 120; i++)
        {
            var programa = i % 2 == 0 ? programaA : programaB;
            var postulacion = new PostulacionRecibidaV1(Guid.NewGuid(), Guid.NewGuid(), programa, Guid.NewGuid(), "2026-1", Guid.NewGuid(), "Medicina", Inicio2026_1);
            await Publicar(factory, "PostulacionRecibida.v1", postulacion, Inicio2026_1);
            if (i < 30)
            {
                var becaId = Guid.NewGuid();
                becas.Add((becaId, programa));
                await Publicar(factory, "BecaActivada.v1",
                    new BecaActivadaV1(becaId, postulacion.PostulanteId, programa, "2026-1", null, postulacion.PostulacionId), Inicio2026_1.AddDays(1));
            }
        }

        await Publicar(factory, "AporteRegistrado.v1", new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "Donante A", programaA, "2026-1", 30_000m, "USD", Inicio2026_1), Inicio2026_1);
        await Publicar(factory, "AporteRegistrado.v1", new AporteRegistradoV1(Guid.NewGuid(), Guid.NewGuid(), "Donante B", programaB, "2026-1", 20_000m, "USD", Inicio2026_1), Inicio2026_1);
        foreach (var (becaId, programa) in becas.Take(24))
        {
            await Publicar(factory, "PagoConfirmado.v1",
                new PagoConfirmadoV1(becaId, programa, Guid.NewGuid(), Guid.NewGuid(), 500m, "USD", "Becario", new DateOnly(2026, 2, 1), "2026-1"), Inicio2026_1.AddDays(20));
        }

        // Escenario 2: un pago fallido no suma.
        var fallido = new PagoConfirmadoV1(becas[0].BecaId, becas[0].ProgramaId, Guid.NewGuid(), Guid.NewGuid(), 500m, "USD", "Becario", new DateOnly(2026, 2, 2), "2026-1");
        await Publicar(factory, "PagoConfirmado.v1", fallido, Inicio2026_1.AddDays(21));
        await Publicar(factory, "PagoFallido.v1", new PagoFallidoV1(fallido.BecaId, fallido.DesembolsoId, fallido.PagoId, "Marcado como fallido", "2026-1"), Inicio2026_1.AddDays(22));

        var r = await Generar(client, new { desglose = "NINGUNO" });

        Assert.Equal(120, r.Cifras!.TotalPostulantes);
        Assert.Equal(30, r.Cifras.BecariosActivos);
        Assert.Equal(50_000m, Assert.Single(r.Cifras.PresupuestoGestionado!).Monto);
        Assert.Equal(12_000m, Assert.Single(r.Cifras.PresupuestoDesembolsado!).Monto);
    }

    [Fact]
    public async Task Escenarios4y5_DesglosePorPeriodoYPorUniversidad_DesdeEventos()
    {
        await using var factory = CrearFactory();
        using var client = factory.CreateClient();
        var ucab = Guid.NewGuid();
        var otra = Guid.NewGuid();

        await Publicar(factory, "PeriodoAbierto.v1", new PeriodoAbiertoV1(Guid.NewGuid(), "2026-1", Inicio2026_1), Inicio2026_1);
        await Publicar(factory, "PeriodoAbierto.v1", new PeriodoAbiertoV1(Guid.NewGuid(), "2026-2", Inicio2026_1), Inicio2026_1);
        await Publicar(factory, "PeriodoMarcadoActual.v1", new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-2", "2026-1"), Inicio2026_2);

        for (var i = 0; i < 80; i++)
        {
            await Publicar(factory, "PostulacionRecibida.v1",
                new PostulacionRecibidaV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-1", otra, "Derecho", Inicio2026_1), Inicio2026_1);
        }

        for (var i = 0; i < 120; i++)
        {
            var universidad = i < 20 ? ucab : otra;
            var postulacion = new PostulacionRecibidaV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-2", universidad, "Derecho", Inicio2026_2);
            await Publicar(factory, "PostulacionRecibida.v1", postulacion, Inicio2026_2);
            if (i < 30)
            {
                await Publicar(factory, "BecaActivada.v1",
                    new BecaActivadaV1(Guid.NewGuid(), postulacion.PostulanteId, postulacion.ProgramaId, "2026-2", universidad, postulacion.PostulacionId), Inicio2026_2.AddDays(1));
            }
        }

        var porPeriodo = await Generar(client, new { desglose = "PERIODO", valor = "2026-1" });
        var porUniversidad = await Generar(client, new { desglose = "UNIVERSIDAD", valor = ucab.ToString() });

        Assert.Equal(80, porPeriodo.Cifras!.TotalPostulantes);
        Assert.Equal(20, porUniversidad.Cifras!.BecariosActivos);
    }

    [Fact]
    public async Task Escenarios11y12_InactivasNoCuentan_YLaReactivadaCuentaDeNuevo_DesdeEventos()
    {
        await using var factory = CrearFactory();
        using var client = factory.CreateClient();
        var programa = Guid.NewGuid();

        await Publicar(factory, "PeriodoMarcadoActual.v1", new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-1", null), Inicio2026_1);
        await Publicar(factory, "PeriodoMarcadoActual.v1", new PeriodoMarcadoActualV1(Guid.NewGuid(), "2026-2", "2026-1"), Inicio2026_2);

        for (var i = 0; i < 25; i++)
        {
            await Publicar(factory, "BecaActivada.v1", new BecaActivadaV1(Guid.NewGuid(), Guid.NewGuid(), programa, "2026-2"), Inicio2026_2.AddDays(1));
        }

        for (var i = 0; i < 5; i++)
        {
            var becaId = Guid.NewGuid();
            var persona = Guid.NewGuid();
            await Publicar(factory, "BecaActivada.v1", new BecaActivadaV1(becaId, persona, programa, "2026-1"), Inicio2026_1.AddDays(1));
            await Publicar(factory, "BecaInactivada.v1", new BecaInactivadaV1(becaId, persona, programa, "NO_RENOVADA", "2026-2"), Inicio2026_2.AddDays(2));
        }

        var reactivada = Guid.NewGuid();
        var personaReactivada = Guid.NewGuid();
        await Publicar(factory, "BecaActivada.v1", new BecaActivadaV1(reactivada, personaReactivada, programa, "2025-2"), Inicio2026_1.AddDays(-30));
        await Publicar(factory, "BecaInactivada.v1", new BecaInactivadaV1(reactivada, personaReactivada, programa, "NO_RENOVADA", "2026-1"), Inicio2026_1.AddDays(2));
        await Publicar(factory, "BecaActivada.v1", new BecaActivadaV1(reactivada, personaReactivada, programa, "2026-2"), Inicio2026_2.AddDays(3));

        var en2026_2 = await Generar(client, new { desglose = "PERIODO", valor = "2026-2" });

        // 25 Activa + la reactivada = 26; las 5 Inactiva no suman (Escenarios 11 y 12).
        Assert.Equal(26, en2026_2.Cifras!.BecariosActivos);
    }

    private ReporteInstitucionalApiFactory CrearFactory() =>
        new(_mongo.ConnectionString, $"e2e_{Guid.NewGuid():N}");

    private static async Task Publicar<T>(ReporteInstitucionalApiFactory factory, string tipo, T evento, DateTimeOffset ocurrido)
    {
        using var scope = factory.Services.CreateScope();
        var proyector = scope.ServiceProvider.GetRequiredService<ProyectorConsolidadoInstitucional>();
        await proyector.ProcesarEventoAsync(Guid.NewGuid(), tipo, JsonSerializer.Serialize(evento, Web), ocurrido);
    }

    private static async Task<ReporteInstitucionalDto> Generar(HttpClient client, object cuerpo)
    {
        var r = await client.SendAsync(ReporteInstitucionalApiFactory.Solicitud(HttpMethod.Post, "/api/v1/reportes/institucional", "DIRECCION", cuerpo));
        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        var solicitud = await r.Content.ReadFromJsonAsync<ReporteInstitucionalDto>(Web);
        return await ProcesadorReportesInstitucionalesTests.EsperarEstadoAsync(client, solicitud!.SolicitudId, "LISTO");
    }
}
