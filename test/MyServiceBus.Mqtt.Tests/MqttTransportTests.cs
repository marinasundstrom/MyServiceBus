using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Server;
using MyServiceBus;
using Xunit;

namespace MyServiceBus.Mqtt.Tests;

public record BlinkCommand(string DeviceId, string CommandId);
public record BlinkCompleted(string DeviceId, string CommandId);

public class MqttTransportTests
{
    [Fact]
    public async Task DirectedCommandReachesOneDeviceAndPublishesCorrelatedCompletion()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var mqtt = new MqttFactory();
        using var broker = mqtt.CreateMqttServer(mqtt.CreateServerOptionsBuilder()
            .WithDefaultEndpoint().WithDefaultEndpointPort(port)
            .WithDefaultEndpointBoundIPAddress(IPAddress.Loopback)
            .WithDefaultEndpointBoundIPV6Address(IPAddress.IPv6Loopback).Build());
        await broker.StartAsync();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var token = timeout.Token;
            var observed = new TaskCompletionSource<BlinkCompleted>(TaskCreationOptions.RunContinuationsAsynchronously);
            var devices = new System.Collections.Concurrent.ConcurrentQueue<string>();
            using var service = CreateHost();
            using var first = CreateHost();
            using var second = CreateHost();
            var serviceBus = service.Services.GetRequiredService<IMessageBus>();
            var firstBus = first.Services.GetRequiredService<IMessageBus>();
            var secondBus = second.Services.GetRequiredService<IMessageBus>();
            await serviceBus.AddHandler<BlinkCompleted>("service", EntityNameFormatter.Format(typeof(BlinkCompleted)), ctx =>
            {
                observed.TrySetResult(ctx.Message);
                return Task.CompletedTask;
            });
            await firstBus.AddHandler<BlinkCommand>("first", "commands", ctx =>
            {
                devices.Enqueue("first");
                return firstBus.Publish(new BlinkCompleted(ctx.Message.DeviceId, ctx.Message.CommandId));
            });
            await secondBus.AddHandler<BlinkCommand>("second", "commands", ctx =>
            {
                devices.Enqueue("second");
                return Task.CompletedTask;
            });
            await Task.WhenAll(service.StartAsync(token), first.StartAsync(token), second.StartAsync(token));
            try
            {
                var endpoint = await serviceBus.GetSendEndpoint(new Uri("queue:first"));
                var command = new BlinkCommand("first", Guid.NewGuid().ToString());
                await endpoint.Send(command, cancellationToken: token);
                var reply = await observed.Task.WaitAsync(token);
                Assert.Equal(command.DeviceId, reply.DeviceId);
                Assert.Equal(command.CommandId, reply.CommandId);
                Assert.Equal(["first"], devices.ToArray());
            }
            finally
            {
                await Task.WhenAll(service.StopAsync(), first.StopAsync(), second.StopAsync());
            }

            IHost CreateHost()
            {
                var builder = Host.CreateApplicationBuilder();
                builder.Services.AddServiceBus(bus => bus.UsingMqtt(new Uri($"mqtt://127.0.0.1:{port}")));
                return builder.Build();
            }
        }
        finally { await broker.StopAsync(); }
    }
}
