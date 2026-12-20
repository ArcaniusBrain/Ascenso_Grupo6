using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;

/// <summary>
/// Registro del modelo de lectura y exportación de auditoría (RF-36). Reutiliza <c>LecturaMongo</c> existente en S6;
/// sin MongoDB configurado las rutas responden 503 (<c>LECTURA_NO_DISPONIBLE</c>) y no se inicia el consumidor.
/// </summary>
public static class AuditoriaDependencyInjection
{
    public static IServiceCollection AddAuditoria(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<ColaExportacionesAuditoriaChannel>();
        services.AddSingleton<IColaExportacionesAuditoria>(sp => sp.GetRequiredService<ColaExportacionesAuditoriaChannel>());

        var opciones = configuration.GetSection(LecturaMongoOptions.SectionName).Get<LecturaMongoOptions>() ?? new LecturaMongoOptions();
        if (opciones.EstaHabilitado)
        {
            services.AddSingleton<ColeccionesAuditoria>();
            services.AddSingleton<ProyeccionAuditoriaMongo>();
            services.AddSingleton<IConsultaAuditoriaDecisiones>(sp => sp.GetRequiredService<ProyeccionAuditoriaMongo>());
            services.AddSingleton<IProyeccionAuditoriaFondos>(sp => sp.GetRequiredService<ProyeccionAuditoriaMongo>());
            services.AddSingleton<IRepositorioExportacionesAuditoria>(sp => sp.GetRequiredService<ProyeccionAuditoriaMongo>());
            services.AddSingleton<IAlmacenamientoExportacionAuditoria>(sp => sp.GetRequiredService<ProyeccionAuditoriaMongo>());
            services.AddSingleton<IEscritorProyeccionAuditoria>(sp => sp.GetRequiredService<ProyeccionAuditoriaMongo>());
            services.AddScoped<ProyectorAuditoriaDecisiones>();
            services.AddHostedService<InicializadorAuditoriaMongo>();
            services.AddHostedService<ConsumidorAuditoriaDecisionesRabbitMqWorker>();
        }
        else
        {
            services.AddSingleton<AuditoriaNoDisponible>();
            services.AddSingleton<IConsultaAuditoriaDecisiones>(sp => sp.GetRequiredService<AuditoriaNoDisponible>());
            services.AddSingleton<IProyeccionAuditoriaFondos>(sp => sp.GetRequiredService<AuditoriaNoDisponible>());
            services.AddSingleton<IRepositorioExportacionesAuditoria>(sp => sp.GetRequiredService<AuditoriaNoDisponible>());
            services.AddSingleton<IAlmacenamientoExportacionAuditoria>(sp => sp.GetRequiredService<AuditoriaNoDisponible>());
        }

        return services;
    }
}

/// <summary>Crea los índices de las colecciones <c>aud_*</c> al arrancar (design D2).</summary>
public sealed class InicializadorAuditoriaMongo : IHostedService
{
    private readonly ColeccionesAuditoria _colecciones;
    private readonly ILogger<InicializadorAuditoriaMongo> _logger;

    public InicializadorAuditoriaMongo(
        ColeccionesAuditoria colecciones,
        ILogger<InicializadorAuditoriaMongo> logger)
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
            _logger.LogWarning(ex, "No se pudieron crear los índices de auditoría en MongoDB.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
