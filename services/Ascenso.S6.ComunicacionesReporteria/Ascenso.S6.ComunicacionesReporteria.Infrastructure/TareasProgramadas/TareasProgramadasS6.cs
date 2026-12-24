using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Hangfire;
using Hangfire.PostgreSql;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.TareasProgramadas;

/// <summary>Configuración de Hangfire en S6 (sección <c>Hangfire</c>).</summary>
public sealed class OpcionesTareasProgramadasS6
{
    public const string Seccion = "Hangfire";

    /// <summary>Activa el servidor de Hangfire. Se desactiva en pruebas y en <c>--migrar</c>.</summary>
    public bool Habilitado { get; set; } = true;

    /// <summary>
    /// Cron diario de recordatorios proactivos (HU-30.1). Por defecto 12:00 UTC = 08:00 UTC-4.
    /// </summary>
    public string CronRecordatoriosDiarios { get; set; } = "0 12 * * *";
}

/// <summary>
/// Job recurrente de Hangfire para ejecutar el despacho diario de recordatorios en UTC-4 (HU-30.1, ADR-14).
/// </summary>
public sealed class RecordatoriosDiariosHangfireJob
{
    private readonly IMediator _mediator;
    private readonly ILogger<RecordatoriosDiariosHangfireJob> _logger;

    public RecordatoriosDiariosHangfireJob(
        IMediator mediator,
        ILogger<RecordatoriosDiariosHangfireJob> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<ResultadoRecordatoriosDiariosDto> EjecutarAsync(CancellationToken ct = default)
    {
        var resultado = await _mediator.Send(new ProcesarRecordatoriosDiariosCommand(), ct);
        _logger.LogInformation(
            "Recordatorios diarios ({FechaUtc4}): evaluados={Evaluados}, creados={Creados}, entregados={Entregados}, fallidos={Fallidos}, omitidos={Omitidos}.",
            resultado.FechaEvaluadaUtc4,
            resultado.VencimientosEvaluados,
            resultado.EnviosCreados,
            resultado.Entregados,
            resultado.Fallidos,
            resultado.OmitidosPorIdempotencia);
        return resultado;
    }
}

/// <summary>
/// Tareas programadas de S6 con Hangfire (ADR-14, espejo de TareasProgramadasS4).
/// El almacenamiento vive en <c>s6_comunicaciones</c>; sus tablas las crea el rol de migración en <c>--migrar</c>.
/// </summary>
public static class TareasProgramadasS6
{
    public const string IdRecordatoriosDiarios = "s6-recordatorios-diarios";

    public static IServiceCollection AddS6TareasProgramadas(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<OpcionesTareasProgramadasS6>(configuration.GetSection(OpcionesTareasProgramadasS6.Seccion));
        services.AddScoped<RecordatoriosDiariosHangfireJob>();

        var opciones = configuration.GetSection(OpcionesTareasProgramadasS6.Seccion).Get<OpcionesTareasProgramadasS6>()
            ?? new OpcionesTareasProgramadasS6();
        var cadenaConexion = configuration.GetConnectionString("ComunicacionesDb");

        if (!opciones.Habilitado || string.IsNullOrWhiteSpace(cadenaConexion))
        {
            return services;
        }

        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                bootstrapper => bootstrapper.UseNpgsqlConnection(cadenaConexion),
                new PostgreSqlStorageOptions
                {
                    SchemaName = ComunicacionesDbContext.Schema,
                    PrepareSchemaIfNecessary = false
                }));

        services.AddHangfireServer();
        services.AddHostedService<RegistroTareasRecurrentesS6>();

        return services;
    }

    /// <summary>
    /// Crea o actualiza las tablas de Hangfire en <c>s6_comunicaciones</c>.
    /// Se invoca únicamente desde <c>--migrar</c> con el rol de migración.
    /// </summary>
    public static void InstalarAlmacenamiento(string cadenaConexion)
    {
        using var conexion = new NpgsqlConnection(cadenaConexion);
        conexion.Open();
        PostgreSqlObjectsInstaller.Install(conexion, ComunicacionesDbContext.Schema);
    }
}

internal sealed class RegistroTareasRecurrentesS6(
    IRecurringJobManager tareasRecurrentes,
    IOptions<OpcionesTareasProgramadasS6> opciones,
    ILogger<RegistroTareasRecurrentesS6> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        tareasRecurrentes.AddOrUpdate<RecordatoriosDiariosHangfireJob>(
            TareasProgramadasS6.IdRecordatoriosDiarios,
            job => job.EjecutarAsync(CancellationToken.None),
            opciones.Value.CronRecordatoriosDiarios,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        logger.LogInformation(
            "Tarea recurrente {Tarea} registrada con cron {Cron} (HU-30.1).",
            TareasProgramadasS6.IdRecordatoriosDiarios,
            opciones.Value.CronRecordatoriosDiarios);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
