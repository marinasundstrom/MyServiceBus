using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyServiceBus;
using MyServiceBus.Serialization;

if (RuntimeFeature.IsDynamicCodeSupported)
    throw new InvalidOperationException("Run the published NativeAOT executable.");

var mqttAddress = new Uri($"mqtt://127.0.0.1:{int.Parse(args[0])}");
var rabbitPort = int.Parse(args[1]);
var devices = Channel.CreateUnbounded<DeviceCommand>();
var audit = Channel.CreateUnbounded<DeviceCommand>();
var closed = Channel.CreateUnbounded<CommandSession>();
var serializer = new EnvelopeSerializerFactory(CommandJson.Default.Options);
void ConfigureSerialization(IBusRegistrationConfigurator bus)
{
    bus.ClearSerialization();
    bus.AddSerializer(serializer, isSerializer: true);
    bus.AddDeserializer(serializer, isDefault: true);
}

var builder = Host.CreateApplicationBuilder();
builder.Services.AddScoped(_ => new CommandSession(closed.Writer));
builder.Services.AddServiceBus<IRabbitBus>(bus =>
{
    ConfigureSerialization(bus);
    bus.AddConsumer<DeviceConsumer, DeviceCommand>("device-commands", _ => new DeviceConsumer(devices.Writer));
    bus.AddConsumer<AuditConsumer, DeviceCommand>("audit", _ => new AuditConsumer(audit.Writer));
    bus.UsingRabbitMq((context, rabbit) =>
    {
        rabbit.Host("127.0.0.1", rabbitPort, host =>
        {
            host.Username("smoke");
            host.Password("smoke");
        });
        rabbit.ConfigureEndpoints(context);
    });
});
builder.Services.AddServiceBus(bus =>
{
    ConfigureSerialization(bus);
    bus.AddConsumer<ForwardCommand, DeviceCommand>("mqtt-ingress", scope => new ForwardCommand(
        scope.GetRequiredService<CommandSession>(), scope.GetRequiredService<IRabbitBus>()));
    bus.UsingMqtt(mqttAddress);
});

using var host = builder.Build();
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
await host.StartAsync(timeout.Token);
try
{
    var ingress = host.Services.GetRequiredService<IMessageBus>();
    var directed = new DeviceCommand("device-17", Broadcast: false);
    var broadcast = new DeviceCommand("device-42", Broadcast: true);

    async Task ExpectDelivery(ChannelReader<DeviceCommand> reader, DeviceCommand expected, string endpoint)
    {
        var received = await reader.ReadAsync(timeout.Token);
        if (received != expected)
            throw new InvalidOperationException($"{endpoint} received {received}, expected {expected}.");
    }

    await ingress.Publish(directed, cancellationToken: timeout.Token);
    await ExpectDelivery(devices.Reader, directed, "device-commands");
    var first = await closed.Reader.ReadAsync(timeout.Token);

    await ingress.Publish(broadcast, cancellationToken: timeout.Token);
    await ExpectDelivery(devices.Reader, broadcast, "device-commands");
    await ExpectDelivery(audit.Reader, broadcast, "audit");
    var second = await closed.Reader.ReadAsync(timeout.Token);

    if (ReferenceEquals(first, second) || first.Command != directed || second.Command != broadcast)
        throw new InvalidOperationException("Expected a distinct disposed MQTT consumer scope for each command.");
}
finally
{
    await host.StopAsync();
}
Console.WriteLine("NativeAOT MQTT to RabbitMQ send, publish fan-out, and per-message scope disposal passed.");

public interface IRabbitBus : IMessageBus { }
public sealed record DeviceCommand(string Id, bool Broadcast);

internal sealed class CommandSession(ChannelWriter<CommandSession> closed) : IDisposable
{
    public DeviceCommand? Command { get; set; }
    public void Dispose() => closed.TryWrite(this);
}

internal sealed class ForwardCommand(CommandSession session, IRabbitBus rabbit) : IConsumer<DeviceCommand>
{
    public async Task Consume(ConsumeContext<DeviceCommand> context)
    {
        session.Command = context.Message;
        if (context.Message.Broadcast)
            await rabbit.Publish(context.Message, cancellationToken: context.CancellationToken);
        else
        {
            var endpoint = await rabbit.GetSendEndpoint(new Uri("queue:device-commands"));
            await endpoint.Send(context.Message, cancellationToken: context.CancellationToken);
        }
    }
}

internal class DeviceConsumer(ChannelWriter<DeviceCommand> inbox) : IConsumer<DeviceCommand>
{
    public Task Consume(ConsumeContext<DeviceCommand> context) =>
        inbox.WriteAsync(context.Message, context.CancellationToken).AsTask();
}

internal sealed class AuditConsumer(ChannelWriter<DeviceCommand> inbox) : DeviceConsumer(inbox);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(DeviceCommand))]
internal partial class CommandJson : JsonSerializerContext { }
