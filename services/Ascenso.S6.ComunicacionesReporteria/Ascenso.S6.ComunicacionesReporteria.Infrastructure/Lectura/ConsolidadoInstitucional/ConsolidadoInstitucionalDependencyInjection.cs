using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;

/// <summary>
/// Registro del consolidado institucional (RF-34). Con <c>LecturaMongo</c> configurado usa MongoDB, el proyector
/// y su consumidor; sin él usa el adaptador en memoria para que S6 arranque y la API se pueda probar.
/// </summary>
public static class ConsolidadoInstitucionalDependencyInjection
{
    public static IServiceCollection AddConsolidadoInstitucional(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(PoliticaConteoConsolidado.Provisional);
        services.AddSingleton<ColaReportesInstitucionalesChannel>();
        services.AddSingleton<IColaReportesInstitucionales>(sp => sp.GetRequiredService<ColaReportesInstitucionalesChannel>());

        var opciones = configuration.GetSection(LecturaMongoOptions.SectionName).Get<LecturaMongoOptions>() ?? new LecturaMongoOptions();
        if (opciones.EstaHabilitado)
        {
            services.AddSingleton<ColeccionesConsolidado>();
            services.AddSingleton<ProyeccionConsolidadoMongo>();
            services.AddSingleton<IProyeccionConsolidadoInstitucional>(sp => sp.GetRequiredService<ProyeccionConsolidadoMongo>());
            services.AddSingleton<IRepositorioSolicitudesInstitucionales>(sp => sp.GetRequiredService<ProyeccionConsolidadoMongo>());
            services.AddSingleton<IConsultaInstitucional>(sp => sp.GetRequiredService<ProyeccionConsolidadoMongo>());
            services.AddScoped<ProyectorConsolidadoInstitucional>();
            services.AddHostedService<InicializadorConsolidadoMongo>();
            services.AddHostedService<ConsumidorConsolidadoInstitucionalRabbitMqWorker>();
        }
        else
        {
            services.AddSingleton<ConsolidadoInstitucionalEnMemoria>();
            services.AddSingleton<IProyeccionConsolidadoInstitucional>(sp => sp.GetRequiredService<ConsolidadoInstitucionalEnMemoria>());
            services.AddSingleton<IRepositorioSolicitudesInstitucionales>(sp => sp.GetRequiredService<ConsolidadoInstitucionalEnMemoria>());
            services.AddSingleton<IConsultaInstitucional>(sp => sp.GetRequiredService<ConsolidadoInstitucionalEnMemoria>());
        }

        return services;
    }
}

/// <summary>Crea los índices de las colecciones <c>ci_*</c> al arrancar (design D2, Migration Plan paso 2).</summary>
public sealed class InicializadorConsolidadoMongo : IHostedService
{
    private readonly ColeccionesConsolidado _colecciones;
    private readonly ILogger<InicializadorConsolidadoMongo> _logger;

    public InicializadorConsolidadoMongo(ColeccionesConsolidado colecciones, ILogger<InicializadorConsolidadoMongo> logger)
    {
        _colecciones = colecciones;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _colecciones.AsegurarIndicesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "No se pudieron crear los índices del consolidado institucional en MongoDB.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
