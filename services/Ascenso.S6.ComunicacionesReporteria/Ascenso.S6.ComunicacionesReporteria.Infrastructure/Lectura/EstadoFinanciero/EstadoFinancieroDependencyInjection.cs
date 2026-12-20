using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;

/// <summary>
/// Registro del modelo de lectura <c>estado_financiero</c> (RF-23). Reutiliza <c>LecturaMongo</c> existente en S6;
/// sin MongoDB configurado las rutas responden 503 (<c>LECTURA_NO_DISPONIBLE</c>) y no se inicia el consumidor.
/// </summary>
public static class EstadoFinancieroDependencyInjection
{
    public static IServiceCollection AddEstadoFinanciero(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ColaExportacionesFinancierasChannel>();
        services.AddSingleton<IColaExportacionesFinancieras>(sp => sp.GetRequiredService<ColaExportacionesFinancierasChannel>());

        var opciones = configuration.GetSection(LecturaMongoOptions.SectionName).Get<LecturaMongoOptions>() ?? new LecturaMongoOptions();
        if (opciones.EstaHabilitado)
        {
            services.AddSingleton<ColeccionesEstadoFinanciero>();
            services.AddSingleton<ProyeccionEstadoFinancieroMongo>();
            services.AddSingleton<IProyeccionEstadoFinanciero>(sp => sp.GetRequiredService<ProyeccionEstadoFinancieroMongo>());
            services.AddSingleton<IRepositorioExportacionesFinancieras>(sp => sp.GetRequiredService<ProyeccionEstadoFinancieroMongo>());
            services.AddSingleton<IConsultaEstadoFinanciero>(sp => sp.GetRequiredService<ProyeccionEstadoFinancieroMongo>());
            services.AddSingleton<IAlmacenamientoExportacionFinanciera>(sp => sp.GetRequiredService<ProyeccionEstadoFinancieroMongo>());
            services.AddSingleton<IEscritorProyeccionEstadoFinanciero>(sp => sp.GetRequiredService<ProyeccionEstadoFinancieroMongo>());
            services.AddScoped<ProyectorEstadoFinanciero>();
            services.AddHostedService<InicializadorEstadoFinancieroMongo>();
            services.AddHostedService<ConsumidorEstadoFinancieroRabbitMqWorker>();
        }
        else
        {
            services.AddSingleton<EstadoFinancieroNoDisponible>();
            services.AddSingleton<IProyeccionEstadoFinanciero>(sp => sp.GetRequiredService<EstadoFinancieroNoDisponible>());
            services.AddSingleton<IRepositorioExportacionesFinancieras>(sp => sp.GetRequiredService<EstadoFinancieroNoDisponible>());
            services.AddSingleton<IConsultaEstadoFinanciero>(sp => sp.GetRequiredService<EstadoFinancieroNoDisponible>());
            services.AddSingleton<IAlmacenamientoExportacionFinanciera>(sp => sp.GetRequiredService<EstadoFinancieroNoDisponible>());
        }

        return services;
    }
}

/// <summary>Crea los índices de las colecciones <c>ef_*</c> al arrancar (design D2).</summary>
public sealed class InicializadorEstadoFinancieroMongo : IHostedService
{
    private readonly ColeccionesEstadoFinanciero _colecciones;
    private readonly ILogger<InicializadorEstadoFinancieroMongo> _logger;

    public InicializadorEstadoFinancieroMongo(
        ColeccionesEstadoFinanciero colecciones,
        ILogger<InicializadorEstadoFinancieroMongo> logger)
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
            _logger.LogWarning(ex, "No se pudieron crear los índices de estado_financiero en MongoDB.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
