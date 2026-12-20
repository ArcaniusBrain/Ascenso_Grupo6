using Ascenso.Messaging.Outbox;
using Ascenso.Messaging.Outbox.RabbitMq;
using Ascenso.S5.SeguimientoAcademico.Application.Puertos;
using Ascenso.S5.SeguimientoAcademico.Domain.Agregados;
using Ascenso.S5.SeguimientoAcademico.Domain.Repositorios;
using Ascenso.S5.SeguimientoAcademico.Domain.Servicios;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Mensajeria;
using Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;
using Ascenso.SharedKernel.Tiempo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure;

public static class DependencyInjection
{
    public const string NombreProductor = "s5-seguimiento";

    public static IServiceCollection AddS5Infrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<DbContextOptionsBuilder>? configurarDbContext = null)
    {
        services.AddSingleton<AppendOnlyRegistroDecisionInterceptor>();
        services.AddDbContext<SeguimientoDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetRequiredService<AppendOnlyRegistroDecisionInterceptor>());

            if (configurarDbContext is not null)
            {
                configurarDbContext(options);
                return;
            }

            var connectionString = configuration.GetConnectionString("SeguimientoDb");
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                options.UseNpgsql(connectionString, npgsql =>
                {
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", SeguimientoDbContext.Schema);
                });
            }
        });

        services.TryAddSingleton<IRelojNegocio>(new RelojSistemaCaracas(TimeProvider.System));
        services.AddSingleton(new ClasificadorEstadoMatricula(LeerSinonimos(configuration)));

        // RF-24: agregados de S5.
        services.AddScoped<IPlazoReporteRepository, PlazoReporteRepositoryEfCore>();
        services.AddScoped<IReporteAcademicoRepository, ReporteAcademicoRepositoryEfCore>();
        services.AddScoped<IUnidadTrabajoSeguimiento, UnidadTrabajoSeguimientoEfCore>();
        services.AddScoped<IEvaluacionCumplimientoRepository, EvaluacionCumplimientoRepositoryEfCore>();
        services.AddScoped<ConsultaEvaluacionesSeguimientoEfCore>();
        services.AddScoped<IConsultaCondicionesPrograma>(sp => sp.GetRequiredService<ConsultaEvaluacionesSeguimientoEfCore>());
        services.AddScoped<IConsultaEvaluacionesSeguimiento>(sp => sp.GetRequiredService<ConsultaEvaluacionesSeguimientoEfCore>());

        // Referencias locales (ACL, design.md §4).
        services.AddScoped<ReferenciasSeguimientoEfCore>();
        services.AddScoped<IConsultaBecasSeguimiento>(sp => sp.GetRequiredService<ReferenciasSeguimientoEfCore>());
        services.AddScoped<IConsultaPeriodosRegistrados>(sp => sp.GetRequiredService<ReferenciasSeguimientoEfCore>());
        services.AddScoped<IConsultaUniversidades>(sp => sp.GetRequiredService<ReferenciasSeguimientoEfCore>());
        services.AddScoped<IConsultaPersonas>(sp => sp.GetRequiredService<ReferenciasSeguimientoEfCore>());
        services.AddScoped<IConsultaReportesSeguimiento>(sp => sp.GetRequiredService<ReferenciasSeguimientoEfCore>());

        // HU-24.3: recepción por API, códigos de estudiante y su proceso en segundo plano.
        services.AddSingleton(new OpcionesLotes(
            configuration.GetValue<int?>("LotesReportes:MaximoFilas") is { } maximo and > 0
                ? maximo
                : OpcionesLotes.MaximoFilasPorDefecto));
        services.AddScoped<IAlmacenLotes, AlmacenLotesEfCore>();
        services.AddScoped<ICodigosEstudiante, CodigosEstudianteEfCore>();
        services.AddScoped<ProcesadorLotesAcademicos>();
        services.AddHostedService<ConsumidorLotesRabbitMqWorker>();

        // Mensajería: Outbox -> RabbitMQ y consumidor Inbox de BecaActivada.v1 y PeriodoMarcadoActual.v1 (ADR-13).
        services.AddOutboxRabbitMqDispatcher<SeguimientoDbContext>(configuration, NombreProductor);
        services.AddScoped<ProyectorReferenciasSeguimiento>();
        services.AddHostedService<ConsumidorReferenciasRabbitMqWorker>();

        return services;
    }

    /// <summary>
    /// Sinónimos del estado de matrícula propios de cada universidad (ADR-29 §3):
    /// <c>ClasificacionMatricula:Universidades:{universidadId}:{texto} = INSCRITO</c>. Un valor inválido impide arrancar,
    /// para no clasificar mal en silencio.
    /// </summary>
    private static Dictionary<Guid, IReadOnlyDictionary<string, EstadoMatricula>> LeerSinonimos(IConfiguration configuration) =>
        configuration.GetSection("ClasificacionMatricula:Universidades").GetChildren().ToDictionary(
            universidad => Guid.Parse(universidad.Key),
            universidad => (IReadOnlyDictionary<string, EstadoMatricula>)universidad.GetChildren().ToDictionary(
                sinonimo => sinonimo.Key,
                sinonimo => Enum.Parse<EstadoMatricula>(sinonimo.Value ?? string.Empty)));
}
