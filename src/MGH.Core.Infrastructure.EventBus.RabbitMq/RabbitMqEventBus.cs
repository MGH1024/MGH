using System.Text;
using MGH.Core.Domain.Abstractions.Events;
using MGH.Core.Domain.Events;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using MGH.Core.Infrastructure.Persistence.Entities;
using MGH.Core.Infrastructure.EventBus.RabbitMq.Connections;
using MGH.Core.Infrastructure.EventBus.RabbitMq.Helpers;
using MGH.Core.Infrastructure.Persistence.Base;

namespace MGH.Core.Infrastructure.EventBus.RabbitMq
{
    /// <summary>
    /// Implements the event bus using RabbitMQ.
    /// Supports publishing events directly or via an outbox,
    /// and consuming events with automatic acknowledgement and error handling.
    /// </summary>
    public class RabbitMqEventBus : IEventBus, IOutboxMessagePublisher
    {
        private readonly RabbitMqOptions _options;
        private readonly ILogger<RabbitMqEventBus> _logger;
        private readonly IServiceProvider _serviceProvider;
        private readonly IRabbitConnection _rabbitConnection;
        private readonly IRabbitMqDeclarer _rabbitMqDeclarer;

        /// <summary>
        /// Initializes a new instance of the <see cref="RabbitMqEventBus"/> class.
        /// </summary>
        /// <param name="logger">Logger for events and errors.</param>
        /// <param name="serviceProvider">The service provider for resolving dependencies.</param>
        /// <param name="options">RabbitMQ configuration options.</param>
        /// <param name="rabbitConnection">RabbitMQ connection service.</param>
        /// <param name="rabbitMqDeclarer">RabbitMQ declarer to bind exchanges and queues.</param>
        /// <exception cref="ArgumentNullException">Thrown when required parameters or configuration are missing.</exception>
        public RabbitMqEventBus(
            ILogger<RabbitMqEventBus> logger,
            IServiceProvider serviceProvider,
            IOptions<RabbitMqOptions> options,
            IRabbitConnection rabbitConnection,
            IRabbitMqDeclarer rabbitMqDeclarer)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));

            _options = options.Value ??
                       throw new ArgumentNullException(nameof(options), "RabbitMQ configuration is missing.");

            if (_options.EventBus == null)
                throw new ArgumentNullException(nameof(_options.EventBus), "Event Bus section is missing.");

            if (string.IsNullOrWhiteSpace(_options.EventBus.ExchangeName))
                throw new ArgumentNullException(nameof(_options.EventBus.ExchangeName),
                    "Exchange name is null or empty.");
            if (string.IsNullOrWhiteSpace(_options.EventBus.ExchangeType))
                throw new ArgumentNullException(nameof(_options.EventBus.ExchangeType),
                    "Exchange type is null or empty.");
            if (string.IsNullOrWhiteSpace(_options.EventBus.QueueName))
                throw new ArgumentNullException(nameof(_options.EventBus.QueueName), "Queue name is null or empty.");

            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _rabbitConnection = rabbitConnection ?? throw new ArgumentNullException(nameof(rabbitConnection));
            _rabbitMqDeclarer = rabbitMqDeclarer ?? throw new ArgumentNullException(nameof(rabbitMqDeclarer));

            _rabbitConnection.ConnectServiceAsync();
            _rabbitMqDeclarer.BindExchangesAndQueuesAsync();
            _rabbitMqDeclarer.EndToEndExchangeBindingAsync();
        }

        /// <summary>
        /// Publishes a collection of events using the specified publish mode.
        /// </summary>
        /// <typeparam name="T">The type of event.</typeparam>
        /// <param name="mode">The publishing mode (Direct or Outbox).</param>
        /// <param name="models">The collection of event instances to publish.</param>
        /// <param name="cancellationToken">Cancellation token for async operations.</param>
        /// <exception cref="ArgumentException">Thrown when the collection is null or empty.</exception>
        public async Task PublishAsync<T>(
            PublishMode mode,
            IEnumerable<T> models,
            CancellationToken cancellationToken = default) where T : IEventMetadata
        {
            var enumerable = models.ToList();
            if (models == null || !enumerable.Any())
                throw new ArgumentException("The collection of models cannot be null or empty.", nameof(models));

            switch (mode)
            {
                case PublishMode.Direct:
                    await PublishDirectAsync(enumerable);
                    break;

                case PublishMode.Outbox:
                    await PublishToOutboxAsync(enumerable, cancellationToken);
                    break;

                default:
                    throw new NotSupportedException("Unknown publish mode.");
            }
        }

        /// <summary>
        /// Publishes a single event using the specified publish mode.
        /// </summary>
        /// <typeparam name="T">The type of event.</typeparam>
        /// <param name="model">The event instance to publish.</param>
        /// <param name="mode">The publishing mode (Direct or Outbox).</param>
        /// <param name="cancellationToken">Cancellation token for async operations.</param>
        /// <exception cref="ArgumentException">Thrown when the model is null.</exception>
        public async Task PublishAsync<T>(
            T model,
            PublishMode mode,
            CancellationToken cancellationToken = default) where T : IEventMetadata
        {
            if (model == null)
                throw new ArgumentException("The model cannot be null.", nameof(model));

            switch (mode)
            {
                case PublishMode.Direct:
                    await PublishDirectAsync(model);
                    break;

                case PublishMode.Outbox:
                    await PublishToOutboxAsync(model, cancellationToken);
                    break;

                default:
                    throw new NotSupportedException("Unknown publish mode.");
            }
        }

        /// <summary>
        /// Consumes events of type <typeparamref name="T"/> using a custom handler.
        /// </summary>
        /// <typeparam name="T">The type of event to consume.</typeparam>
        /// <param name="handler">Async handler function for the event.</param>
        public async Task ConsumeAsync<T>(Func<T, Task> handler) where T : IEventMetadata
        {
            await _rabbitConnection.ConnectServiceAsync();
            var channel = await _rabbitConnection.GetConsumeChannelAsync();
            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += async (model, ea) =>
            {
                try
                {
                    var message = EventBusJsonHelper.DeserializeEventBusEvent<T>(ea.Body.ToArray());
                    if (message != null)
                        await handler(message);

                    await channel.BasicAckAsync(ea.DeliveryTag, false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error handling event of type {EventType}.", typeof(T).Name);
                    await channel.BasicNackAsync(ea.DeliveryTag, false, false);
                }
            };

            await channel.BasicConsumeAsync(_options.EventBus.QueueName, false, consumer);
        }

        /// <summary>
        /// Consumes events of type <typeparamref name="T"/> using a registered handler from the service provider.
        /// </summary>
        /// <typeparam name="T">The type of event to consume.</typeparam>
        public async Task ConsumeAsync<T>() where T : IEventMetadata
        {
            await _rabbitConnection.ConnectServiceAsync();
            var channel = await _rabbitConnection.GetConsumeChannelAsync();
            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += async (model, ea) =>
            {
                using var scope = _serviceProvider.CreateScope();
                try
                {
                    var handler = scope.ServiceProvider.GetService<IEventHandler<T>>();
                    if (handler == null)
                        throw new InvalidOperationException($"Handler for event type {typeof(T).Name} not registered.");

                    var message = EventBusJsonHelper.DeserializeEventBusEvent<T>(ea.Body.ToArray());
                    if (message == null)
                    {
                        await channel.BasicNackAsync(ea.DeliveryTag, false, false);
                        return;
                    }

                    await handler.HandleAsync(message);
                    await channel.BasicAckAsync(ea.DeliveryTag, false);
                }
                catch (Exception ex)
                {
                    var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                    _logger.LogError(ex,
                        "Error handling message for type {EventType}. Raw message: {RawMessage}",
                        typeof(T).Name, json);

                    await channel.BasicNackAsync(ea.DeliveryTag, false, false);
                }
            };

            await channel.BasicConsumeAsync(queue: _options.EventBus.QueueName, autoAck: false, consumer: consumer);
        }

        #region Private Helpers

        public async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(message);
            if (string.IsNullOrWhiteSpace(message.Type) || string.IsNullOrWhiteSpace(message.Payload))
                throw new ArgumentException("The outbox message must have a type and payload.", nameof(message));

            var eventTypeName = message.Type.Split('.').Last().Split('+').Last();
            if (!_options.EventBus.RoutingKeys.TryGetValue(eventTypeName, out var routingKey))
                throw new InvalidOperationException($"Routing key for event '{eventTypeName}' not found in configuration.");

            await _rabbitConnection.ConnectServiceAsync();
            await using var channel = await _rabbitConnection.GetPublishChannelAsync();
            var properties = new BasicProperties
            {
                Type = eventTypeName,
                ContentType = "application/json",
                MessageId = message.Id.ToString(),
                Persistent = true,
                Timestamp = new AmqpTimestamp(
                    new DateTimeOffset(DateTime.SpecifyKind(message.OccurredOn, DateTimeKind.Utc))
                        .ToUnixTimeSeconds())
            };

            await channel.BasicPublishAsync(
                exchange: _options.EventBus.ExchangeName,
                mandatory: true,
                routingKey: routingKey,
                basicProperties: properties,
                body: Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken: cancellationToken);
        }

        private async Task PublishDirectAsync<T>(T model) where T : IEventMetadata
        {
            await _rabbitConnection.ConnectServiceAsync();
            await using var channel = await _rabbitConnection.GetPublishChannelAsync();

            var basicProperties = new BasicProperties
            {
                Type = typeof(T).Name,
                ContentType = "application/json",
                MessageId = Guid.NewGuid().ToString(),
                CorrelationId = Guid.NewGuid().ToString(),
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
            };

            var messageByte = EventBusJsonHelper.SerializeEventBusEvent(model);

            var routingKey = GetRoutingKey(typeof(T));

            await channel.BasicPublishAsync(
                exchange: _options.EventBus.ExchangeName,
                mandatory: false,
                routingKey: routingKey,
                basicProperties: basicProperties,
                body: messageByte);
        }

        private async Task PublishDirectAsync<T>(IEnumerable<T> models) where T : IEventMetadata
        {
            await _rabbitConnection.ConnectServiceAsync();
            await using var channel = await _rabbitConnection.GetPublishChannelAsync();

            var routingKey = GetRoutingKey(typeof(T));
            var basicProperties = new BasicProperties
            {
                Type = typeof(T).Name,
                ContentType = "application/json",
                MessageId = Guid.NewGuid().ToString(),
                CorrelationId = Guid.NewGuid().ToString(),
                Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds()),
            };

            foreach (var model in models)
            {
                var messageByte = EventBusJsonHelper.SerializeEventBusEvent(model);
                await channel.BasicPublishAsync(
                    exchange: _options.EventBus.ExchangeName,
                    mandatory: false,
                    routingKey: routingKey,
                    basicProperties: basicProperties,
                    body: messageByte);
            }
        }

        private async Task PublishToOutboxAsync<T>(T model, CancellationToken cancellationToken) where T : IEventMetadata
        {
            var outboxMessage = new OutboxMessage
            {
                OccurredOn = DateTime.UtcNow,
                Id = model.Id == Guid.Empty ? Guid.NewGuid() : model.Id,
            };
            var outboxStore = _serviceProvider.GetRequiredService<IOutboxStore>();
            outboxMessage.SerializePayload(model);
            await outboxStore.AddToOutBoxAsync(outboxMessage, cancellationToken);
        }

        private async Task PublishToOutboxAsync<T>(IEnumerable<T> models, CancellationToken cancellationToken)
            where T : IEventMetadata
        {
            var outboxes = models.Select(model =>
            {
                var outbox = new OutboxMessage
                {
                    Id = model.Id == Guid.Empty ? Guid.NewGuid() : model.Id,
                    OccurredOn = DateTime.UtcNow
                };

                outbox.SerializePayload(model);
                return outbox;
            });
            var outboxStore = _serviceProvider.GetRequiredService<IOutboxStore>();
            await outboxStore.AddToOutBoxRangeAsync(outboxes, cancellationToken);
        }

        private string GetRoutingKey(Type type)
        {
            var eventTypeName = type.Name;
            if (!_options.EventBus.RoutingKeys.TryGetValue(eventTypeName, out string routingKey))
                throw new InvalidOperationException(
                    $"Routing key for event '{eventTypeName}' not found in configuration.");
            return routingKey;
        }

        #endregion
    }
}
