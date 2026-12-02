using Ascenso.Messaging.Outbox;
using Ascenso.Messaging.Outbox.RabbitMq;
using Ascenso.S4.Becas.Application.GestionBeca;
using Ascenso.S4.Becas.Application.HistorialBecas;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Ascenso.S4.Becas.Infrastructure.TareasProgramadas;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.S4.Becas.Infrastructure;

public static class DependencyInjection
{
    public const string NombreProductor = "s4-becas";

    public static IServiceCollection AddS4Infrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<DbContextOptionsBuilder>? configurarDbContext = null)
    {
        services.AddSingleton<AppendOnlyRegistroDecisionInterceptor>();
        services.AddDbContext<BecaDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>());

            if (configurarDbContext is not null)
            {
                configurarDbContext(options);
                return;
            }

            var connectionString = configuration.GetConnectionString("BecasDb");
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", BecaDbContext.Schema);
                });
            }
        });

        services.AddScoped<IConsultaHistorialBecas, ConsultaHistorialBecasEfCore>();

        // RF-21: suspensión, reanudación y aviso de fecha de revisión.
        services.TryAddSingleton<IRelojNegocio>(new RelojSistemaCaracas(TimeProvider.System));
        services.AddScoped<IBecaRepository, BecaRepositoryEfCore>();
        services.AddScoped<IReferenciaPersonasBeca, ReferenciaPersonasBecaEfCore>();
        services.AddScoped<IUnidadTrabajoBecas, UnidadTrabajoBecasEfCore>();
        services.AddScoped<VigilarRevisionesSuspensionJob>();

        services.AddOutboxRabbitMqDispatcher<BecaDbContext>(configuration, NombreProductor);
        services.AddS4TareasProgramadas(configuration);

        return services;
    }
}
