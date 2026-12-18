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
/// Consumidor RabbitMQ del consolidado institucional (cola <c>s6.consolidado-institucional</c>, RF-34).
/// Escucha el exchange topic <c>ascenso.eventos</c> con las routing keys de
/// <see cref="ProyectorConsolidadoInstitucional.EventosConsumidos"/>. Si <c>RabbitMq:Host</c> está vacío queda
/// inactivo, igual que el consumidor de RF-33. No confirma el mensaje antes de guardar el efecto y el Inbox.
/// </summary>
public sealed class ConsumidorConsolidadoInstitucionalRabbitMqWorker : BackgroundService
{
    public const string NombreCola = ProyectorConsolidadoInstitucional.NombreConsumidor;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<ConsumidorConsolidadoInstitucionalRabbitMqWorker> _logger;

    public ConsumidorConsolidadoInstitucionalRabbitMqWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqOptions> options,
        ILogger<ConsumidorConsolidadoInstitucionalRabbitMqWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Instante del evento: el <c>Timestamp</c> AMQP que pone el Outbox o, si falta, el de recepción.</summary>
    public static DateTimeOffset InstanteDelMensaje(long timestampUnixSegundos, DateTimeOffset recepcion) =>
        timestampUnixSegundos > 0 ? DateTimeOffset.FromUnixTimeSeconds(timestampUnixSegundos) : recepcion;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.EstaHabilitado)
        {
            _logger.LogInformation(
                "ConsumidorConsolidadoInstitucionalRabbitMqWorker inactivo porque RabbitMq:Host no está configurado.");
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

                foreach (var routingKey in ProyectorConsolidadoInstitucional.EventosConsumidos)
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
                        _logger.LogWarning("Mensaje {EventType} sin MessageId válido; se descarta para no romper la idempotencia.", eventType);
                        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, stoppingToken);
                        return;
                    }

                    try
                    {
                        using var scope = _scopeFactory.CreateScope();
                        var proyector = scope.ServiceProvider.GetRequiredService<ProyectorConsolidadoInstitucional>();
                        var instante = InstanteDelMensaje(ea.BasicProperties.Timestamp.UnixTime, DateTimeOffset.UtcNow);
                        var resultado = await proyector.ProcesarEventoAsync(eventId, eventType, payloadJson, instante, stoppingToken);

                        _logger.LogInformation("S6 consolidado consumió {EventType} ({EventId}) -> {Resultado}.", eventType, eventId, resultado);
                        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogWarning(ex, "Error proyectando {EventType} ({EventId}) en el consolidado. Se reencolará.", eventType, eventId);
                        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, stoppingToken);
                    }
                };

                await channel.BasicConsumeAsync(NombreCola, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
                _logger.LogInformation("S6 escuchando la cola '{Cola}' del consolidado institucional.", NombreCola);

                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo conectar el consumidor del consolidado institucional. Reintentando en 5 segundos...");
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
