using System.Threading.Channels;
using Ascenso.S6.ComunicacionesReporteria.Application.CasosDeUso.Notificaciones;
using Ascenso.S6.ComunicacionesReporteria.Application.Puertos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Modelos;
using Ascenso.S6.ComunicacionesReporteria.Domain.Repositorios;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Notificaciones;

/// <summary>
/// Cola acotada en memoria basada en <see cref="Channel{T}"/> para despachar notificaciones en segundo plano
/// sin bloquear el camino transaccional (HU-29.2).
/// </summary>
public sealed class ColaDespachoNotificacionesChannel : IColaDespachoNotificaciones
{
    private readonly Channel<Guid> _channel = Channel.CreateBounded<Guid>(
        new BoundedChannelOptions(10_000)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });

    public ChannelReader<Guid> Reader => _channel.Reader;

    public ValueTask EncolarEnvioAsync(Guid registroEnvioId, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(registroEnvioId, ct);

    public async ValueTask EncolarEnviosAsync(IReadOnlyCollection<Guid> registroEnvioIds, CancellationToken ct = default)
    {
        foreach (var id in registroEnvioIds)
        {
            await _channel.Writer.WriteAsync(id, ct);
        }
    }
}

/// <summary>
/// Worker en segundo plano que despacha <see cref="Domain.Agregados.RegistroEnvio"/> pendientes con:
/// - recuperación al arranque de pendientes tras interrupciones (HU-29.2 Escenario 7),
/// - throttling configurable (<see cref="NotificacionesOptions.MaxEnviosPorSegundo"/>),
/// - reintentos con backoff exponencial solo sobre envíos fallidos (HU-29.2 Escenario 4).
/// </summary>
public sealed class DespachadorNotificacionesWorker : BackgroundService
{
    private readonly ColaDespachoNotificacionesChannel _cola;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly NotificacionesOptions _options;
    private readonly ILogger<DespachadorNotificacionesWorker> _logger;

    public DespachadorNotificacionesWorker(
        ColaDespachoNotificacionesChannel cola,
        IServiceScopeFactory scopeFactory,
        IOptions<NotificacionesOptions> options,
        ILogger<DespachadorNotificacionesWorker> logger)
    {
        _cola = cola;
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await ReanudarPendientesAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Error al recuperar envíos pendientes al iniciar DespachadorNotificacionesWorker.");
        }

        var intervaloMinimo = _options.MaxEnviosPorSegundo > 0
            ? TimeSpan.FromSeconds(1.0 / _options.MaxEnviosPorSegundo)
            : TimeSpan.Zero;

        await foreach (var envioId in _cola.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcesarUnEnvioAsync(envioId, stoppingToken);

                if (intervaloMinimo > TimeSpan.Zero)
                {
                    await Task.Delay(intervaloMinimo, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error despachando RegistroEnvio {RegistroEnvioId}.", envioId);
            }
        }
    }

    /// <summary>
    /// Recupera desde persistencia los registros <c>PENDIENTE</c> en lotes paginados y los procesa
    /// de forma idempotente (HU-29.2 Escenario 7).
    /// </summary>
    public async Task<int> ReanudarPendientesAsync(CancellationToken ct = default)
    {
        var tamanoLote = Math.Max(1, _options.TamanoLote);
        var procesados = 0;

        while (!ct.IsCancellationRequested)
        {
            IReadOnlyList<Guid> idsPendientes;
            using (var scope = _scopeFactory.CreateScope())
            {
                var repo = scope.ServiceProvider.GetRequiredService<IRepositorioNotificaciones>();
                var lote = await repo.ListarEnviosPendientesAsync(tamanoLote, ct);
                idsPendientes = lote.Select(e => e.Id).ToArray();
            }

            if (idsPendientes.Count == 0)
            {
                break;
            }

            foreach (var id in idsPendientes)
            {
                await ProcesarUnEnvioAsync(id, ct);
                procesados++;
            }
        }

        return procesados;
    }

    public async Task<EstadoEnvio?> ProcesarUnEnvioAsync(Guid registroEnvioId, CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var estado = await mediator.Send(new EjecutarEnvioPendienteCommand(registroEnvioId), ct);

        if (estado == EstadoEnvio.FALLIDO && _options.MaxReintentos > 1)
        {
            var repo = scope.ServiceProvider.GetRequiredService<IRepositorioNotificaciones>();
            var envio = await repo.ObtenerEnvioPorIdAsync(registroEnvioId, ct);
            if (envio is not null && envio.Intentos < _options.MaxReintentos)
            {
                var esperaSegundos = Math.Max(1, _options.BackoffBaseSegundos) * (int)Math.Pow(2, Math.Max(0, envio.Intentos - 1));
                _ = ProgramarReintentoConBackoffAsync(registroEnvioId, TimeSpan.FromSeconds(esperaSegundos), ct);
            }
        }

        return estado;
    }

    private async Task ProgramarReintentoConBackoffAsync(Guid registroEnvioId, TimeSpan espera, CancellationToken ct)
    {
        try
        {
            await Task.Delay(espera, ct);
            using var scope = _scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<IRepositorioNotificaciones>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnidadTrabajoComunicaciones>();
            var reloj = scope.ServiceProvider.GetRequiredService<Ascenso.SharedKernel.Tiempo.IRelojNegocio>();

            var envio = await repo.ObtenerEnvioPorIdAsync(registroEnvioId, ct);
            if (envio is not null && envio.Estado == EstadoEnvio.FALLIDO && envio.Intentos < _options.MaxReintentos)
            {
                envio.PrepararReintento(reloj.AhoraUtc);
                await uow.GuardarCambiosAsync(ct);
                await _cola.EncolarEnvioAsync(registroEnvioId, ct);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error programando reintento con backoff para {RegistroEnvioId}.", registroEnvioId);
        }
    }
}
