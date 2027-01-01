using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Impacto;

/// <summary>
/// Registro del modelo de lectura de reportes de impacto (RF-33, ADR-07).
/// Cuando <c>LecturaMongo</c> está configurado usa MongoDB (<see cref="ProyeccionImpactoMongo"/>);
/// en entornos locales o pruebas sin MongoDB usa el adaptador EF Core (<see cref="RepositorioProyeccionImpactoEfCore"/>).
/// </summary>
public static class ImpactoDependencyInjection
{
    public static IServiceCollection AddProyeccionImpacto(this IServiceCollection services, IConfiguration configuration)
    {
        var opciones = configuration.GetSection(LecturaMongoOptions.SectionName).Get<LecturaMongoOptions>()
                       ?? new LecturaMongoOptions();

        if (opciones.EstaHabilitado)
        {
            services.AddSingleton<ColeccionesImpacto>();
            services.AddSingleton<ProyeccionImpactoMongo>();
            services.AddSingleton<IRepositorioProyeccionImpacto>(sp => sp.GetRequiredService<ProyeccionImpactoMongo>());
            services.AddSingleton<IAlmacenProyeccionImpacto>(sp => sp.GetRequiredService<ProyeccionImpactoMongo>());
            services.AddHostedService<InicializadorImpactoMongo>();
        }
        else
        {
            services.AddScoped<RepositorioProyeccionImpactoEfCore>();
            services.AddScoped<IRepositorioProyeccionImpacto>(sp => sp.GetRequiredService<RepositorioProyeccionImpactoEfCore>());
            services.AddScoped<IAlmacenProyeccionImpacto>(sp => sp.GetRequiredService<RepositorioProyeccionImpactoEfCore>());
        }

        services.AddScoped<ProyectorEventosImpacto>(sp => new ProyectorEventosImpacto(
            sp.GetRequiredService<IAlmacenProyeccionImpacto>(),
            sp.GetRequiredService<IRelojNegocio>()));
        services.AddHostedService<ConsumidorEventosImpactoRabbitMqWorker>();

        return services;
    }
}

/// <summary>Crea los índices de las colecciones <c>imp_*</c> al arrancar (ADR-07).</summary>
public sealed class InicializadorImpactoMongo : IHostedService
{
    private readonly ColeccionesImpacto _colecciones;
    private readonly ILogger<InicializadorImpactoMongo> _logger;

    public InicializadorImpactoMongo(
        ColeccionesImpacto colecciones,
        ILogger<InicializadorImpactoMongo> logger)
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
            _logger.LogWarning(ex, "No se pudieron crear los índices de reportes_impacto en MongoDB.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
