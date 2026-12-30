using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Consentimientos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Agregados;
using Ascenso.SharedKernel.TiposBase;
using Xunit;

namespace Ascenso.S6.ComunicacionesReporteria.ArchitectureTests;

/// <summary>
/// Pruebas automatizadas de arquitectura exigidas por la Clase 09 (láminas 31 y 39) y ADR-04 para S6.
/// </summary>
public sealed class ArquitecturaComunicacionesTests
{
    private static readonly string[] DependenciasProhibidasEnDomain =
    [
        "Ascenso.S6.ComunicacionesReporteria.Application",
        "Ascenso.S6.ComunicacionesReporteria.Infrastructure",
        "Ascenso.S6.ComunicacionesReporteria.Api",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql",
        "MassTransit",
        "MongoDB",
        "Firebase",
        "Google.Cloud",
        "RabbitMQ",
        "Hangfire",
        "System.Net.Http",
        "System.Net.Mail"
    ];

    private static readonly string[] DependenciasProhibidasEnApplication =
    [
        "Ascenso.S6.ComunicacionesReporteria.Infrastructure",
        "Ascenso.S6.ComunicacionesReporteria.Api",
        "Ascenso.Messaging.Outbox",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql",
        "MongoDB",
        "RabbitMQ"
    ];

    [Fact]
    public void S6_Domain_No_Referencia_Tecnologia_Externa_Ni_Capas_Exteriores()
    {
        var referencias = typeof(ConsentimientoDonante).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        foreach (var prohibida in DependenciasProhibidasEnDomain)
        {
            Assert.DoesNotContain(referencias, r => r.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void S6_Application_No_Referencia_Infrastructure_Ni_Api()
    {
        var referencias = typeof(RegistrarConsentimientoDonanteCommand).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();

        foreach (var prohibida in DependenciasProhibidasEnApplication)
        {
            Assert.DoesNotContain(referencias, r => r.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void LineaTiempo_Puertos_Y_Casos_De_Uso_No_Dependen_De_EfCore_RabbitMq_Ni_MongoDb()
    {
        // RF-28 · HU-28.1: el modelo de lectura linea_tiempo_beca se expone solo por puertos de Application.
        var prohibidas = new[] { "Microsoft.EntityFrameworkCore", "RabbitMQ", "MongoDB", "Npgsql" };
        var tipos = new[]
        {
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IConsultaLineaTiempo),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IProyeccionLineaTiempo),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.LineaTiempo.ObtenerLineaTiempoBecaHandler)
        };

        var referencias = typeof(RegistrarConsentimientoDonanteCommand).Assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name ?? string.Empty)
            .ToArray();
        foreach (var prohibida in prohibidas)
        {
            Assert.DoesNotContain(referencias, r => r.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
        }

        foreach (var tipo in tipos)
        {
            var dependencias = tipo.GetMethods()
                .SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType))
                .Concat(tipo.GetConstructors().SelectMany(c => c.GetParameters().Select(p => p.ParameterType)))
                .Select(t => t.Namespace ?? string.Empty);

            foreach (var prohibida in prohibidas)
            {
                Assert.DoesNotContain(dependencias, n => n.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
            }
        }

        // Ningún puerto de la línea de tiempo ofrece modificar ni eliminar eventos (HU-28.1 FA-5).
        var metodosConsulta = typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IConsultaLineaTiempo)
            .GetMethods().Select(m => m.Name);
        var metodosProyeccion = typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IProyeccionLineaTiempo)
            .GetMethods().Select(m => m.Name);
        Assert.DoesNotContain(metodosConsulta.Concat(metodosProyeccion),
            n => n.Contains("Eliminar", StringComparison.Ordinal)
                 || n.Contains("Borrar", StringComparison.Ordinal)
                 || n.Contains("Editar", StringComparison.Ordinal)
                 || n.Contains("Actualizar", StringComparison.Ordinal));
    }

    [Fact]
    public void EstadoFinanciero_Puertos_Y_Casos_De_Uso_No_Dependen_De_EfCore_RabbitMq_Ni_MongoDb()
    {
        // RF-23 · HU-23.1: el modelo de lectura estado_financiero se expone solo por puertos de Application.
        var prohibidas = new[] { "Microsoft.EntityFrameworkCore", "RabbitMQ", "MongoDB", "Npgsql" };
        var tipos = new[]
        {
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IConsultaEstadoFinanciero),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IProyeccionEstadoFinanciero),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IRepositorioExportacionesFinancieras),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IAlmacenamientoExportacionFinanciera),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.EstadoFinanciero.ConsultarEstadoFinancieroHandler)
        };

        foreach (var tipo in tipos)
        {
            var dependencias = tipo.GetMethods()
                .SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType))
                .Concat(tipo.GetConstructors().SelectMany(c => c.GetParameters().Select(p => p.ParameterType)))
                .Select(t => t.Namespace ?? string.Empty);

            foreach (var prohibida in prohibidas)
            {
                Assert.DoesNotContain(dependencias, n => n.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    [Fact]
    public void Auditoria_Puertos_Y_Casos_De_Uso_No_Dependen_De_EfCore_RabbitMq_Ni_MongoDb()
    {
        // RF-36 · HU-36.1: el modelo de lectura de auditoría se expone solo por puertos de Application.
        var prohibidas = new[] { "Microsoft.EntityFrameworkCore", "RabbitMQ", "MongoDB", "Npgsql" };
        var tipos = new[]
        {
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IConsultaAuditoriaDecisiones),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IProyeccionAuditoriaFondos),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IRepositorioExportacionesAuditoria),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IAlmacenamientoExportacionAuditoria),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Auditoria.SolicitarExportacionAuditoriaHandler),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Auditoria.GenerarExportacionAuditoriaHandler)
        };

        foreach (var tipo in tipos)
        {
            var dependencias = tipo.GetMethods()
                .SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType))
                .Concat(tipo.GetConstructors().SelectMany(c => c.GetParameters().Select(p => p.ParameterType)))
                .Select(t => t.Namespace ?? string.Empty);

            foreach (var prohibida in prohibidas)
            {
                Assert.DoesNotContain(dependencias, n => n.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
            }
        }

        // Ningún método de consulta de decisiones de auditoría puede editar ni eliminar registros (HU-36.1 Esc. 6, ADR-12).
        var metodosConsulta = typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IConsultaAuditoriaDecisiones)
            .GetMethods().Select(m => m.Name);
        Assert.DoesNotContain(metodosConsulta,
            n => n.Contains("Eliminar", StringComparison.Ordinal)
                 || n.Contains("Borrar", StringComparison.Ordinal)
                 || n.Contains("Editar", StringComparison.Ordinal)
                 || n.Contains("Actualizar", StringComparison.Ordinal)
                 || n.Contains("Modificar", StringComparison.Ordinal)
                 || n.Contains("Guardar", StringComparison.Ordinal)
                 || n.Contains("Insertar", StringComparison.Ordinal));
    }

    [Fact]
    public void Todas_Las_Raices_De_S6_Heredan_RaizDeAgregado_Con_Version_Explicita()
    {
        var raicesEsperadas = new[]
        {
            typeof(ConsentimientoDonante),
            typeof(SolicitudReporteImpacto),
            typeof(ConfiguracionNotificacionPrograma),
            typeof(RegistroEnvio),
            typeof(Consulta)
        };

        foreach (var raiz in raicesEsperadas)
        {
            Assert.True(
                raiz.BaseType == typeof(RaizDeAgregado<Guid>),
                $"{raiz.Name} debe heredar de RaizDeAgregado<Guid> (ADR-25).");
        }
    }

    [Fact]
    public void Notificaciones_Puertos_Y_Casos_De_Uso_No_Dependen_De_Tecnologia_Externa()
    {
        var prohibidas = new[] { "Microsoft.EntityFrameworkCore", "RabbitMQ", "MongoDB", "Npgsql", "Hangfire", "System.Net.Mail" };
        var tipos = new[]
        {
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.ICanalNotificacion),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IColaDespachoNotificaciones),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IConsultaVencimientosRecordatorios),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IRepositorioCorrelacionNotificaciones),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones.ActualizarCanalesNotificacionHandler),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones.ActualizarRecordatoriosProgramaHandler),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones.DespacharNotificacionHitoHandler),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones.IniciarEnvioMasivoCicloHandler),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones.ProcesarRecordatoriosDiariosHandler)
        };

        foreach (var tipo in tipos)
        {
            var dependencias = tipo.GetMethods()
                .SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType))
                .Concat(tipo.GetConstructors().SelectMany(c => c.GetParameters().Select(p => p.ParameterType)))
                .Select(t => t.Namespace ?? string.Empty);

            foreach (var prohibida in prohibidas)
            {
                Assert.DoesNotContain(dependencias, n => n.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
            }
        }
    }

    [Fact]
    public void ReportesImpacto_Puertos_Y_Casos_De_Uso_No_Dependen_De_EfCore_RabbitMq_Ni_MongoDb()
    {
        // RF-33 · HU-33.1 / ADR-07: el modelo de lectura de reportes de impacto se expone solo por puertos de Application.
        var prohibidas = new[] { "Microsoft.EntityFrameworkCore", "RabbitMQ", "MongoDB", "Npgsql" };
        var tipos = new[]
        {
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IRepositorioProyeccionImpacto),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.Puertos.IColaProcesamientoReportesImpacto),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReportesImpacto.SolicitarReporteImpactoHandler),
            typeof(Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.ReportesImpacto.ProcesarReporteImpactoHandler)
        };

        foreach (var tipo in tipos)
        {
            var dependencias = tipo.GetMethods()
                .SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType))
                .Concat(tipo.GetConstructors().SelectMany(c => c.GetParameters().Select(p => p.ParameterType)))
                .Select(t => t.Namespace ?? string.Empty);

            foreach (var prohibida in prohibidas)
            {
                Assert.DoesNotContain(dependencias, n => n.StartsWith(prohibida, StringComparison.OrdinalIgnoreCase));
            }
        }
    }
}
