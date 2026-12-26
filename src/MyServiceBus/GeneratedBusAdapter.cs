using System.Diagnostics.CodeAnalysis;
using MyServiceBus.Serialization;
using MyServiceBus.Topology;

namespace MyServiceBus;

/// <summary>Forwards a generated marker interface to its configured bus.</summary>
[System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
public abstract class GeneratedBusAdapter(IMessageBus bus) : IMessageBus
{
    public Uri Address => bus.Address;
    public IBusTopology Topology => bus.Topology;
    public Task StartAsync(CancellationToken cancellationToken) => bus.StartAsync(cancellationToken);
    public Task StopAsync(CancellationToken cancellationToken) => bus.StopAsync(cancellationToken);
    public Task StopAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        bus.StopAsync(timeout, cancellationToken);

    public IPublishEndpoint GetPublishEndpoint() => bus.GetPublishEndpoint();
    public Task<ISendEndpoint> GetSendEndpoint(Uri uri) => bus.GetSendEndpoint(uri);
    [RequiresDynamicCode("Runtime publication closes generic contracts dynamically.")]
    [RequiresUnreferencedCode("Runtime publication needs preserved generic contract metadata.")]
    public Task Publish(object message, Action<IPublishContext>? contextCallback = null,
        CancellationToken cancellationToken = default) => bus.Publish(message, contextCallback, cancellationToken);

    [RequiresDynamicCode("Runtime publication closes generic contracts dynamically.")]
    [RequiresUnreferencedCode("Runtime publication needs preserved generic contract metadata.")]
    public Task Publish(object message, Type messageType, Action<IPublishContext>? contextCallback = null,
        CancellationToken cancellationToken = default) => bus.Publish(message, messageType, contextCallback, cancellationToken);

    public Task Publish<T>(T message, Action<IPublishContext>? contextCallback = null,
        CancellationToken cancellationToken = default) where T : class =>
        bus.Publish<T>(message, contextCallback, cancellationToken);
    public Task Publish<T>(object message, Action<IPublishContext>? contextCallback = null,
        CancellationToken cancellationToken = default) where T : class =>
        bus.Publish<T>(message, contextCallback, cancellationToken);

    public Task AddConsumer<TMessage, TConsumer>(ConsumerTopology consumer, Delegate? configure = null,
        CancellationToken cancellationToken = default)
        where TMessage : class where TConsumer : class, IConsumer<TMessage> =>
        bus.AddConsumer<TMessage, TConsumer>(consumer, configure, cancellationToken);

    public Task AddHandler<TMessage>(string queueName, string exchangeName, Func<ConsumeContext<TMessage>, Task> handler,
        int? retryCount = null, TimeSpan? retryDelay = null, ushort? prefetchCount = null,
        IDictionary<string, object?>? queueArguments = null, IMessageSerializer? serializer = null,
        CancellationToken cancellationToken = default, int? concurrentMessageLimit = null) where TMessage : class =>
        bus.AddHandler(queueName, exchangeName, handler, retryCount, retryDelay, prefetchCount, queueArguments,
            serializer, cancellationToken, concurrentMessageLimit);
}
