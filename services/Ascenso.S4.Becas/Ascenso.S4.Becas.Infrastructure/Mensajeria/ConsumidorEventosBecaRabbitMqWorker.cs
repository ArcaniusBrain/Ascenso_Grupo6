using System.Text;
using Ascenso.Messaging.Outbox.RabbitMq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Ascenso.S4.Becas.Infrastructure.Mensajeria;

/// <summary>
/// Consumidor RabbitMQ de S4 que escucha sus propios eventos de <c>Beca</c> en el exchange topic <c>ascenso.eventos</c>
/// y los entrega a <see cref="ProcesadorEventosBeneficios"/> (excluir-beca-revocada-del-doble-beneficio, ADR-13).
/// También recibe <c>PoliticaConsecuenciasConfigurada.v1</c> (S2) e <c>IncumplimientoDetectado.v1</c> (S5) y los entrega a
/// <see cref="ProcesadorReferenciasConsecuencias"/> (aplicar-consecuencia-incumplimiento, RF-25, HU-25.2), y
/// <c>CumplimientoEvaluado.v1</c> (S5) a <see cref="ProyectorCumplimientoBecas"/> (resolver-solicitud-renovacion, RF-26), y
/// <c>CondicionesPermanenciaConfiguradas.v1</c> (S2) a <see cref="ProcesadorCondicionesPrograma"/> (pausar-y-reactivar-beca, RF-27).
/// Mismo patrón que el consumidor de S5: un alcance de DI por mensaje, <i>ack</i> al procesar y <i>nack</i> con
/// reencolado ante un error. Si <c>RabbitMq:Host</c> está vacío, permanece inactivo.
/// </summary>
public sealed class ConsumidorEventosBecaRabbitMqWorker : BackgroundService
{
    public const string NombreCola = ProcesadorEventosBeneficios.NombreConsumidor;

    /// <summary>
    /// RF-26 agregó <c>BecaInactivada.v1</c> (también lo produce la pausa vencida de RF-27) y <c>CumplimientoEvaluado.v1</c>;
    /// RF-27 agregó <c>CondicionesPermanenciaConfiguradas.v1</c> (S2). <c>BecaConcluida.v1</c> queda pendiente.
    /// </summary>
    private static readonly string[] RoutingKeys =
    [
        ProcesadorEventosBeneficios.EventoBecaRevocada,
        ProcesadorEventosBeneficios.EventoBecaInactivada,
        ProcesadorReferenciasConsecuencias.EventoPoliticaConsecuencias,
        ProcesadorReferenciasConsecuencias.EventoIncumplimientoDetectado,
        ProyectorCumplimientoBecas.EventoCumplimientoEvaluado,
        ProcesadorCondicionesPrograma.EventoCondicionesPermanencia,
        ProcesadorInicioPeriodo.EventoPeriodoMarcadoActual,
        ProcesadorCostoMatricula.EventoCostoMatriculaVigente,
        ProcesadorReferenciasExternasS4.EventoPostulacionSeleccionada,
        ProcesadorReferenciasExternasS4.EventoUsuarioRegistrado,
        ProcesadorReferenciasExternasS4.EventoConvenioUniversidadActualizado,
        ProcesadorReferenciasExternasS4.EventoProgramaActualizado,
        ProcesadorReferenciasExternasS4.EventoCompromisoRequerido,
        ProcesadorReferenciasExternasS4.EventoAporteRegistrado
    ];

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqOptions _options;
    private readonly ILogger<ConsumidorEventosBecaRabbitMqWorker> _logger;

    public ConsumidorEventosBecaRabbitMqWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqOptions> options,
        ILogger<ConsumidorEventosBecaRabbitMqWorker> logger)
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
                "ConsumidorEventosBecaRabbitMqWorker inactivo porque RabbitMq:Host no está configurado.");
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

                foreach (var routingKey in RoutingKeys)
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
                        ResultadoConsumoEvento resultado = ResultadoConsumoEvento.EVENTO_NO_RELEVANTE;
                        var procesadoPorAlgunConsumidor = false;

                        if (ProcesadorReferenciasExternasS4.EsRelevante(eventType))
                        {
                            resultado = await scope.ServiceProvider.GetRequiredService<ProcesadorReferenciasExternasS4>()
                                .ProcesarEventoAsync(eventId, eventType, payloadJson, stoppingToken);
                            procesadoPorAlgunConsumidor = true;
                        }

                        if (ProcesadorCondicionesPrograma.EsRelevante(eventType))
                        {
                            resultado = await scope.ServiceProvider.GetRequiredService<ProcesadorCondicionesPrograma>()
                                .ProcesarEventoAsync(eventId, eventType, payloadJson, stoppingToken);
                            procesadoPorAlgunConsumidor = true;
                        }

                        if (!procesadoPorAlgunConsumidor)
                        {
                            resultado = ProcesadorCostoMatricula.EsRelevante(eventType)
                                ? await scope.ServiceProvider.GetRequiredService<ProcesadorCostoMatricula>()
                                    .ProcesarEventoAsync(eventId, eventType, payloadJson, stoppingToken)
                                : ProcesadorInicioPeriodo.EsRelevante(eventType)
                                    ? await scope.ServiceProvider.GetRequiredService<ProcesadorInicioPeriodo>()
                                        .ProcesarEventoAsync(eventId, eventType, payloadJson, stoppingToken)
                                    : ProcesadorReferenciasConsecuencias.EsRelevante(eventType)
                                        ? await scope.ServiceProvider.GetRequiredService<ProcesadorReferenciasConsecuencias>()
                                            .ProcesarEventoAsync(eventId, eventType, payloadJson, stoppingToken)
                                        : ProyectorCumplimientoBecas.EsRelevante(eventType)
                                            ? await scope.ServiceProvider.GetRequiredService<ProyectorCumplimientoBecas>()
                                                .ProcesarEventoAsync(eventId, eventType, payloadJson, stoppingToken)
                                            : await scope.ServiceProvider.GetRequiredService<ProcesadorEventosBeneficios>()
                                                .ProcesarEventoAsync(eventId, eventType, payloadJson, stoppingToken);
                        }

                        _logger.LogInformation(
                            "S4 RabbitMQ consumió {EventType} ({EventId}) -> {Resultado}.",
                            eventType,
                            eventId,
                            resultado);

                        await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        // Incluye el conflicto de versión con una aceptación simultánea: al reintentar se relee el agregado.
                        _logger.LogWarning(
                            ex,
                            "Error procesando evento {EventType} ({EventId}) en S4. Se reencolará.",
                            eventType,
                            eventId);

                        await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, stoppingToken);
                    }
                };

                await channel.BasicConsumeAsync(
                    queue: NombreCola,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                _logger.LogInformation(
                    "S4 escuchando cola RabbitMQ '{Cola}' en exchange '{Exchange}' ({Host}:{Port}).",
                    NombreCola,
                    _options.ExchangeName,
                    _options.Host,
                    _options.Port);

                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "No se pudo conectar el consumidor RabbitMQ de S4. Reintentando en 5 segundos...");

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
