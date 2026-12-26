using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace MyServiceBus;

public static class TypedBusRegistration
{
    /// <summary>Registers an additional bus identified by an empty interface extending IMessageBus.
    /// Its consumers and pipelines use the application's dependency injection container.</summary>
    /// <exception cref="ArgumentException">The type is not an empty bus marker interface.</exception>
    /// <exception cref="InvalidOperationException">The marker is already registered or lacks a transport.</exception>
    /// <exception cref="NotSupportedException">Dynamic code is unavailable and no adapter was generated for the marker.</exception>
    public static IServiceCollection AddServiceBus<TBus>(
        this IServiceCollection application, Action<IBusRegistrationConfigurator> configure)
        where TBus : class, IMessageBus
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(configure);
        var marker = typeof(TBus);
        var adapter = Volatile.Read(ref Marker<TBus>.Adapter);
        if (adapter is null)
        {
            if (!RuntimeFeature.IsDynamicCodeSupported)
                throw new NotSupportedException($"No generated bus adapter for {marker}. Reference Sundstrom.MyServiceBus.Generators and register an accessible, closed bus marker.");
            ValidateMarker<TBus>();
            adapter = CreateProxy<TBus>;
        }
        if (application.Any(d => !d.IsKeyedService && d.ServiceType == marker))
            throw new InvalidOperationException($"The bus {marker} is already registered.");

        IServiceCollection local = new ServiceCollection();
        ServiceExtensions.RegisterBus(local, configure, addLogging: false);
        if (!local.Any(d => !d.IsKeyedService && d.ServiceType == typeof(IMessageBus)))
            throw new InvalidOperationException($"Configure a transport for {marker}.");
        application.AddLogging();
        application.TryAddScoped<ConsumeContextProvider>();
        var registration = new BusServiceRegistration(application, local);
        application.AddSingleton<TBus>(sp => adapter(registration.Bind(sp).GetRequiredService<IMessageBus>()));
        return application;
    }

    // Each application/container still owns its bus instance. Only the stateless adapter factory
    // is shared when more than one compilation discovers the same marker.
    private static class Marker<TBus> where TBus : class, IMessageBus
    {
        internal static Func<IMessageBus, TBus>? Adapter;
    }

    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static void RegisterGeneratedAdapter<TBus>(Func<IMessageBus, TBus> adapter)
        where TBus : class, IMessageBus
    {
        ArgumentNullException.ThrowIfNull(adapter);
        Interlocked.CompareExchange(ref Marker<TBus>.Adapter, adapter, null);
    }

    private static void ValidateMarker<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TBus>()
    {
        var marker = typeof(TBus);
        if (!marker.IsInterface || marker == typeof(IMessageBus) ||
            marker.GetInterfaces().Append(marker).Except(typeof(IMessageBus).GetInterfaces().Append(typeof(IMessageBus)))
                .Any(type => type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static |
                    BindingFlags.DeclaredOnly).Length != 0))
            throw new ArgumentException($"{marker} must be a marker interface extending IMessageBus.");
    }

    [RequiresDynamicCode("Runtime proxy creation is only used when dynamic code is available.")]
    private static TBus CreateProxy<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TBus>(IMessageBus bus)
        where TBus : class, IMessageBus
    {
        var proxy = DispatchProxy.Create<TBus, BusProxy>();
        ((BusProxy)(object)proxy).Bus = bus;
        return proxy;
    }

    private class BusProxy : DispatchProxy
    {
        internal IMessageBus Bus { get; set; } = null!;

        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method!.Invoke(Bus, BindingFlags.DoNotWrapExceptions, null, args, null);
    }
}
