using System.Net;
using System.Reflection;
using Ascenso.S5.SeguimientoAcademico.Api.Controllers;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.IntegrationTests;

/// <summary>Arranque de S5, siembra de desarrollo (tarea 5.5) y ausencia de verbos de modificación (tarea 6.2).</summary>
public sealed class ArranqueS5Tests
{
    [Fact]
    public async Task S5_ArrancaConLaConfiguracionVacia()
    {
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Production"));

        var respuesta = await factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public async Task Sembrador_SoloCorreEnDevelopment(string entorno, bool debeSembrar)
    {
        await using var bd = await BaseDatosPrueba.CrearAsync();
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(entorno);
            // RF-25: condiciones de permanencia de un programa configurado antes de que S2 publicara el evento.
            builder.UseSetting("SembradoDesarrollo:Condiciones:0:ProgramaId", Datos.BecasIngenieria.ToString());
            builder.UseSetting("SembradoDesarrollo:Condiciones:0:PromedioMinimo", "14");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<SeguimientoDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<SeguimientoDbContext>>();
                services.AddDbContext<SeguimientoDbContext>(options => bd.ConfigurarOpciones(options));
            });
        });

        _ = factory.CreateClient();

        await using var db = bd.CrearContexto();
        var periodos = await db.ReferenciasPeriodos.CountAsync();
        Assert.Equal(debeSembrar, periodos > 0);
        var condiciones = await db.ReferenciasCondicionesPrograma.CountAsync();
        Assert.Equal(debeSembrar, condiciones > 0);
    }

    [Fact]
    public void HU24_2_E5_LaApiNoExponeVerbosDeModificacionSobreReportes()
    {
        var verbos = typeof(ReportesAcademicosController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .SelectMany(m => m.GetCustomAttributes<HttpMethodAttribute>())
            .SelectMany(a => a.HttpMethods)
            .Distinct()
            .ToList();

        Assert.Equal(["POST", "GET"], verbos);
        Assert.DoesNotContain(verbos, v => v is "PUT" or "PATCH" or "DELETE");
    }
}
