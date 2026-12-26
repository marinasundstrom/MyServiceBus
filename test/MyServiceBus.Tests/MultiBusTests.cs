using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MyServiceBus.Tests;

public class MultiBusTests
{
    public record Probe(string Id);
    public class Inbox : List<string> { }
    public class OrderConsumer(Inbox inbox) : IConsumer<Probe>
    {
        public Task Consume(ConsumeContext<Probe> context)
        {
            inbox.Add("order-" + context.Message.Id);
            return Task.CompletedTask;
        }
    }

    public class DeviceConsumer(Inbox inbox) : IConsumer<Probe>
    {
        public Task Consume(ConsumeContext<Probe> context)
        {
            inbox.Add("device-" + context.Message.Id);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Hosted_default_and_typed_buses_dispatch_to_their_own_consumers()
    {
        var builder = Host.CreateApplicationBuilder();
        var inbox = new Inbox();
        builder.Services.AddSingleton(inbox);
        builder.Services.AddServiceBus(bus =>
        {
            bus.AddConsumer<OrderConsumer>();
            bus.UsingMediator();
        });
        builder.Services.AddServiceBus<IDeviceBus>(bus =>
        {
            bus.AddConsumer<DeviceConsumer>();
            bus.UsingMediator();
        });
        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            var orders = host.Services.GetRequiredService<IMessageBus>();
            var devices = host.Services.GetRequiredService<IDeviceBus>();
            await orders.Publish(new Probe("1"));
            await devices.Publish(new Probe("2"));
            Assert.Equal(["order-1", "device-2"], inbox);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    public record Order(string DeviceId);
    public class OrderSession(Inbox inbox) : IDisposable
    {
        public void Record(string deviceId) => inbox.Add("order-" + deviceId);
        public void Dispose() => inbox.Add("disposed");
    }

    public class ForwardOrderConsumer(
        OrderSession session,
        IDeviceBus devices) : IConsumer<Order>
    {
        public async Task Consume(ConsumeContext<Order> context)
        {
            session.Record(context.Message.DeviceId);
            await devices.Publish(new Probe(context.Message.DeviceId));
        }
    }

    [Fact]
    public async Task Consumer_can_publish_on_another_bus_using_application_scoped_dependencies()
    {
        var builder = Host.CreateApplicationBuilder();
        var inbox = new Inbox();
        builder.Services.AddSingleton(inbox);
        builder.Services.AddScoped<OrderSession>();
        builder.Services.AddServiceBus<IDeviceBus>(bus =>
        {
            bus.AddConsumer<DeviceConsumer>();
            bus.UsingMediator();
        });
        builder.Services.AddServiceBus(bus =>
        {
            bus.AddConsumer<ForwardOrderConsumer>();
            bus.UsingMediator();
        });
        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            await host.Services.GetRequiredService<IMessageBus>().Publish(new Order("42"));
            Assert.Equal(["order-42", "device-42", "disposed"], inbox);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    public interface IDeviceBus : IMessageBus { }
    public interface IOrderBus : IMessageBus { }

    [Fact]
    public async Task Typed_buses_share_application_services_and_keep_their_own_consumers()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddServiceBus<IOrderBus>(b =>
        {
            b.AddConsumer<ForwardOrderConsumer>();
            b.UsingMediator();
        });
        builder.Services.AddServiceBus<IDeviceBus>(b =>
        {
            b.AddConsumer<DeviceConsumer>();
            b.UsingMediator();
        });
        var inbox = new Inbox();
        builder.Services.AddSingleton(inbox);
        builder.Services.AddScoped<OrderSession>();
        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            var orders = host.Services.GetRequiredService<IOrderBus>();
            await orders.Publish(new Order("42"));
            Assert.Equal(["order-42", "device-42", "disposed"], inbox);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    public class NotifyDefaultBus(IMessageBus primary) : IConsumer<Order>
    {
        public Task Consume(ConsumeContext<Order> context) => primary.Publish(new Probe(context.Message.DeviceId));
    }

    [Fact]
    public async Task Unqualified_bus_in_an_additional_bus_consumer_selects_the_default()
    {
        var builder = Host.CreateApplicationBuilder();
        var inbox = new Inbox();
        builder.Services.AddSingleton(inbox);
        builder.Services.AddServiceBus(bus =>
        {
            bus.AddConsumer<OrderConsumer>();
            bus.UsingMediator();
        });
        builder.Services.AddServiceBus<IDeviceBus>(bus =>
        {
            bus.AddConsumer<NotifyDefaultBus>();
            bus.UsingMediator();
        });
        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            await host.Services.GetRequiredService<IDeviceBus>().Publish(new Order("42"));
            Assert.Equal(["order-42"], inbox);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    public interface IBusDependency<T>
    {
        IMessageBus Bus { get; }
    }

    public sealed class BusDependency<T>(IMessageBus bus) : IBusDependency<T>
    {
        public IMessageBus Bus { get; } = bus;
    }

    [Fact]
    public async Task Custom_open_generic_dependencies_still_bind_to_the_selected_bus_on_the_JIT()
    {
        var builder = Host.CreateApplicationBuilder();
        var inbox = new Inbox();
        builder.Services.AddServiceBus<IDeviceBus>(bus =>
        {
            bus.Services.AddScoped(typeof(IBusDependency<>), typeof(BusDependency<>));
            bus.AddConsumer<DeviceConsumer, Probe>(scope =>
            {
                var dependency = scope.GetRequiredService<IBusDependency<Probe>>();
                Assert.Same(dependency, scope.GetRequiredService<IBusDependency<Probe>>());
                Assert.Same(scope.GetRequiredService<IMessageBus>(), dependency.Bus);
                return new DeviceConsumer(inbox);
            });
            bus.UsingMediator();
        });
        using var host = builder.Build();
        await host.StartAsync();
        try
        {
            await host.Services.GetRequiredService<IDeviceBus>().Publish(new Probe("42"));
            Assert.Equal(["device-42"], inbox);
        }
        finally
        {
            await host.StopAsync();
        }
    }

    [Fact]
    public void Additional_buses_require_unique_marker_interfaces()
    {
        var services = new ServiceCollection();
        services.AddServiceBus<IOrderBus>(bus => bus.UsingMediator());
        Assert.Throws<InvalidOperationException>(() => services.AddServiceBus<IOrderBus>(bus => bus.UsingMediator()));
        Assert.Throws<ArgumentException>(() => services.AddServiceBus<IMessageBus>(bus => bus.UsingMediator()));
    }
}
