using Ascenso.S4.Becas.Application.CasosDeUso.GestionBeca;
using Ascenso.S4.Becas.Application.CasosDeUso.Ofertas;
using Ascenso.S4.Becas.Application.CasosDeUso.Pausas;
using Ascenso.S4.Becas.Application.CasosDeUso.Renovaciones;
using Ascenso.S4.Becas.Infrastructure.Persistencia;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Ascenso.S4.Becas.Infrastructure.TareasProgramadas;

/// <summary>Configuración de Hangfire en S4 (sección <c>Hangfire</c>).</summary>
public sealed class OpcionesTareasProgramadasS4
{
    public const string Seccion = "Hangfire";

    /// <summary>Activa el servidor de Hangfire. Se desactiva en pruebas y en <c>--migrar</c>.</summary>
    public bool Habilitado { get; set; } = true;

    /// <summary>Cron de la vigilancia de fechas de revisión (HU-21.3). Por defecto, cada hora.</summary>
    public string CronRevisionSuspensiones { get; set; } = "0 * * * *";

    /// <summary>Cron del aviso y el vencimiento de las pausas (HU-27.2). Por defecto, cada hora.</summary>
    public string CronVencimientoPausas { get; set; } = "0 * * * *";

    /// <summary>Cron de expiración automática de ofertas vencidas tras las 23:59 UTC-4 (HU-15.2). Por defecto, cada 5 minutos.</summary>
    public string CronExpiracionOfertas { get; set; } = "*/5 * * * *";

    /// <summary>
    /// Cron del cierre de ventanas de renovación tras las 23:59 UTC-4 del día de cierre (HU-26.2, R38). Por defecto,
    /// cada 5 minutos.
    /// </summary>
    public string CronCierreVentanasRenovacion { get; set; } = "*/5 * * * *";

    /// <summary>
    /// Cron del inicio de periodo: activa las becas Renovada del periodo que S2 marcó como actual (HU-38.2). Por
    /// defecto, cada 5 minutos.
    /// </summary>
    public string CronInicioPeriodo { get; set; } = "*/5 * * * *";
}

/// <summary>
/// Tareas programadas de S4 con Hangfire (lámina de decisiones obligatorias). El almacenamiento vive en el schema
/// propio <c>s4_becas</c>; sus tablas las crea el rol de migración en <c>--migrar</c>, porque el rol de ejecución no
/// tiene permiso de crear tablas (deploy/postgres/init-schemas.sql).
/// </summary>
public static class TareasProgramadasS4
{
    public const string IdRevisionSuspensiones = "s4-revision-suspensiones";
    public const string IdExpiracionOfertas = "s4-expiracion-ofertas";
    public const string IdCierreVentanasRenovacion = "s4-cierre-ventanas-renovacion";
    public const string IdVencimientoPausas = "s4-vencimiento-pausas";
    public const string IdInicioPeriodo = "s4-inicio-periodo";

    public static IServiceCollection AddS4TareasProgramadas(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OpcionesTareasProgramadasS4>(configuration.GetSection(OpcionesTareasProgramadasS4.Seccion));

        var opciones = configuration.GetSection(OpcionesTareasProgramadasS4.Seccion).Get<OpcionesTareasProgramadasS4>()
            ?? new OpcionesTareasProgramadasS4();
        var cadenaConexion = configuration.GetConnectionString("BecasDb");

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
                    SchemaName = BecaDbContext.Schema,
                    PrepareSchemaIfNecessary = false
                }));

        services.AddHangfireServer();
        services.AddHostedService<RegistroTareasRecurrentesS4>();

        return services;
    }

    /// <summary>
    /// Crea o actualiza las tablas de Hangfire en <c>s4_becas</c>. Se invoca desde <c>--migrar</c> con el rol de migración.
    /// </summary>
    public static void InstalarAlmacenamiento(string cadenaConexion)
    {
        using var conexion = new NpgsqlConnection(cadenaConexion);
        conexion.Open();
        PostgreSqlObjectsInstaller.Install(conexion, BecaDbContext.Schema);
    }
}

/// <summary>Registra (o actualiza) las tareas recurrentes de S4 al arrancar el servicio.</summary>
internal sealed class RegistroTareasRecurrentesS4(
    IRecurringJobManager tareasRecurrentes,
    IOptions<OpcionesTareasProgramadasS4> opciones,
    ILogger<RegistroTareasRecurrentesS4> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        tareasRecurrentes.AddOrUpdate<VigilarRevisionesSuspensionJob>(
            TareasProgramadasS4.IdRevisionSuspensiones,
            job => job.EjecutarAsync(CancellationToken.None),
            opciones.Value.CronRevisionSuspensiones,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        logger.LogInformation(
            "Tarea recurrente {Tarea} registrada con cron {Cron} (HU-21.3).",
            TareasProgramadasS4.IdRevisionSuspensiones,
            opciones.Value.CronRevisionSuspensiones);

        tareasRecurrentes.AddOrUpdate<ExpirarOfertasVencidasJob>(
            TareasProgramadasS4.IdExpiracionOfertas,
            job => job.EjecutarAsync(CancellationToken.None),
            opciones.Value.CronExpiracionOfertas,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        logger.LogInformation(
            "Tarea recurrente {Tarea} registrada con cron {Cron} (HU-15.2).",
            TareasProgramadasS4.IdExpiracionOfertas,
            opciones.Value.CronExpiracionOfertas);

        tareasRecurrentes.AddOrUpdate<ProcesarCierreVentanasRenovacionJob>(
            TareasProgramadasS4.IdCierreVentanasRenovacion,
            job => job.EjecutarAsync(CancellationToken.None),
            opciones.Value.CronCierreVentanasRenovacion,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        logger.LogInformation(
            "Tarea recurrente {Tarea} registrada con cron {Cron} (HU-26.2).",
            TareasProgramadasS4.IdCierreVentanasRenovacion,
            opciones.Value.CronCierreVentanasRenovacion);
        tareasRecurrentes.AddOrUpdate<ProcesarInicioPeriodoJob>(
            TareasProgramadasS4.IdInicioPeriodo,
            job => job.EjecutarAsync(CancellationToken.None),
            opciones.Value.CronInicioPeriodo,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        logger.LogInformation(
            "Tarea recurrente {Tarea} registrada con cron {Cron} (HU-38.2).",
            TareasProgramadasS4.IdInicioPeriodo,
            opciones.Value.CronInicioPeriodo);

        tareasRecurrentes.AddOrUpdate<VigilarPausasJob>(
            TareasProgramadasS4.IdVencimientoPausas,
            job => job.EjecutarAsync(CancellationToken.None),
            opciones.Value.CronVencimientoPausas,
            new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });

        logger.LogInformation(
            "Tarea recurrente {Tarea} registrada con cron {Cron} (HU-27.2).",
            TareasProgramadasS4.IdVencimientoPausas,
            opciones.Value.CronVencimientoPausas);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
