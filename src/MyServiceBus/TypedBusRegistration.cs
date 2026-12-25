using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MyServiceBus;

public static class TypedBusRegistration
{
    /// <summary>Registers an additional bus identified by an empty interface extending IMessageBus.
    /// Its consumers and pipelines use the application's dependency injection container.</summary>
    /// <exception cref="ArgumentException">The type is not an empty bus marker interface.</exception>
    /// <exception cref="InvalidOperationException">The marker is already registered or lacks a transport.</exception>
    [RequiresDynamicCode("Marker interfaces use a runtime proxy and closed generic service activation.")]
    [RequiresUnreferencedCode("Bus service activation requires public constructor and interface metadata.")]
    public static IServiceCollection AddServiceBus<TBus>(this IServiceCollection application,
        Action<IBusRegistrationConfigurator> configure) where TBus : class, IMessageBus
    {
        ArgumentNullException.ThrowIfNull(configure);
        var marker = typeof(TBus);
        if (!marker.IsInterface || marker == typeof(IMessageBus) ||
            marker.GetInterfaces().Append(marker).Except(typeof(IMessageBus).GetInterfaces().Append(typeof(IMessageBus)))
                .Any(type => type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static |
                    BindingFlags.DeclaredOnly).Length != 0))
            throw new ArgumentException($"{marker} must be a marker interface extending IMessageBus.");
        if (application.Any(d => !d.IsKeyedService && d.ServiceType == marker))
            throw new InvalidOperationException($"The bus {marker} is already registered.");

        IServiceCollection local = new ServiceCollection();
        ServiceExtensions.RegisterBus(local, configure, addLogging: false);
        if (!local.Any(d => !d.IsKeyedService && d.ServiceType == typeof(IMessageBus)))
            throw new InvalidOperationException($"Configure a transport for {marker}.");
        application.AddLogging();
        application.TryAddScoped<ConsumeContextProvider>();
        var registration = new BusServiceRegistration(application, local);
        application.AddSingleton<TBus>(sp =>
        {
            var proxy = DispatchProxy.Create<TBus, BusProxy>();
            ((BusProxy)(object)proxy).Bus = registration.Bind(sp).GetRequiredService<IMessageBus>();
            return proxy;
        });
        return application;
    }

    private class BusProxy : DispatchProxy
    {
        internal IMessageBus Bus { get; set; } = null!;

        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method!.Invoke(Bus, BindingFlags.DoNotWrapExceptions, null, args, null);
    }
}
