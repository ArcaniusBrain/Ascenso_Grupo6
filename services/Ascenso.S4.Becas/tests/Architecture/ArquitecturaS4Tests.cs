using System.Reflection;
using Ascenso.S4.Becas.Domain.Agregados;
using Xunit;

namespace Ascenso.S4.Becas.ArchitectureTests;

public sealed class ArquitecturaS4Tests
{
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
        var referencias = ObtenerReferencias(typeof(Beca).Assembly);

        foreach (var prohibido in PrefijosInfraestructuraProhibidos)
        {
            Assert.DoesNotContain(referencias, r => r.StartsWith(prohibido, StringComparison.OrdinalIgnoreCase));
        }

        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.S4.Becas.Application", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.S4.Becas.Infrastructure", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.S4.Becas.Api", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Domain_NoReferenciaContratosNiMensajeria()
    {
        var referencias = ObtenerReferencias(typeof(Beca).Assembly);

        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.Contracts", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.Messaging", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Domain_SuspensionEsEntidadInternaDelAgregadoBeca()
    {
        Assert.True(typeof(Ascenso.SharedKernel.TiposBase.RaizDeAgregado<Guid>).IsAssignableFrom(typeof(Beca)));
        Assert.True(typeof(Ascenso.SharedKernel.TiposBase.Entidad<Guid>).IsAssignableFrom(typeof(Suspension)));
        Assert.False(typeof(Ascenso.SharedKernel.TiposBase.RaizDeAgregado<Guid>).IsAssignableFrom(typeof(Suspension)));
    }

    [Fact]
    public void Domain_DesembolsoEsEntidadInternaDelAgregadoBeca()
    {
        Assert.True(typeof(Ascenso.SharedKernel.TiposBase.Entidad<Guid>).IsAssignableFrom(typeof(Desembolso)));
        Assert.False(typeof(Ascenso.SharedKernel.TiposBase.RaizDeAgregado<Guid>).IsAssignableFrom(typeof(Desembolso)));
    }

    [Fact]
    public void Domain_PagoEsEntidadInternaDelAgregadoBeca()
    {
        Assert.True(typeof(Ascenso.SharedKernel.TiposBase.Entidad<Guid>).IsAssignableFrom(typeof(Pago)));
        Assert.False(typeof(Ascenso.SharedKernel.TiposBase.RaizDeAgregado<Guid>).IsAssignableFrom(typeof(Pago)));
    }

    [Fact]
    public void Domain_DatosPagoEsRaizDeAgregadoYConsultaDatosPagoEsEntidadInterna()
    {
        Assert.True(typeof(Ascenso.SharedKernel.TiposBase.RaizDeAgregado<Guid>).IsAssignableFrom(typeof(DatosPago)));
        Assert.True(typeof(Ascenso.SharedKernel.TiposBase.Entidad<Guid>).IsAssignableFrom(typeof(ConsultaDatosPago)));
        Assert.False(typeof(Ascenso.SharedKernel.TiposBase.RaizDeAgregado<Guid>).IsAssignableFrom(typeof(ConsultaDatosPago)));
    }

    [Fact]
    public void Application_NoReferenciaMensajeriaOutbox()
    {
        var assembly = Assembly.Load("Ascenso.S4.Becas.Application");
        var referencias = ObtenerReferencias(assembly);

        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.Messaging", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Application_NoUsaHttpParaHablarConS1()
    {
        // La llamada S4 -> S1 (OTP) vive detrás del puerto IValidadorOtp; el adaptador HTTP está en Infrastructure.
        var assembly = Assembly.Load("Ascenso.S4.Becas.Application");
        var referencias = ObtenerReferencias(assembly);

        Assert.DoesNotContain(referencias, r => r.StartsWith("System.Net.Http", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith("Microsoft.Extensions.Http", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Application_NoReferenciaInfrastructureNiApiNiInfraestructura()
    {
        var assembly = Assembly.Load("Ascenso.S4.Becas.Application");
        var referencias = ObtenerReferencias(assembly);

        foreach (var prohibido in PrefijosInfraestructuraProhibidos)
        {
            Assert.DoesNotContain(referencias, r => r.StartsWith(prohibido, StringComparison.OrdinalIgnoreCase));
        }

        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.S4.Becas.Infrastructure", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.S4.Becas.Api", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Infrastructure_NoReferenciaApi()
    {
        var assembly = Assembly.Load("Ascenso.S4.Becas.Infrastructure");
        var referencias = ObtenerReferencias(assembly);

        Assert.DoesNotContain(referencias, r => r.StartsWith("Ascenso.S4.Becas.Api", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Domain_RepositoriosVivenEnDomainRepositorios()
    {
        // Molde común de servicios (S2, S3): los repositorios de agregado son interfaces del dominio.
        var repositorios = typeof(Beca).Assembly.GetTypes().Where(EsInterfazRepositorio).ToArray();

        Assert.NotEmpty(repositorios);
        Assert.All(repositorios, t => Assert.Equal("Ascenso.S4.Becas.Domain.Repositorios", t.Namespace));
    }

    [Fact]
    public void Application_NoDeclaraRepositorios()
    {
        var assembly = Assembly.Load("Ascenso.S4.Becas.Application");

        Assert.DoesNotContain(assembly.GetTypes(), EsInterfazRepositorio);
    }

    [Fact]
    public void Application_InterfacesPublicasVivenEnPuertos()
    {
        // Puertos de salida de Application (ADR-04): se concentran en Application.Puertos, no junto a los casos de uso.
        var assembly = Assembly.Load("Ascenso.S4.Becas.Application");
        var interfaces = assembly.GetExportedTypes().Where(t => t.IsInterface).ToArray();

        Assert.NotEmpty(interfaces);
        Assert.All(interfaces, t => Assert.Equal("Ascenso.S4.Becas.Application.Puertos", t.Namespace));
    }

    [Fact]
    public void Application_CifradoDatosPagoViveDetrasDePuerto()
    {
        var assembly = Assembly.Load("Ascenso.S4.Becas.Application");
        var cifrador = assembly.GetExportedTypes().FirstOrDefault(t => t.Name == "ICifradorDatosPago");

        Assert.NotNull(cifrador);
        Assert.True(cifrador!.IsInterface);
        Assert.Equal("Ascenso.S4.Becas.Application.Puertos", cifrador.Namespace);
    }

    [Fact]
    public void Application_DobleBeneficioSoloDependeDePuertosYDominio()
    {
        // excluir-beca-revocada-del-doble-beneficio: el caso de uso no conoce RabbitMQ, EF Core ni Infrastructure;
        // el consumidor vive en Infrastructure/Mensajeria y solo le envía el command.
        const string espacio = "Ascenso.S4.Becas.Application.CasosDeUso.DobleBeneficio";
        var assembly = Assembly.Load("Ascenso.S4.Becas.Application");
        var tipos = assembly.GetTypes().Where(t => t.Namespace == espacio).ToArray();

        Assert.NotEmpty(tipos);

        var dependencias = tipos
            .SelectMany(t => t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .SelectMany(c => c.GetParameters().Select(p => p.ParameterType))
                .Concat(t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .Select(f => f.FieldType)))
            .Select(t => t.Namespace ?? string.Empty)
            .Distinct()
            .ToArray();

        foreach (var prohibido in PrefijosInfraestructuraProhibidos.Append("Ascenso.S4.Becas.Infrastructure"))
        {
            Assert.DoesNotContain(dependencias, d => d.StartsWith(prohibido, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static bool EsInterfazRepositorio(Type tipo) =>
        tipo.IsInterface && tipo.Name.StartsWith('I') && tipo.Name.EndsWith("Repository", StringComparison.Ordinal);

    private static string[] ObtenerReferencias(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToArray();
}
