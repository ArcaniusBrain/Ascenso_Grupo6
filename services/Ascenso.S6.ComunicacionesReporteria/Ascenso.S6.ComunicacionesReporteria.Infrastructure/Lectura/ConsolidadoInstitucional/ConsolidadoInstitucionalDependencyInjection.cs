using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.ConsolidadoInstitucional;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Procesamiento;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.ConsolidadoInstitucional;

/// <summary>
/// Registro del consolidado institucional (RF-34). Con <c>LecturaMongo</c> configurado usa MongoDB, el proyector
/// y su consumidor. Sin él, S6 arranca igual, pero las rutas del reporte responden 503 con
/// <c>LECTURA_NO_DISPONIBLE</c> y no hay proyector ni consumidor (mismo criterio que RF-28).
/// </summary>
public static class ConsolidadoInstitucionalDependencyInjection
{
    public static IServiceCollection AddConsolidadoInstitucional(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(PoliticaConteoConsolidado.Provisional);
        services.AddSingleton<ColaReportesInstitucionalesChannel>();
        services.AddSingleton<IColaReportesInstitucionales>(sp => sp.GetRequiredService<ColaReportesInstitucionalesChannel>());

        var opciones = configuration.GetSection(LecturaMongoOptions.SectionName).Get<LecturaMongoOptions>() ?? new LecturaMongoOptions();
        if (opciones.EstaHabilitado)
        {
            services.AddSingleton<ColeccionesConsolidado>();
            services.AddSingleton<ProyeccionConsolidadoMongo>();
            services.AddSingleton<IProyeccionConsolidadoInstitucional>(sp => sp.GetRequiredService<ProyeccionConsolidadoMongo>());
            services.AddSingleton<IRepositorioSolicitudesInstitucionales>(sp => sp.GetRequiredService<ProyeccionConsolidadoMongo>());
            services.AddSingleton<IConsultaInstitucional>(sp => sp.GetRequiredService<ProyeccionConsolidadoMongo>());
            services.AddScoped<ProyectorConsolidadoInstitucional>();
            services.AddHostedService<InicializadorConsolidadoMongo>();
            services.AddHostedService<ConsumidorConsolidadoInstitucionalRabbitMqWorker>();
        }
        else
        {
            services.AddSingleton<ConsolidadoInstitucionalNoDisponible>();
            services.AddSingleton<IProyeccionConsolidadoInstitucional>(sp => sp.GetRequiredService<ConsolidadoInstitucionalNoDisponible>());
            services.AddSingleton<IRepositorioSolicitudesInstitucionales>(sp => sp.GetRequiredService<ConsolidadoInstitucionalNoDisponible>());
            services.AddSingleton<IConsultaInstitucional>(sp => sp.GetRequiredService<ConsolidadoInstitucionalNoDisponible>());
        }

        return services;
    }
}

/// <summary>Crea los índices de las colecciones <c>ci_*</c> al arrancar (design D2, Migration Plan paso 2).</summary>
public sealed class InicializadorConsolidadoMongo : IHostedService
{
    private readonly ColeccionesConsolidado _colecciones;
    private readonly ILogger<InicializadorConsolidadoMongo> _logger;

    public InicializadorConsolidadoMongo(ColeccionesConsolidado colecciones, ILogger<InicializadorConsolidadoMongo> logger)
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
            _logger.LogWarning(ex, "No se pudieron crear los índices del consolidado institucional en MongoDB.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>
/// Puertos del consolidado cuando la base de lectura no está configurada: responden «no disponible» (503,
/// <c>LECTURA_NO_DISPONIBLE</c>, mismo código que RF-28) en lugar de devolver un reporte vacío. No hay solicitudes
/// pendientes, así que el worker queda inactivo.
/// </summary>
public sealed class ConsolidadoInstitucionalNoDisponible : IProyeccionConsolidadoInstitucional, IRepositorioSolicitudesInstitucionales
{
    public const string Codigo = "LECTURA_NO_DISPONIBLE";
    public const string Mensaje = "El reporte institucional no está disponible en este momento. Intenta más tarde.";

    private static ExcepcionDeDominio Error() => new(Mensaje, Codigo);

    public Task<bool> ExistePeriodoAsync(string codigoPeriodo, CancellationToken ct = default) => throw Error();

    public Task<DatosConsolidado> CargarHechosAsync(CriterioDesglose criterio, CancellationToken ct = default) => throw Error();

    public Task<SolicitudReporteInstitucional?> ObtenerAsync(Guid solicitudId, CancellationToken ct = default) => throw Error();

    public Task GuardarAsync(SolicitudReporteInstitucional solicitud, CancellationToken ct = default) => throw Error();

    public Task<IReadOnlyList<Guid>> ListarPreparandoAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);
}
