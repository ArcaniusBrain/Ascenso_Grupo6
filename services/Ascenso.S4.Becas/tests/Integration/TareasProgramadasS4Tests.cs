using System.Net;
using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.CasosDeUso.Pausas;
using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
using Ascenso.S4.Becas.Infrastructure.TareasProgramadas;
using Hangfire;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Ascenso.S4.Becas.IntegrationTests;

/// <summary>Arranque de S4 con la configuración de Hangfire (HU-21.3, lámina de decisiones obligatorias).</summary>
public sealed class TareasProgramadasS4Tests
{
    [Fact]
    public async Task ConHangfireDesactivado_S4ArrancaSinServidorDeTareas()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("Hangfire:Habilitado", "false"));

        using var client = factory.CreateClient();
        var resp = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Null(factory.Services.GetService<IRecurringJobManager>());

        using var scope = factory.Services.CreateScope();
        Assert.NotNull(scope.ServiceProvider.GetService<VigilarRevisionesSuspensionJob>());
        Assert.NotNull(scope.ServiceProvider.GetService<VigilarPausasJob>());
        Assert.Equal("s4-vencimiento-pausas", TareasProgramadasS4.IdVencimientoPausas);
        Assert.Equal("0 * * * *", new OpcionesTareasProgramadasS4().CronVencimientoPausas);
        Assert.NotNull(scope.ServiceProvider.GetService<ProcesarCierreVentanasRenovacionJob>());
    }

    [Fact]
    public void CierreDeVentanasDeRenovacion_TieneSuTareaConCronCadaCincoMinutos()
    {
        Assert.Equal("s4-cierre-ventanas-renovacion", TareasProgramadasS4.IdCierreVentanasRenovacion);
        Assert.Equal("*/5 * * * *", new OpcionesTareasProgramadasS4().CronCierreVentanasRenovacion);
    }

    [Fact]
    public async Task SinCadenaDeConexion_S4ArrancaSinServidorDeTareasAunqueEsteHabilitado()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Hangfire:Habilitado", "true");
                builder.UseSetting("ConnectionStrings:BecasDb", string.Empty);
            });

        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.Null(factory.Services.GetService<IRecurringJobManager>());
    }
}
