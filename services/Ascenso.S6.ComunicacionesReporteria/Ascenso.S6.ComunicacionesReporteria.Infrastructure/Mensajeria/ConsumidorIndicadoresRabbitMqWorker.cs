using System.Text;
using Ascenso.Messaging.Outbox.RabbitMq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Mensajeria;

/// <summary>
/// Consumidor RabbitMQ del panel de indicadores por programa (cola <c>s6.indicadores</c>, RF-40).
/// Escucha el exchange topic <c>ascenso.eventos</c> con las routing keys de
/// <see cref="ProyectorIndicadores.EventosConsumidos"/>. Queda inactivo si <c>RabbitMq:Host</c> está vacío.
/// </summary>
public sealed class ConsumidorIndicadoresRabbitMqWorker : BackgroundService
{
    public const string NombreCola = ProyectorIndicadores.NombreConsumidor;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<ConsumidorIndicadoresRabbitMqWorker> _logger;

    public ConsumidorIndicadoresRabbitMqWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqOptions> options,
        ILogger<ConsumidorIndicadoresRabbitMqWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.EstaHabilitado)
        {
            _logger.LogInformation(
                "ConsumidorIndicadoresRabbitMqWorker inactivo porque RabbitMq:Host no está configurado.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            IConnection? connection = null;
            IChannel? channel = null;

            try
            {
                var factory = new ConnectionFactory
                {
                    HostName = _options.Host,
                    Port = _options.Port,
                    VirtualHost = string.IsNullOrWhiteSpace(_options.VirtualHost) ? "/" : _options.VirtualHost,
                    UserName = _options.UserName,
                    Password = _options.Password,
                    AutomaticRecoveryEnabled = true
                };

                connection = await factory.CreateConnectionAsync(stoppingToken);
                channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

                await channel.ExchangeDeclareAsync(_options.ExchangeName, ExchangeType.Topic, durable: true, autoDelete: false, arguments: null, cancellationToken: stoppingToken);
                await channel.QueueDeclareAsync(NombreCola, durable: true, exclusive: false, autoDelete: false, arguments: null, cancellationToken: stoppingToken);

                foreach (var routingKey in ProyectorIndicadores.EventosConsumidos)
                {
                    await channel.QueueBindAsync(NombreCola, _options.ExchangeName, routingKey, arguments: null, cancellationToken: stoppingToken);
                }

                await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    var payloadJson = Encoding.UTF8.GetString(ea.Body.ToArray());
                    var eventType = !string.IsNullOrWhiteSpace(ea.BasicProperties.Type) ? ea.BasicProperties.Type : ea.RoutingKey;

                    if (!Guid.TryParse(ea.BasicProperties.MessageId, out var eventId))
                    {
                        _logger.LogWarning("Mensaje {EventType} sin MessageId válido; se descarta para preservar idempotencia.", eventType);
                        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, stoppingToken);
                        return;
                    }

                    try
                    {
                        using var scope = _scopeFactory.CreateScope();
                        var proyector = scope.ServiceProvider.GetRequiredService<ProyectorIndicadores>();
                        var instante = ConsumidorConsolidadoInstitucionalRabbitMqWorker.InstanteDelMensaje(
                            ea.BasicProperties.Timestamp.UnixTime, DateTimeOffset.UtcNow);
                        var resultado = await proyector.ProcesarEventoAsync(eventId, eventType, payloadJson, instante, stoppingToken);

                        _logger.LogInformation("S6 indicadores consumió {EventType} ({EventId}) -> {Resultado}.", eventType, eventId, resultado);
                        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogWarning(ex, "Error proyectando {EventType} ({EventId}) en indicadores. Se reencolará.", eventType, eventId);
                        await Task.Delay(1000, stoppingToken);
                        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, stoppingToken);
                    }
                };

                await channel.BasicConsumeAsync(NombreCola, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
                _logger.LogInformation("S6 escuchando la cola '{Cola}' del panel de indicadores.", NombreCola);

                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo conectar el consumidor del panel de indicadores. Reintentando en 5 segundos...");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
            finally
            {
                if (channel is not null) { try { await channel.DisposeAsync(); } catch { } }
                if (connection is not null) { try { await connection.DisposeAsync(); } catch { } }
            }
        }
    }
}
