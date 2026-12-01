using Ascenso.Messaging.Outbox;
using Ascenso.Messaging.Outbox.RabbitMq;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPostulacionEvaluacionService(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<DbContextOptionsBuilder>? configurarDbContext = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(CrearCicloCommand).Assembly));
        services.AddHttpContextAccessor();

        services.AddSingleton<IRelojNegocio>(new RelojSistemaCaracas(TimeProvider.System));
        services.AddSingleton<AppendOnlyRegistroDecisionInterceptor>();
        services.AddSingleton<EstadoCircuitoCatalogoS2>();

        services.AddDbContext<PostulacionEvaluacionDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>());

            if (configurarDbContext is not null)
            {
                configurarDbContext(options);
                return;
            }

            var connectionString = configuration.GetConnectionString("PostulacionEvaluacionDb");
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionEvaluacionDbContext.Schema);
                });
            }
        });

        services.AddScoped<ICicloPostulacionRepository, CicloPostulacionRepositoryEfCore>();
        services.AddScoped<IEscritorOutboxPostulacionEvaluacion, EscritorOutboxPostulacionEvaluacionEfCore>();
        services.AddHttpClient<IConsultorCatalogoS2, ConsultorCatalogoS2Http>();

        services.AddOutboxRabbitMqDispatcher<PostulacionEvaluacionDbContext>(configuration, "s3-postulacion-evaluacion");

        return services;
    }
}
