using System.Net.Http.Json;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.ReporteInstitucional;

/// <summary>
/// Fábrica de S6 para las pruebas del reporte institucional (RF-34). Usa SQLite para el schema transaccional
/// de S6 y, según el caso, el adaptador en memoria o MongoDB (Testcontainers) para la lectura.
/// </summary>
public sealed class ReporteInstitucionalApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ascenso_s6_rf34_{Guid.NewGuid():N}.db");
    private readonly string? _mongoConnectionString;
    private readonly string? _mongoDatabase;
    private readonly IProyeccionConsolidadoInstitucional? _proyeccionOverride;
    private readonly bool _lecturaEnMemoria;

    /// <param name="lecturaEnMemoria">
    /// Sin MongoDB, registra el doble <see cref="ConsolidadoInstitucionalEnMemoria"/>. Con <c>false</c> se prueba el
    /// comportamiento real de S6 sin lectura configurada (503).
    /// </param>
    public ReporteInstitucionalApiFactory(
        string? mongoConnectionString = null,
        string? mongoDatabase = null,
        IProyeccionConsolidadoInstitucional? proyeccionOverride = null,
        bool lecturaEnMemoria = true)
    {
        _lecturaEnMemoria = lecturaEnMemoria;
        SQLitePCL.Batteries_V2.Init();
        _mongoConnectionString = mongoConnectionString;
        _mongoDatabase = mongoDatabase;
        _proyeccionOverride = proyeccionOverride;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (_mongoConnectionString is not null)
        {
            builder.UseSetting("LecturaMongo:ConnectionString", _mongoConnectionString);
            builder.UseSetting("LecturaMongo:Database", _mongoDatabase ?? "ascenso_lectura");
        }

        builder.ConfigureServices(services =>
        {
            var connectionString = $"Data Source={_dbPath};Default Timeout=5";
            services.RemoveAll<DbContextOptions<ComunicacionesDbContext>>();
            services.RemoveAll<ComunicacionesDbContext>();
            services.AddDbContext<ComunicacionesDbContext>(options => options.UseSqlite(connectionString));

            if (_mongoConnectionString is null && _lecturaEnMemoria)
            {
                services.RemoveAll<IProyeccionConsolidadoInstitucional>();
                services.RemoveAll<IRepositorioSolicitudesInstitucionales>();
                services.RemoveAll<IConsultaInstitucional>();
                services.AddSingleton<ConsolidadoInstitucionalEnMemoria>();
                services.AddSingleton<IProyeccionConsolidadoInstitucional>(sp => sp.GetRequiredService<ConsolidadoInstitucionalEnMemoria>());
                services.AddSingleton<IRepositorioSolicitudesInstitucionales>(sp => sp.GetRequiredService<ConsolidadoInstitucionalEnMemoria>());
                services.AddSingleton<IConsultaInstitucional>(sp => sp.GetRequiredService<ConsolidadoInstitucionalEnMemoria>());
            }

            if (_proyeccionOverride is not null)
            {
                services.RemoveAll<IProyeccionConsolidadoInstitucional>();
                services.AddSingleton(_proyeccionOverride);
            }

            using var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            scope.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Database.EnsureCreated();
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (var archivo in new[] { _dbPath, $"{_dbPath}-wal", $"{_dbPath}-shm" })
        {
            try
            {
                File.Delete(archivo);
            }
            catch (IOException)
            {
            }
        }
    }

    public static HttpRequestMessage Solicitud(HttpMethod metodo, string ruta, string rol, object? cuerpo = null)
    {
        var req = new HttpRequestMessage(metodo, ruta);
        req.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString());
        req.Headers.Add("X-Actor-Rol", rol);
        if (cuerpo is not null)
        {
            req.Content = JsonContent.Create(cuerpo);
        }

        return req;
    }
}
