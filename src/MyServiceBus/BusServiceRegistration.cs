using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MyServiceBus.Persistence;

namespace MyServiceBus;

// Bus registrations use private DI keys. The application container owns all lifetimes,
// including the scope used to resolve both a consumer and its application dependencies.
internal sealed class BusServiceRegistration
{
    private readonly Dictionary<(Type, object?), List<Entry>> entries = new();

    public BusServiceRegistration(IServiceCollection application, IServiceCollection services)
    {
        foreach (var descriptor in services)
        {
            if (descriptor.ServiceType == typeof(ConsumeContextProvider) && !descriptor.IsKeyedService)
                continue;
            // Ordinary consumers resolve in the application scope. In particular, injecting
            // IMessageBus always selects the default bus, even on an additional bus's endpoint.
            if (!descriptor.IsKeyedService && descriptor.ImplementationType == descriptor.ServiceType &&
                typeof(IConsumer).IsAssignableFrom(descriptor.ServiceType))
            {
                application.TryAdd(descriptor);
                continue;
            }

            var entry = new Entry(this, descriptor);
            if (descriptor.ServiceType == typeof(IHostedService) && !descriptor.IsKeyedService)
            {
                if (descriptor.ImplementationInstance is IHostedService hostedService)
                    application.AddSingleton(hostedService);
                else
                    application.Add(ServiceDescriptor.Describe(typeof(IHostedService),
                        sp => entry.Create(sp), descriptor.Lifetime));
                continue;
            }

            var identity = (descriptor.ServiceType, descriptor.ServiceKey);
            if (!entries.TryGetValue(identity, out var group))
                entries.Add(identity, group = []);
            group.Add(entry);

            if (descriptor.ServiceType.IsGenericTypeDefinition)
            {
                entry.RegisterOpen(application);
            }
            else if (entry.Instance is { } instance)
            {
                application.Add(ServiceDescriptor.KeyedSingleton(descriptor.ServiceType, entry, instance));
            }
            else
            {
                application.Add(ServiceDescriptor.DescribeKeyed(descriptor.ServiceType, entry,
                    (sp, _) => entry.Create(sp), descriptor.Lifetime));
            }
        }
    }

    internal IServiceProvider Bind(IServiceProvider application) => new BusProvider(this, application);

    private sealed class Entry(BusServiceRegistration registration, ServiceDescriptor descriptor)
    {
        private bool usesDynamicHolder;

        public object? Instance => descriptor.IsKeyedService
            ? descriptor.KeyedImplementationInstance : descriptor.ImplementationInstance;

        public IServiceProvider Bind(IServiceProvider application) => registration.Bind(application);

        public void RegisterOpen(IServiceCollection application)
        {
            var implementation = descriptor.IsKeyedService ? descriptor.KeyedImplementationType : descriptor.ImplementationType;
            if (implementation == typeof(ScopeConsumerFactory<>) && descriptor.ServiceType == typeof(IConsumerFactory<>))
                application.Add(ServiceDescriptor.DescribeKeyed(descriptor.ServiceType, this, typeof(BoundConsumerFactory<>), descriptor.Lifetime));
            else if (implementation == typeof(GenericRequestClient<>) && descriptor.ServiceType == typeof(IRequestClient<>))
                application.Add(ServiceDescriptor.DescribeKeyed(descriptor.ServiceType, this, typeof(BoundRequestClient<>), descriptor.Lifetime));
            else
            {
                usesDynamicHolder = true;
                if (RuntimeFeature.IsDynamicCodeSupported)
                    application.Add(ServiceDescriptor.DescribeKeyed(typeof(OpenInstance<>), this, typeof(OpenInstance<>), descriptor.Lifetime));
            }
        }

        public object Create(IServiceProvider application)
        {
            if (Instance is { } instance)
                return instance;
            var provider = registration.Bind(application);
            if (descriptor.IsKeyedService && descriptor.KeyedImplementationFactory is { } keyedFactory)
                return keyedFactory(provider, descriptor.ServiceKey);
            if (!descriptor.IsKeyedService && descriptor.ImplementationFactory is { } factory)
                return factory(provider);
            var type = descriptor.IsKeyedService ? descriptor.KeyedImplementationType! : descriptor.ImplementationType!;
            return ActivatorUtilities.CreateInstance(provider, type);
        }

        public object CreateOpen(IServiceProvider application, Type requested)
        {
            var implementation = descriptor.IsKeyedService ? descriptor.KeyedImplementationType : descriptor.ImplementationType;
            if (implementation?.IsGenericTypeDefinition != true)
                return Create(application);
            return ActivatorUtilities.CreateInstance(Bind(application), implementation.MakeGenericType(requested.GenericTypeArguments));
        }

        public object Resolve(IServiceProvider application, Type requested)
        {
            if (usesDynamicHolder)
            {
                if (!RuntimeFeature.IsDynamicCodeSupported)
                    throw new NotSupportedException($"Register a closed implementation for custom bus service {requested} under NativeAOT.");
                var holder = typeof(OpenInstance<>).MakeGenericType(requested);
                return ((IOpenInstance)application.GetRequiredKeyedService(holder, this)).Value;
            }
            return application.GetRequiredKeyedService(requested, this);
        }
    }

    private sealed class BoundConsumerFactory<T>(IServiceProvider application, [ServiceKey] Entry entry)
        : ScopeConsumerFactory<T>(entry.Bind(application)) where T : class;

    private sealed class BoundRequestClient<T>(IServiceProvider application, [ServiceKey] Entry entry)
        : IRequestClient<T>, IDisposable where T : class
    {
        private readonly GenericRequestClient<T> client = ActivatorUtilities.CreateInstance<GenericRequestClient<T>>(entry.Bind(application));
        public Task<Response<TResponse>> GetResponseAsync<TResponse>(T request, Action<ISendContext>? contextCallback = null,
            CancellationToken cancellationToken = default, RequestTimeout timeout = default) where TResponse : class =>
            client.GetResponseAsync<TResponse>(request, contextCallback, cancellationToken, timeout);

        public Task<Response<T1, T2>> GetResponseAsync<T1, T2>(T request, Action<ISendContext>? contextCallback = null,
            CancellationToken cancellationToken = default, RequestTimeout timeout = default) where T1 : class where T2 : class =>
            client.GetResponseAsync<T1, T2>(request, contextCallback, cancellationToken, timeout);

        public void Dispose() => client.Dispose();
    }

    // Built-in DI supports open generic implementation types, but not open generic factories.
    // Close the bus-local implementation inside a container-owned holder of the same lifetime.
    private interface IOpenInstance { object Value { get; } }

    private sealed class OpenInstance<T>(IServiceProvider application, [ServiceKey] Entry entry)
        : IOpenInstance, IDisposable, IAsyncDisposable
    {
        public object Value { get; } = entry.CreateOpen(application, typeof(T));
        public void Dispose() => (Value as IDisposable)?.Dispose();
        public async ValueTask DisposeAsync()
        {
            if (Value is IAsyncDisposable disposable)
                await disposable.DisposeAsync();
            else
                Dispose();
        }
    }

    private sealed class BusProvider(BusServiceRegistration bus, IServiceProvider application)
        : IKeyedServiceProvider, IServiceScopeFactory, IServiceProviderIsKeyedService
    {
        public object? GetService(Type type) => GetKeyedService(type, null);

        public object? GetKeyedService(Type type, object? key)
        {
            if (key == null && IsProvider(type))
                return this;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            {
                var element = type.GenericTypeArguments[0];
                var values = Registrations(element, key).ToArray();
                if (values.Length > 0 || element == typeof(IBusHook))
                {
                    var array = Array.CreateInstance(element, values.Length);
                    for (int i = 0; i < values.Length; i++)
                        array.SetValue(values[i].Resolve(application, element), i);
                    return array;
                }
            }
            var entry = Registrations(type, key).LastOrDefault();
            if (entry != null)
                return entry.Resolve(application, type);
            if (key == null && type == typeof(OutboxSession))
                return null;
            return key == null ? application.GetService(type)
                : ((IKeyedServiceProvider)application).GetKeyedService(type, key);
        }

        private IEnumerable<Entry> Registrations(Type type, object? key)
        {
            if (bus.entries.TryGetValue((type, key), out var exact))
                return exact;
            if (type.IsConstructedGenericType && bus.entries.TryGetValue((type.GetGenericTypeDefinition(), key), out var open))
                return open;
            return [];
        }

        public object GetRequiredKeyedService(Type type, object? key) => GetKeyedService(type, key)
            ?? throw new InvalidOperationException($"No service of type {type} is registered for key {key}.");

        public bool IsService(Type type) => IsKeyedService(type, null);
        public bool IsKeyedService(Type type, object? key) =>
            (key == null && IsProvider(type)) || Registrations(type, key).Any() ||
            ((key != null || type != typeof(OutboxSession)) &&
                application.GetRequiredService<IServiceProviderIsKeyedService>().IsKeyedService(type, key));

        private static bool IsProvider(Type type) => type == typeof(IServiceProvider) ||
            type == typeof(IKeyedServiceProvider) || type == typeof(IServiceScopeFactory) ||
            type == typeof(IServiceProviderIsService) || type == typeof(IServiceProviderIsKeyedService);

        public IServiceScope CreateScope() => new BusScope(bus, application.CreateScope());
    }

    private sealed class BusScope(BusServiceRegistration bus, IServiceScope scope) : IServiceScope, IAsyncDisposable
    {
        public IServiceProvider ServiceProvider { get; } = bus.Bind(scope.ServiceProvider);
        public void Dispose() => scope.Dispose();
        public ValueTask DisposeAsync() => new AsyncServiceScope(scope).DisposeAsync();
    }
}
