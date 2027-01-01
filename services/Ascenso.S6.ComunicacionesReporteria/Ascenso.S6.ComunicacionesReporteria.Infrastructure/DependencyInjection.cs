using Ascenso.Messaging.Outbox;
using Ascenso.Messaging.Outbox.RabbitMq;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Consentimientos;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Consultas;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Auditoria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.Impacto;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.LineaTiempo;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.TareasProgramadas;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddComunicacionesReporteriaService(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<DbContextOptionsBuilder>? configurarDbContext = null)
    {
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(RegistrarConsentimientoDonanteCommand).Assembly));

        services.AddSingleton<IRelojNegocio>(new RelojSistemaCaracas(TimeProvider.System));
        services.AddSingleton<AppendOnlyRegistroDecisionInterceptor>();

        services.AddDbContext<ComunicacionesDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>());

            if (configurarDbContext is not null)
            {
                configurarDbContext(options);
                return;
            }

            var connectionString = configuration.GetConnectionString("ComunicacionesDb");
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", ComunicacionesDbContext.Schema);
                });
            }
        });

        services.AddLecturaMongo(configuration);
        services.AddProyeccionImpacto(configuration);
        services.AddLineaTiempoBeca();
        services.AddConsolidadoInstitucional(configuration);
        services.AddEstadoFinanciero(configuration);
        if (configuration.GetSection(LecturaMongoOptions.SectionName).Get<LecturaMongoOptions>()?.EstaHabilitado == true)
        {
            services.AddSingleton<ProyectorIndicadores>();
            services.AddSingleton<IConsultaPanel>(sp => sp.GetRequiredService<ProyectorIndicadores>());
            services.AddHostedService<InicioPanel>();
            services.AddHostedService<ConsumidorIndicadoresRabbitMqWorker>();
        }
        else services.AddSingleton<IConsultaPanel, SinPanel>();
        services.AddAuditoria(configuration);

        services.AddScoped<IConsentimientoDonanteRepository, ConsentimientoDonanteRepositoryEfCore>();
        services.AddScoped<ISolicitudReporteImpactoRepository, SolicitudReporteImpactoRepositoryEfCore>();
        services.AddScoped<IUnidadTrabajoComunicaciones, UnidadTrabajoComunicacionesEfCore>();

        services.AddSingleton<ColaReportesImpactoChannel>();
        services.AddSingleton<IColaProcesamientoReportesImpacto>(sp => sp.GetRequiredService<ColaReportesImpactoChannel>());

        services.AddOutboxRabbitMqDispatcher<ComunicacionesDbContext>(configuration, "s6-comunicaciones");

        // Módulo de notificaciones automáticas, envíos masivos y recordatorios (RF-29, RF-30)
        services.Configure<NotificacionesOptions>(configuration.GetSection(NotificacionesOptions.Seccion));
        services.AddScoped<IRepositorioNotificaciones, RepositorioNotificacionesEfCore>();
        services.AddScoped<IVigenciaComite, VigenciaComite>();
        services.AddScoped<IRepositorioCorrelacionNotificaciones, RepositorioCorrelacionNotificacionesEfCore>();
        services.AddScoped<IConsultaVencimientosRecordatorios, ConsultaVencimientosLocalAdapter>();
        services.AddScoped<ICanalNotificacion, CorreoSmtpAdapter>();
        services.AddScoped<ICanalNotificacion, SmsAdapter>();
        services.AddScoped<ManejadorEventosNotificaciones>();

        services.AddSingleton<ColaDespachoNotificacionesChannel>();
        services.AddSingleton<IColaDespachoNotificaciones>(sp => sp.GetRequiredService<ColaDespachoNotificacionesChannel>());
        services.AddHostedService<DespachadorNotificacionesWorker>();
        services.AddHostedService<ConsumidorNotificacionesRabbitMqWorker>();

        services.AddS6TareasProgramadas(configuration);

        // Módulo de consultas y mensajería (RF-32 · HU-32.1, HU-32.2)
        services.AddScoped<IRepositorioConsultas, RepositorioConsultasEfCore>();
        services.AddScoped<IConsultaReferenciasConsultas, ConsultaReferenciasLocalAdapter>();
        services.TryAddScoped<INotificadorTiempoRealConsultas, NotificadorTiempoRealNulo>();

        return services;
    }
}
