using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Client;
using MyServiceBus.Serialization;
using MyServiceBus.Topology;
using MyServiceBus.Transports;

namespace MyServiceBus;

public static class MqttRegistration
{
    public static void UsingMqtt(this IBusRegistrationConfigurator registration, Uri broker,
        Action<MqttClientOptionsBuilder>? configure = null)
    {
        if (!broker.IsAbsoluteUri || broker.Scheme is not ("mqtt" or "mqtts") ||
            broker.UserInfo.Length != 0 || broker.PathAndQuery != "/" || broker.Fragment.Length != 0)
            throw new ArgumentException("Expected a credential-free mqtt or mqtts broker URI.", nameof(broker));

        MqttClientOptions NewSession()
        {
            var builder = new MqttClientOptionsBuilder().WithTcpServer(broker.Host,
                broker.Port > 0 ? broker.Port : broker.Scheme == "mqtts" ? 8883 : 1883);
            if (broker.Scheme == "mqtts") builder.WithTlsOptions(tls => tls.UseTls());
            configure?.Invoke(builder);
            return builder.WithClientId(Guid.NewGuid().ToString("N")).WithCleanSession().Build();
        }

        registration.Services.AddSingleton<ITransportFactory>(services => new MqttTransport(NewSession,
            services.GetRequiredService<IInboundMessageResolver>(), services.GetRequiredService<ILogger<MqttTransport>>()));
        registration.Services.AddSingleton<IMessageBus>(services =>
            ActivatorUtilities.CreateInstance<MessageBus>(services, broker));
    }
}

internal sealed class MqttTransport(Func<MqttClientOptions> options, IInboundMessageResolver resolver,
    ILogger<MqttTransport> logger) : ITransportFactory, IDisposable
{
    private readonly IMqttClient publisher = new MqttFactory().CreateMqttClient();
    private readonly SemaphoreSlim publishLock = new(1);

    public TransportCapabilityDescriptor Capabilities { get; } = new("mqtt", new Dictionary<string, TransportCapabilitySupport>
    {
        [TransportCapabilities.DirectedSend] = TransportCapabilitySupport.Native,
        [TransportCapabilities.PublishSubscribe] = TransportCapabilitySupport.Native
    });

    public Uri GetPublishAddress(string entityName) => new($"exchange:{Uri.EscapeDataString(entityName)}");
    public Uri GetTemporaryEndpointAddress(string endpointName) => new($"queue:{Uri.EscapeDataString(endpointName)}");

    internal static string Topic(string kind, string name) =>
        $"myservicebus/{kind}/{Uri.EscapeDataString(name)}";

    public Task<ISendTransport> GetSendTransport(Uri address, CancellationToken cancellationToken = default)
    {
        var kind = address.Scheme switch
        {
            "queue" => "endpoint",
            "exchange" => "event",
            _ => throw new NotSupportedException($"Unsupported MQTT destination scheme {address.Scheme}")
        };
        var name = Uri.UnescapeDataString(address.GetComponents(UriComponents.Path, UriFormat.UriEscaped));
        return Task.FromResult<ISendTransport>(new Sender(this, Topic(kind, name), options));
    }

    private sealed class Sender(MqttTransport transport, string topic, Func<MqttClientOptions> createOptions) : ISendTransport
    {
        public async Task Send<T>(T message, SendContext context, CancellationToken cancellationToken = default) where T : class
        {
            await transport.publishLock.WaitAsync(cancellationToken);
            try
            {
                if (!transport.publisher.IsConnected)
                    await transport.publisher.ConnectAsync(createOptions(), cancellationToken);
                var packet = new MqttApplicationMessageBuilder().WithTopic(topic)
                    .WithPayload(context.GetMessageBody(message).GetBytes()).Build();
                await transport.publisher.PublishAsync(packet, cancellationToken);
            }
            finally
            {
                transport.publishLock.Release();
            }
        }
    }

    public Task<IReceiveTransport> CreateReceiveTransport(ReceiveEndpointTransportTopology topology,
        Func<ReceiveContext, Task> handler, Func<string?, bool>? isMessageTypeRegistered = null,
        CancellationToken cancellationToken = default)
    {
        var topics = topology.Bindings.Select(binding => Topic("event", binding.EntityName))
            .Append(Topic("endpoint", topology.Name)).Distinct().ToArray();
        return Task.FromResult<IReceiveTransport>(new MqttReceiver(options, topics, async packet =>
        {
            var context = new ReceiveContextImpl(resolver.Resolve(new Packet(packet.PayloadSegment.ToArray())));
            if (isMessageTypeRegistered == null || (context.MessageType.Count == 0
                ? isMessageTypeRegistered(null) : context.MessageType.Any(isMessageTypeRegistered)))
                await handler(context);
        }, logger));
    }

    private sealed record Packet(byte[] Payload) : ITransportMessage
    {
        public bool IsDurable => false;
        public IDictionary<string, object> Headers { get; } = new Dictionary<string, object>();
    }

    public void Dispose()
    {
        publisher.Dispose();
        publishLock.Dispose();
    }
}

internal sealed class MqttReceiver(Func<MqttClientOptions> options, string[] topics,
    Func<MqttApplicationMessage, Task> receive, ILogger logger) : IReceiveTransport
{
    private CancellationTokenSource? lifetime;
    private Task? loop;

    public async Task Start(CancellationToken cancellationToken = default)
    {
        lifetime = new CancellationTokenSource();
        var subscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        loop = RunAsync(subscribed, lifetime.Token);
        try { await subscribed.Task.WaitAsync(cancellationToken); }
        catch { await Stop(); throw; }
    }

    private async Task RunAsync(TaskCompletionSource ready, CancellationToken token)
    {
        var factory = new MqttFactory();
        var subscription = factory.CreateSubscribeOptionsBuilder();
        foreach (var topic in topics)
            subscription.WithTopicFilter(topic);
        while (!token.IsCancellationRequested)
        {
            using var client = factory.CreateMqttClient();
            var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            client.DisconnectedAsync += _ => { disconnected.TrySetResult(); return Task.CompletedTask; };
            client.ApplicationMessageReceivedAsync += async args =>
            {
                try { await receive(args.ApplicationMessage); }
                catch (Exception ex) { logger.LogError(ex, "Failed to consume {Topic}", args.ApplicationMessage.Topic); }
            };
            try
            {
                // A clean receiver session must have a different identifier from the publisher.
                await client.ConnectAsync(options(), token);
                var result = await client.SubscribeAsync(subscription.Build(), token);
                if (result.Items.Any(item => (int)item.ResultCode >= 128))
                    throw new InvalidOperationException("Broker rejected the endpoint subscription.");
                ready.TrySetResult();
                await disconnected.Task.WaitAsync(token);
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                logger.LogWarning(ex, "MQTT connection failed. Retrying in two seconds");
            }
            if (!token.IsCancellationRequested) await Task.Delay(2000, token);
        }
    }

    public async Task Stop(CancellationToken cancellationToken = default)
    {
        lifetime?.Cancel();
        try { if (loop != null) await loop.WaitAsync(cancellationToken); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { }
        lifetime?.Dispose();
        lifetime = null;
    }
}
