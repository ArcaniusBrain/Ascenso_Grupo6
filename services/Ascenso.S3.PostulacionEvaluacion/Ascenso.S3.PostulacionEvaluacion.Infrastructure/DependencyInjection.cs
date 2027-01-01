using Ascenso.Messaging.Outbox;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Comites;
using Ascenso.Messaging.Outbox.RabbitMq;
using Ascenso.S3.PostulacionEvaluacion.Application.CasosDeUso.Ciclos;
using Ascenso.S3.PostulacionEvaluacion.Application.Puertos;
using Ascenso.S3.PostulacionEvaluacion.Domain.Repositorios;
using Ascenso.S3.PostulacionEvaluacion.Domain.Servicios;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Academico;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Almacenamiento;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Integracion;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Mensajeria;
using Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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
        services.AddSingleton<AppendOnlyAuditoriaAccesoDenegadoInterceptor>();
        services.AddSingleton<EstadoCircuitoCatalogoS2>();
        services.AddSingleton<EstadoCircuitoBeneficiosS4>();

        services.AddDbContext<PostulacionEvaluacionDbContext>((sp, options) =>
        {
            options.AddInterceptors(
                sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>(),
                sp.GetRequiredService<AppendOnlyAuditoriaAccesoDenegadoInterceptor>());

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

        services.AddHttpClient<FuenteRubricaS2Http>();
        services.TryAddScoped<IFuenteRubrica>(sp => sp.GetRequiredService<FuenteRubricaS2Http>());
        services.AddScoped<IEvaluaciones, EvaluacionesRepository>();
        services.TryAddScoped<IPoliticaTotal, TotalPorDefinir>();
        services.AddScoped<ConsolidadorPuntuaciones>();
        services.AddScoped<ConsolidarCaso>();
        services.AddScoped<ICasosSeleccion, CasosSeleccion>();
        services.AddHttpClient<IFondosSeleccion, FondosSeleccionS2>(h => h.Timeout = TimeSpan.FromSeconds(8));
        services.AddScoped<IConflictoInteresRepository, ConflictoInteresRepository>();
        services.AddScoped<IComiteRepository, ComiteRepository>();
        services.AddScoped<ICicloPostulacionRepository, CicloPostulacionRepositoryEfCore>();
        services.AddScoped<IPostulanteRepository, PostulanteRepository>();
        services.AddScoped<IPostulacionRepository, PostulacionRepository>();
        services.AddScoped<IRegistroAuditoriaAccesoDenegado, RegistroAuditoriaAccesoDenegadoEf>();
        services.AddScoped<IUnidadAtomicaPostulacionEvaluacion, UnidadAtomicaPostulacionEvaluacionEf>();
        services.AddScoped<IEscritorOutboxPostulacionEvaluacion, EscritorOutboxPostulacionEvaluacionEfCore>();
        services.AddHttpClient<IConsultorCatalogoS2, ConsultorCatalogoS2Http>();
        services.AddHttpClient<IConsultaBeneficiosPersona, ConsultaBeneficiosPersonaHttp>();

        services.TryAddSingleton<AlmacenamientoArchivosPrivadoAdapter>();
        services.TryAddSingleton<IAlmacenamientoArchivos>(sp => sp.GetRequiredService<AlmacenamientoArchivosPrivadoAdapter>());
        services.TryAddSingleton<FuenteAcademicaS3Configurable>();
        services.TryAddSingleton<IFuenteAcademicaS3>(sp => sp.GetRequiredService<FuenteAcademicaS3Configurable>());
        services.TryAddSingleton<VerificadorElegibilidad>();

        services.AddScoped<ProcesadorEventosIntegracionS3>();
        services.AddHostedService<ConsumidorEventosPostulacionRabbitMqWorker>();

        services.AddOutboxRabbitMqDispatcher<PostulacionEvaluacionDbContext>(configuration, "s3-postulacion-evaluacion");

        return services;
    }
}
