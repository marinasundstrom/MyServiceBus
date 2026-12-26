using System;
using Microsoft.Extensions.Logging;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using MyServiceBus.Serialization;
using MyServiceBus.Topology;
using RabbitMQ.Client;

namespace MyServiceBus;

public sealed class RabbitMqTransportFactory : ITransportFactory
{
    private readonly ConnectionProvider _connectionProvider;
    private readonly ConcurrentDictionary<string, ISendTransport> _sendTransports = new();
    private readonly ConcurrentDictionary<string, ISendTransport> _queueTransports = new();
    private readonly IRabbitMqFactoryConfigurator _configurator;
    private ushort _prefetchCount => _configurator.PrefetchCount;
    private Uri _baseAddress => new UriBuilder("rabbitmq", _configurator.ClientHost, _configurator.ClientPort).Uri;
    public Uri? BusAddress => _baseAddress;
    private readonly Func<Type, string> _entityNameResolver;
    private readonly IInboundMessageResolver _inboundMessageResolver;
    private readonly ILoggerFactory? _loggerFactory;
    private readonly IBusHookDispatcher? _hooks;

    private readonly SemaphoreSlim _publishTopologyLock = new(1, 1);
    private readonly HashSet<string[]> _publishedTopologies = new(EqualityComparer<string[]>.Create(
        StructuralComparisons.StructuralEqualityComparer.Equals,
        StructuralComparisons.StructuralEqualityComparer.GetHashCode));

    public Task PreparePublishTopology(Type messageType, CancellationToken cancellationToken = default)
        => PreparePublishTopology(MessageTypeCache.GetMessageTypes(messageType).Select(GetPublishEntityName).ToArray(), cancellationToken);

    public async Task PreparePublishTopology(IReadOnlyList<string> entityNames, CancellationToken cancellationToken = default)
    {
        if (entityNames.Count == 0) throw new ArgumentException("At least one publish entity is required.", nameof(entityNames));
        var entities = entityNames.ToArray();
        await _publishTopologyLock.WaitAsync(cancellationToken);
        try
        {
            if (_publishedTopologies.Contains(entities)) return;
            var connection = await _connectionProvider.GetOrCreateConnectionAsync(cancellationToken);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            var source = entities[0];
            await channel.ExchangeDeclareAsync(source, ExchangeType.Fanout, true, false, cancellationToken: cancellationToken);
            foreach (var destination in entities.Skip(1).Distinct())
            {
                if (destination == source) continue;
                await channel.ExchangeDeclareAsync(destination, ExchangeType.Fanout, true, false, cancellationToken: cancellationToken);
                await channel.ExchangeBindAsync(destination, source, "", cancellationToken: cancellationToken);
            }
            _publishedTopologies.Add(entities);
        }
        finally { _publishTopologyLock.Release(); }
    }

    public TransportCapabilityDescriptor Capabilities => TransportCapabilityDescriptors.RabbitMq;

    public RabbitMqTransportFactory(
        ConnectionProvider connectionProvider,
        IRabbitMqFactoryConfigurator configurator,
        IInboundMessageResolver? inboundMessageResolver = null, ILoggerFactory? loggerFactory = null, IBusHookDispatcher? hooks = null)
    {
        _connectionProvider = connectionProvider;
        _configurator = configurator;
        _loggerFactory = loggerFactory;
        _hooks = hooks;
        _entityNameResolver = configurator.GetEntityName;

        _inboundMessageResolver = inboundMessageResolver ?? new InboundMessageResolver();
    }

    public string GetPublishEntityName(Type messageType) => _entityNameResolver(messageType);

    public Uri GetPublishAddress(string entityName) => new(_baseAddress, $"exchange/{entityName}");

    public Uri GetPublishAddress(Type messageType) => GetPublishAddress(GetPublishEntityName(messageType));

    public Uri GetTemporaryEndpointAddress(string endpointName) =>
        new(_baseAddress, $"exchange/{endpointName}?durable=false&autodelete=true");

    public Uri GetErrorAddress(string endpointName) => GetPublishAddress(endpointName + "_error");

    public Uri GetFaultAddress(string endpointName) => GetPublishAddress(endpointName + "_fault");

    public async Task<ISendTransport> GetSendTransport(Uri address, CancellationToken cancellationToken = default)
    {
        string? exchange = null;
        string? queue = null;
        bool durable = true;
        bool autoDelete = false;

        if (address.Scheme.Equals("exchange", StringComparison.OrdinalIgnoreCase))
        {
            var spec = address.OriginalString.Substring("exchange:".Length);
            string? query = null;
            var idx = spec.IndexOf('?');
            if (idx >= 0)
            {
                query = spec[(idx + 1)..];
                spec = spec[..idx];
            }

            exchange = spec;
            ParseExchangeSettings(query, ref durable, ref autoDelete);
        }
        else if (address.Scheme.Equals("queue", StringComparison.OrdinalIgnoreCase))
        {
            var spec = address.OriginalString.Substring("queue:".Length);
            string? query = null;
            var idx = spec.IndexOf('?');
            if (idx >= 0)
            {
                query = spec[(idx + 1)..];
                spec = spec[..idx];
            }

            queue = spec;
            ParseExchangeSettings(query, ref durable, ref autoDelete);
        }
        else
        {
            var path = address.AbsolutePath.Trim('/');
            if (path.StartsWith("exchange/", StringComparison.OrdinalIgnoreCase))
            {
                exchange = path["exchange/".Length..];
            }
            else if (!string.IsNullOrEmpty(path))
            {
                exchange = path;
            }

            ParseExchangeSettings(address.Query.TrimStart('?'), ref durable, ref autoDelete);

            if (exchange == null && queue == null)
                exchange = "default";
        }

        if (queue != null)
        {
            if (!_queueTransports.TryGetValue(queue, out var queueTransport))
            {
                var connection = await _connectionProvider.GetOrCreateConnectionAsync(cancellationToken);
                var channel = await connection.CreateChannelAsync(
                    new CreateChannelOptions(
                        publisherConfirmationsEnabled: true,
                        publisherConfirmationTrackingEnabled: true),
                    cancellationToken);

                if (!autoDelete)
                {
                    var errorExchange = queue + "_error";
                    var errorQueue = errorExchange;
                    var skippedExchange = queue + "_skipped";
                    var skippedQueue = skippedExchange;

                    await channel.ExchangeDeclareAsync(
                        exchange: errorExchange,
                        type: ExchangeType.Fanout,
                        durable: durable,
                        autoDelete: autoDelete,
                        cancellationToken: cancellationToken);

                    await channel.QueueDeclareAsync(
                        queue: errorQueue,
                        durable: durable,
                        exclusive: false,
                        autoDelete: autoDelete,
                        cancellationToken: cancellationToken);

                    await channel.QueueBindAsync(
                        queue: errorQueue,
                        exchange: errorExchange,
                        routingKey: string.Empty,
                        cancellationToken: cancellationToken);

                    await channel.ExchangeDeclareAsync(
                        exchange: skippedExchange,
                        type: ExchangeType.Fanout,
                        durable: durable,
                        autoDelete: autoDelete,
                        cancellationToken: cancellationToken);

                    await channel.QueueDeclareAsync(
                        queue: skippedQueue,
                        durable: durable,
                        exclusive: false,
                        autoDelete: autoDelete,
                        cancellationToken: cancellationToken);

                    await channel.QueueBindAsync(
                        queue: skippedQueue,
                        exchange: skippedExchange,
                        routingKey: string.Empty,
                        cancellationToken: cancellationToken);

                    var faultExchange = queue + "_fault";
                    var faultQueue = faultExchange;

                    await channel.ExchangeDeclareAsync(
                        exchange: faultExchange,
                        type: ExchangeType.Fanout,
                        durable: durable,
                        autoDelete: autoDelete,
                        cancellationToken: cancellationToken);

                    await channel.QueueDeclareAsync(
                        queue: faultQueue,
                        durable: durable,
                        exclusive: false,
                        autoDelete: autoDelete,
                        cancellationToken: cancellationToken);

                    await channel.QueueBindAsync(
                        queue: faultQueue,
                        exchange: faultExchange,
                        routingKey: string.Empty,
                        cancellationToken: cancellationToken);
                }

                await channel.QueueDeclareAsync(
                    queue: queue,
                    durable: durable,
                    exclusive: false,
                    autoDelete: autoDelete,
                    cancellationToken: cancellationToken);

                queueTransport = new RabbitMqQueueSendTransport(channel, queue);
                _queueTransports.TryAdd(queue, queueTransport);
            }

            return queueTransport;
        }

        exchange ??= "default";
        if (!_sendTransports.TryGetValue(exchange, out var sendTransport))
        {
            var connection = await _connectionProvider.GetOrCreateConnectionAsync(cancellationToken);
            var channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(
                    publisherConfirmationsEnabled: true,
                    publisherConfirmationTrackingEnabled: true),
                cancellationToken);
            await channel.ExchangeDeclareAsync(exchange, type: ExchangeType.Fanout, durable: durable, autoDelete: autoDelete, cancellationToken: cancellationToken);
            var requiresRouting = exchange.EndsWith("_error", StringComparison.Ordinal) ||
                exchange.EndsWith("_fault", StringComparison.Ordinal) ||
                exchange.EndsWith("_skipped", StringComparison.Ordinal);
            sendTransport = new RabbitMqSendTransport(channel, exchange, requiresRouting);

            _sendTransports.TryAdd(exchange, sendTransport);
        }

        return sendTransport;
    }

    public Task<IReceiveTransport> CreateReceiveTransport(
        ReceiveEndpointTopology topology,
        Func<ReceiveContext, Task> handler,
        Func<string?, bool>? isMessageTypeRegistered = null,
        CancellationToken cancellationToken = default)
        => CreateReceiveTransport(
            RabbitMqReceiveEndpointTopology.Project(topology),
            handler,
            isMessageTypeRegistered,
            cancellationToken);

    public Task<IReceiveTransport> CreateReceiveTransport(
        ReceiveEndpointTransportTopology topology,
        Func<ReceiveContext, Task> handler,
        Func<string?, bool>? isMessageTypeRegistered = null,
        CancellationToken cancellationToken = default)
        => CreateReceiveTransport(
            RabbitMqReceiveEndpointTopology.Project(topology),
            handler,
            isMessageTypeRegistered,
            cancellationToken);

    private async Task<IReceiveTransport> CreateReceiveTransport(
        RabbitMqReceiveEndpointTopology rabbitMqTopology,
        Func<ReceiveContext, Task> handler,
        Func<string?, bool>? isMessageTypeRegistered,
        CancellationToken cancellationToken)
    {
        var connection = await _connectionProvider.GetOrCreateConnectionAsync(cancellationToken);
        var channel = await connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true),
            cancellationToken);

        var prefetch = rabbitMqTopology.PrefetchCount > 0 ? rabbitMqTopology.PrefetchCount : _prefetchCount;
        if (prefetch > 0)
            await channel.BasicQosAsync(0, prefetch, false, cancellationToken);

        foreach (var binding in rabbitMqTopology.Bindings)
        {
            await channel.ExchangeDeclareAsync(
                exchange: binding.ExchangeName,
                type: binding.ExchangeType,
                durable: rabbitMqTopology.Durable,
                autoDelete: rabbitMqTopology.AutoDelete,
                cancellationToken: cancellationToken
            );
        }

        var hasErrorQueue = !rabbitMqTopology.AutoDelete;

        if (hasErrorQueue)
        {
            var errorExchange = rabbitMqTopology.QueueName + "_error";
            var errorQueue = errorExchange;
            var skippedExchange = rabbitMqTopology.QueueName + "_skipped";
            var skippedQueue = skippedExchange;

            await channel.ExchangeDeclareAsync(
                exchange: errorExchange,
                type: ExchangeType.Fanout,
                durable: rabbitMqTopology.Durable,
                autoDelete: rabbitMqTopology.AutoDelete,
                cancellationToken: cancellationToken
            );

            await channel.QueueDeclareAsync(
                queue: errorQueue,
                durable: rabbitMqTopology.Durable,
                exclusive: false,
                autoDelete: rabbitMqTopology.AutoDelete,
                cancellationToken: cancellationToken
            );

            await channel.QueueBindAsync(
                queue: errorQueue,
                exchange: errorExchange,
                routingKey: string.Empty,
                cancellationToken: cancellationToken
            );

            await channel.ExchangeDeclareAsync(
                exchange: skippedExchange,
                type: ExchangeType.Fanout,
                durable: rabbitMqTopology.Durable,
                autoDelete: rabbitMqTopology.AutoDelete,
                cancellationToken: cancellationToken
            );

            await channel.QueueDeclareAsync(
                queue: skippedQueue,
                durable: rabbitMqTopology.Durable,
                exclusive: false,
                autoDelete: rabbitMqTopology.AutoDelete,
                cancellationToken: cancellationToken
            );

            await channel.QueueBindAsync(
                queue: skippedQueue,
                exchange: skippedExchange,
                routingKey: string.Empty,
                cancellationToken: cancellationToken
            );

            var faultExchange = rabbitMqTopology.QueueName + "_fault";
            var faultQueue = faultExchange;

            await channel.ExchangeDeclareAsync(
                exchange: faultExchange,
                type: ExchangeType.Fanout,
                durable: rabbitMqTopology.Durable,
                autoDelete: rabbitMqTopology.AutoDelete,
                cancellationToken: cancellationToken
            );

            await channel.QueueDeclareAsync(
                queue: faultQueue,
                durable: rabbitMqTopology.Durable,
                exclusive: false,
                autoDelete: rabbitMqTopology.AutoDelete,
                cancellationToken: cancellationToken
            );

            await channel.QueueBindAsync(
                queue: faultQueue,
                exchange: faultExchange,
                routingKey: string.Empty,
                cancellationToken: cancellationToken
            );
        }

        await channel.QueueDeclareAsync(
            queue: rabbitMqTopology.QueueName,
            durable: rabbitMqTopology.Durable,
            exclusive: false,
            autoDelete: rabbitMqTopology.AutoDelete,
            arguments: rabbitMqTopology.QueueArguments,
            cancellationToken: cancellationToken
        );

        // Conventional service-bus routing addresses an endpoint through a
        // fanout exchange with the same name as its queue.
        await channel.ExchangeDeclareAsync(
            exchange: rabbitMqTopology.QueueName,
            type: ExchangeType.Fanout,
            durable: rabbitMqTopology.Durable,
            autoDelete: rabbitMqTopology.AutoDelete,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            queue: rabbitMqTopology.QueueName,
            exchange: rabbitMqTopology.QueueName,
            routingKey: string.Empty,
            cancellationToken: cancellationToken);

        foreach (var binding in rabbitMqTopology.Bindings)
        {
            await channel.QueueBindAsync(
                queue: rabbitMqTopology.QueueName,
                exchange: binding.ExchangeName,
                routingKey: binding.RoutingKey,
                cancellationToken: cancellationToken
            );
        }

        var errorAddress = hasErrorQueue ? GetErrorAddress(rabbitMqTopology.QueueName) : null;
        var faultAddress = hasErrorQueue ? GetFaultAddress(rabbitMqTopology.QueueName) : null;
        return new RabbitMqReceiveTransport(
            channel,
            rabbitMqTopology.QueueName,
            handler,
            errorAddress,
            faultAddress,
            isMessageTypeRegistered,
            _inboundMessageResolver,
            logger: _loggerFactory?.CreateLogger<RabbitMqReceiveTransport>(),
            concurrentMessageLimit: rabbitMqTopology.ConcurrentMessageLimit, hooks: _hooks);
    }

    private static void ParseExchangeSettings(string? queryString, ref bool durable, ref bool autoDelete)
    {
        if (string.IsNullOrEmpty(queryString))
            return;

        var query = queryString.Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in query)
        {
            var kv = part.Split('=', 2, StringSplitOptions.RemoveEmptyEntries);
            if (kv.Length != 2)
                continue;

            var key = kv[0];
            var value = kv[1];

            if (key.Equals("durable", StringComparison.OrdinalIgnoreCase) && bool.TryParse(value, out var d))
                durable = d;
            else if (key.Equals("autodelete", StringComparison.OrdinalIgnoreCase) && bool.TryParse(value, out var ad))
                autoDelete = ad;
            else if (key.Equals("temporary", StringComparison.OrdinalIgnoreCase) && bool.TryParse(value, out var temporary) && temporary)
            {
                durable = false;
                autoDelete = true;
            }
        }
    }
}
