using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Servicios;
using Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;
using Ascenso.SharedKernel.TiposBase;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Lectura.LineaTiempo;

/// <summary>
/// Registro de la proyección linea_tiempo_beca (RF-28). Reutiliza la conexión compartida
/// <c>AddLecturaMongo</c>; si MongoDB no está configurado, las consultas responden «no disponible».
/// </summary>
public static class LineaTiempoDependencyInjection
{
    public static IServiceCollection AddLineaTiempoBeca(this IServiceCollection services)
    {
        services.AddScoped<IProyeccionLineaTiempo>(sp =>
            sp.GetService<IMongoDatabase>() is { } db ? new ProyeccionLineaTiempoMongo(db) : new LineaTiempoNoDisponible());
        services.AddScoped<IConsultaLineaTiempo>(sp =>
            sp.GetService<IMongoDatabase>() is { } db ? new ConsultaLineaTiempoMongo(db) : new LineaTiempoNoDisponible());

        services.AddScoped<ProyectorLineaTiempoBeca>();
        services.AddHostedService<InicializadorIndicesLineaTiempo>();
        services.AddHostedService<ConsumidorLineaTiempoBecaRabbitMqWorker>();
        return services;
    }
}

/// <summary>Crea los índices de linea_tiempo_beca al arrancar, si MongoDB está configurado.</summary>
public sealed class InicializadorIndicesLineaTiempo(
    IServiceProvider servicios,
    ILogger<InicializadorIndicesLineaTiempo> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (servicios.GetService<IMongoDatabase>() is not { } db)
        {
            logger.LogInformation("Línea de tiempo (RF-28) sin MongoDB configurado: no se crean índices.");
            return;
        }

        try
        {
            await ColeccionesLineaTiempo.AsegurarIndicesAsync(db, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "No se pudieron crear los índices de linea_tiempo_beca; se reintentará al reiniciar.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>
/// Implementación de los puertos cuando la base de lectura no está configurada: responde «no disponible» (503)
/// en lugar de fallar al resolver dependencias.
/// </summary>
public sealed class LineaTiempoNoDisponible : IConsultaLineaTiempo, IProyeccionLineaTiempo
{
    public const string Codigo = "LECTURA_NO_DISPONIBLE";
    public const string Mensaje = "La información no está disponible en este momento. Intenta más tarde.";

    private static ExcepcionDeDominio Error() => new(Mensaje, Codigo);

    public Task<PaginaResultados<BecaConsultableLineaTiempo>> ListarBecasAsync(AlcanceLineaTiempo alcance, Guid? programaId, int pagina, int tamanoPagina, CancellationToken ct = default) => throw Error();

    public Task<PaginaLineaTiempoBeca?> ObtenerLineaTiempoAsync(AlcanceLineaTiempo alcance, Guid becaId, int pagina, int tamanoPagina, bool descendente = false, CancellationToken ct = default) => throw Error();

    public Task<EventoLineaTiempoVisible?> ObtenerEventoAsync(AlcanceLineaTiempo alcance, Guid becaId, Guid eventoId, CancellationToken ct = default) => throw Error();

    public Task<bool> ConsumoRegistradoAsync(string consumidor, Guid eventId, CancellationToken ct = default) => throw Error();

    public Task<CabeceraLineaTiempoBeca?> ObtenerCabeceraAsync(Guid becaId, CancellationToken ct = default) => throw Error();

    public Task GuardarCabeceraAsync(CabeceraLineaTiempoBeca cabecera, CancellationToken ct = default) => throw Error();

    public Task<bool> AgregarEventoSiNoExisteAsync(EventoLineaTiempo evento, CancellationToken ct = default) => throw Error();

    public Task RegistrarConsumoAsync(string consumidor, Guid eventId, string tipoEvento, DateTimeOffset procesadoEnUtc, CancellationToken ct = default) => throw Error();
}
