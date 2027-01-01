using System.Text;
using Ascenso.Messaging.Outbox.RabbitMq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Ascenso.S2.CatalogoFondos.Infrastructure.Mensajeria;

/// <summary>
/// Consumidor RabbitMQ de S2 suscrito a la cola dedicada <c>s2.presupuesto-eventos</c>
/// sobre el exchange topic <c>ascenso.eventos</c> para mantener sincronizado <c>PresupuestoPrograma</c>.
/// Permanece inactivo si <c>RabbitMq:Host</c> no está configurado.
/// </summary>
public sealed class ConsumidorEventosCatalogoRabbitMqWorker : BackgroundService
{
    public const string NombreCola = ProcesadorEventosPresupuesto.NombreConsumidor;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<ConsumidorEventosCatalogoRabbitMqWorker> _logger;

    public ConsumidorEventosCatalogoRabbitMqWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqOptions> options,
        ILogger<ConsumidorEventosCatalogoRabbitMqWorker> logger)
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
                "ConsumidorEventosCatalogoRabbitMqWorker inactivo porque RabbitMq:Host no está configurado.");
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

                await channel.ExchangeDeclareAsync(
                    exchange: _options.ExchangeName,
                    type: ExchangeType.Topic,
                    durable: true,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);

                await channel.QueueDeclareAsync(
                    queue: NombreCola,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    arguments: null,
                    cancellationToken: stoppingToken);

                foreach (var routingKey in ProcesadorEventosPresupuesto.RoutingKeysSoportadas)
                {
                    await channel.QueueBindAsync(
                        queue: NombreCola,
                        exchange: _options.ExchangeName,
                        routingKey: routingKey,
                        arguments: null,
                        cancellationToken: stoppingToken);
                }

                await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, ea) =>
                {
                    var payloadJson = Encoding.UTF8.GetString(ea.Body.ToArray());
                    var eventType = !string.IsNullOrWhiteSpace(ea.BasicProperties.Type)
                        ? ea.BasicProperties.Type
                        : ea.RoutingKey;
                    var eventId = Guid.TryParse(ea.BasicProperties.MessageId, out var parsed)
                        ? parsed
                        : Guid.NewGuid();

                    try
                    {
                        using var scope = _scopeFactory.CreateScope();
                        var procesador = scope.ServiceProvider.GetRequiredService<ProcesadorEventosPresupuesto>();
                        var resultado = await procesador.ProcesarEventoAsync(eventId, eventType, payloadJson, stoppingToken);

                        _logger.LogInformation(
                            "S2 consumió {EventType} ({EventId}) -> {Resultado}.",
                            eventType,
                            eventId,
                            resultado);

                        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogWarning(
                            ex,
                            "Error al procesar {EventType} ({EventId}) en S2; se reencola.",
                            eventType,
                            eventId);
                        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
                    }
                };

                await channel.BasicConsumeAsync(
                    queue: NombreCola,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                await Task.Delay(Timeout.Infinite, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Error de conexión en ConsumidorEventosCatalogoRabbitMqWorker; reintento en 5s.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            finally
            {
                if (channel is not null)
                {
                    await channel.DisposeAsync();
                }

                if (connection is not null)
                {
                    await connection.DisposeAsync();
                }
            }
        }
    }
}
