using System.Net.Http.Json;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.EstadoFinanciero;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.S6.ComunicacionesReporteria.IntegrationTests.EstadoFinanciero;

public sealed class EstadoFinancieroApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"ascenso_s6_rf23_{Guid.NewGuid():N}.db");
    private readonly bool _lecturaEnMemoria;
    private readonly bool _desactivarWorkerExportacion;

    public EstadoFinancieroApiFactory(bool lecturaEnMemoria = true, bool desactivarWorkerExportacion = false)
    {
        _lecturaEnMemoria = lecturaEnMemoria;
        _desactivarWorkerExportacion = desactivarWorkerExportacion;
        SQLitePCL.Batteries_V2.Init();
    }

    public EstadoFinancieroEnMemoria? Almacen { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var connectionString = $"Data Source={_dbPath};Default Timeout=5";
            services.RemoveAll<DbContextOptions<ComunicacionesDbContext>>();
            services.RemoveAll<ComunicacionesDbContext>();
            services.AddDbContext<ComunicacionesDbContext>(options => options.UseSqlite(connectionString));

            if (_lecturaEnMemoria)
            {
                Almacen = new EstadoFinancieroEnMemoria();
                services.RemoveAll<IProyeccionEstadoFinanciero>();
                services.RemoveAll<IRepositorioExportacionesFinancieras>();
                services.RemoveAll<IConsultaEstadoFinanciero>();
                services.RemoveAll<IAlmacenamientoExportacionFinanciera>();
                services.RemoveAll<IEscritorProyeccionEstadoFinanciero>();

                services.AddSingleton(Almacen);
                services.AddSingleton<IProyeccionEstadoFinanciero>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());
                services.AddSingleton<IRepositorioExportacionesFinancieras>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());
                services.AddSingleton<IConsultaEstadoFinanciero>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());
                services.AddSingleton<IAlmacenamientoExportacionFinanciera>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());
                services.AddSingleton<IEscritorProyeccionEstadoFinanciero>(sp => sp.GetRequiredService<EstadoFinancieroEnMemoria>());
            }

            if (_desactivarWorkerExportacion)
            {
                var worker = services.FirstOrDefault(d =>
                    d.ImplementationType?.Name == "ProcesadorExportacionesFinancierasWorker");
                if (worker is not null)
                {
                    services.Remove(worker);
                }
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

    public static HttpRequestMessage Solicitud(
        HttpMethod metodo,
        string ruta,
        string? rol,
        Guid[]? programas = null,
        object? cuerpo = null)
    {
        var req = new HttpRequestMessage(metodo, ruta);
        if (rol is not null)
        {
            req.Headers.Add("X-Actor-Usuario-Id", Guid.NewGuid().ToString());
            req.Headers.Add("X-Actor-Rol", rol);
        }

        if (programas is { Length: > 0 })
        {
            req.Headers.Add("X-Actor-Programas", string.Join(",", programas));
        }

        if (cuerpo is not null)
        {
            req.Content = JsonContent.Create(cuerpo);
        }

        return req;
    }
}
