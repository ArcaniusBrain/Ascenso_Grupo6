using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S3.PostulacionEvaluacion.ArchitectureTests;

/// <summary>
/// Pruebas automatizadas de arquitectura exigidas por la Clase 09 (láminas 31 y 39) y ADR-04 para S3.
/// </summary>
public sealed class ArquitecturaPostulacionEvaluacionTests
{
    private static readonly string[] DependenciasProhibidasEnDomain =
    [
        "Ascenso.S3.PostulacionEvaluacion.Application",
        "Ascenso.S3.PostulacionEvaluacion.Infrastructure",
        "Ascenso.S3.PostulacionEvaluacion.Api",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql",
        "MassTransit",
        "MongoDB",
        "Firebase",
        "Google.Cloud",
        "RabbitMQ",
        "Hangfire",
        "System.Net.Http"
    ];

    private static readonly string[] DependenciasProhibidasEnApplication =
    [
        "Ascenso.S3.PostulacionEvaluacion.Infrastructure",
        "Ascenso.S3.PostulacionEvaluacion.Api",
        "Ascenso.Messaging.Outbox",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql"
    ];

    [Fact]
    public void S3_Domain_No_Referencia_Tecnologia_Externa_Ni_Capas_Exteriores()
    {
        var referencias = typeof(CicloPostulacion).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        foreach (var prohibida in DependenciasProhibidasEnDomain)
        {
            Assert.DoesNotContain(referencias, r => r.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void S3_Application_No_Referencia_Infrastructure_Ni_Api()
    {
        var referencias = typeof(CrearCicloCommand).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        foreach (var prohibida in DependenciasProhibidasEnApplication)
        {
            Assert.DoesNotContain(referencias, r => r.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Todas_Las_Raices_De_S3_Heredan_RaizDeAgregado_Con_Version_Explicita()
    {
        var raicesEsperadas = new[]
        {
            typeof(CicloPostulacion),
            typeof(Postulante),
            typeof(Postulacion)
        };

        foreach (var raiz in raicesEsperadas)
        {
            Assert.True(
                raiz.BaseType == typeof(RaizDeAgregado<Guid>),
                $"{raiz.Name} debe heredar de RaizDeAgregado<Guid> (ADR-25).");
        }
    }
}
