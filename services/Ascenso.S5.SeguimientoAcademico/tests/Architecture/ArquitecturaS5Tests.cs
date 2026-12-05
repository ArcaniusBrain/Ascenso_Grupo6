using System.Reflection;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Xunit;

namespace Ascenso.S5.SeguimientoAcademico.ArchitectureTests;

/// <summary>Reglas de dependencias de S5 (ADR-01, ADR-04), mismo molde que S4.</summary>
public sealed class ArquitecturaS5Tests
{
    private const string Prefijo = "Ascenso.S5.SeguimientoAcademico";

    private static readonly string[] PrefijosInfraestructuraProhibidos =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "MassTransit",
        "MongoDB",
        "Firebase",
        "Google.Cloud",
        "Npgsql",
        "RabbitMQ",
        "Hangfire"
    ];

    [Fact]
    public void Domain_NoReferenciaInfraestructuraNiCapasSuperiores()
    {
        var referencias = ObtenerReferencias(typeof(ReporteAcademico).Assembly);

        foreach (var prohibido in PrefijosInfraestructuraProhibidos)
        {
            Assert.DoesNotContain(referencias, r => r.StartsWith(prohibido, StringComparison.OrdinalIgnoreCase));
        }

        Assert.DoesNotContain(referencias, r => r.StartsWith($"{Prefijo}.Application", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith($"{Prefijo}.Infrastructure", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith($"{Prefijo}.Api", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Domain_NoReferenciaContratosNiMensajeria()
    {
        var referencias = ObtenerReferencias(typeof(ReporteAcademico).Assembly);

        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.Contracts", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.Messaging", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Application_NoReferenciaInfrastructureNiApiNiInfraestructura()
    {
        var referencias = ObtenerReferencias(Assembly.Load($"{Prefijo}.Application"));

        foreach (var prohibido in PrefijosInfraestructuraProhibidos)
        {
            Assert.DoesNotContain(referencias, r => r.StartsWith(prohibido, StringComparison.OrdinalIgnoreCase));
        }

        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.Messaging", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith($"{Prefijo}.Infrastructure", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith($"{Prefijo}.Api", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Application_NoUsaHttp()
    {
        // S5 no tiene llamadas síncronas en la lista cerrada del ADR-02.
        var referencias = ObtenerReferencias(Assembly.Load($"{Prefijo}.Application"));

        Assert.DoesNotContain(referencias, r => r.StartsWith("System.Net.Http", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith("Microsoft.Extensions.Http", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Infrastructure_NoReferenciaApi()
    {
        var referencias = ObtenerReferencias(Assembly.Load($"{Prefijo}.Infrastructure"));

        Assert.DoesNotContain(referencias, r => r.StartsWith($"{Prefijo}.Api", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Domain_RepositoriosVivenEnDomainRepositorios()
    {
        var repositorios = typeof(ReporteAcademico).Assembly.GetTypes().Where(EsInterfazRepositorio).ToArray();

        Assert.NotEmpty(repositorios);
        Assert.All(repositorios, t => Assert.Equal($"{Prefijo}.Domain.Repositorios", t.Namespace));
    }

    [Fact]
    public void Domain_RepositorioDeReportesEsAppendOnly()
    {
        // HU-24.2 Escenario 5: ningún reporte se edita ni elimina.
        var metodos = typeof(ReporteAcademico).Assembly
            .GetType($"{Prefijo}.Domain.Repositorios.IReporteAcademicoRepository", throwOnError: true)!
            .GetMethods()
            .Select(m => m.Name)
            .ToArray();

        Assert.DoesNotContain(metodos, n => n.Contains("Actualizar", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Eliminar", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Update", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Delete", StringComparison.OrdinalIgnoreCase)
            || n.Contains("Remove", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Application_InterfacesPublicasVivenEnPuertos()
    {
        var assembly = Assembly.Load($"{Prefijo}.Application");
        var interfaces = assembly.GetExportedTypes().Where(t => t.IsInterface).ToArray();

        Assert.NotEmpty(interfaces);
        Assert.All(interfaces, t => Assert.Equal($"{Prefijo}.Application.Puertos", t.Namespace));
        Assert.DoesNotContain(assembly.GetTypes(), EsInterfazRepositorio);
    }

    private static bool EsInterfazRepositorio(Type tipo) =>
        tipo.IsInterface && tipo.Name.StartsWith('I') && tipo.Name.EndsWith("Repository", StringComparison.Ordinal);

    private static string[] ObtenerReferencias(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
}
