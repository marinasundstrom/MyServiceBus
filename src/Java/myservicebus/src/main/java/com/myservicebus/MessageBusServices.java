package com.myservicebus;

import java.lang.reflect.InvocationTargetException;
import java.lang.reflect.Method;
import java.lang.reflect.Proxy;
import java.util.Arrays;
import java.util.Objects;
import java.util.function.Consumer;
import java.util.function.Function;
import java.util.function.Supplier;

import com.myservicebus.di.ServiceProvider;
import com.myservicebus.di.ServiceProviderBasedProvider;
import com.myservicebus.di.ServiceCollection;
import com.myservicebus.di.ServiceCollectionDecorator;
import com.myservicebus.logging.LoggerFactory;
import com.myservicebus.logging.ConsoleLoggerFactory;
import com.myservicebus.logging.ConsoleLoggerConfig;

public class MessageBusServices extends ServiceCollectionDecorator {

    private record RegisteredBus<T extends MessageBus>(ServiceProviderBasedProvider<T> factory)
            implements ServiceProviderBasedProvider<T> {
        @Override
        public Supplier<? extends T> create(ServiceProvider provider) {
            return factory.create(provider);
        }
    }

    public MessageBusServices(ServiceCollection inner) {
        super(inner);
    }

    public ServiceCollection addServiceBus(Consumer<BusRegistrationConfigurator> configure) {
        return register(configure, inner, Function.identity());
    }

    /** Registers an additional bus under a marker interface in the application container. */
    public <TBus extends MessageBus> ServiceCollection addServiceBus(Class<TBus> marker,
            Consumer<BusRegistrationConfigurator> configure) {
        Objects.requireNonNull(configure);
        if (!marker.isInterface() || marker == MessageBus.class || !MessageBus.class.isAssignableFrom(marker)
                || !Arrays.asList(MessageBus.class.getMethods()).containsAll(Arrays.asList(marker.getMethods()))) {
            throw new IllegalArgumentException("Expected a marker interface extending MessageBus.");
        }
        if (inner.getDescriptors().stream().anyMatch(d -> d.getServiceType().equals(marker))) {
            throw new IllegalArgumentException("Bus already registered: " + marker.getName());
        }
        var runtime = ServiceCollection.create();
        // Resolve the application provider when DI constructs the marker, after all registrations.
        record Application(ServiceProvider provider) {}
        runtime.from(MessageBusServices.class).register(configure, inner,
                local -> local.getRequiredService(Application.class).provider());
        inner.tryAddScoped(ConsumeContextProvider.class, ConsumeContextProvider::new);
        inner.addSingleton(marker, new RegisteredBus<>(app -> () -> {
            var local = ServiceCollection.create();
            runtime.forEach(local::add);
            local.addSingleton(Application.class, () -> new Application(app));
            MessageBus bus = local.buildServiceProvider().getRequiredService(MessageBus.class);
            return marker.cast(Proxy.newProxyInstance(marker.getClassLoader(), new Class<?>[] { marker },
                    (proxy, method, args) -> {
                        if (method.getDeclaringClass() == Object.class) {
                            if (method.getName().equals("equals")) return proxy == args[0];
                            if (method.getName().equals("hashCode")) return System.identityHashCode(proxy);
                        }
                        try {
                            return method.invoke(bus, args);
                        } catch (InvocationTargetException ex) {
                            throw ex.getCause();
                        }
                    }));
        }));
        inner.tryAddSingleton(MessageBusHost.class, app -> () -> new MessageBusHost(inner.getDescriptors().stream()
                .filter(descriptor -> descriptor.getImplementationFactory() instanceof RegisteredBus<?>)
                .map(descriptor -> descriptor.getServiceType())
                .distinct()
                .map(type -> app.getRequiredService(type.asSubclass(MessageBus.class)))
                .toList()));
        return inner;
    }

    private ServiceCollection register(Consumer<BusRegistrationConfigurator> configure,
            ServiceCollection consumerServices, Function<ServiceProvider, ServiceProvider> consumerProvider) {
        boolean hasLogger = inner.getDescriptors().stream()
                .anyMatch(d -> d.getServiceType().equals(LoggerFactory.class));
        if (!hasLogger) {
            inner.addSingleton(LoggerFactory.class,
                    sp -> () -> new ConsoleLoggerFactory(new ConsoleLoggerConfig()));
        }

        BusRegistrationConfiguratorImpl cfg = new BusRegistrationConfiguratorImpl(inner, consumerServices);
        if (configure != null) {
            configure.accept(cfg);
        }
        cfg.complete();

        inner.addSingleton(MessageBus.class, new RegisteredBus<>(sp -> () -> {
            Object factoryConfigurator = null;
            if (cfg.getFactoryConfiguratorClass() != null) {
                factoryConfigurator = sp.getService(cfg.getFactoryConfiguratorClass());
                if (cfg.getTransportConfigure() != null) {
                    BusRegistrationContext context = new BusRegistrationContext(sp);
                    cfg.getTransportConfigure().accept(context, factoryConfigurator);
                }
            }
            ServiceProvider application = consumerProvider.apply(sp);
            MessageBusImpl bus = new MessageBusImpl(sp, type -> new ScopeConsumerFactory(application), application);
            if (factoryConfigurator != null) {
                try {
                    Method m = factoryConfigurator.getClass().getDeclaredMethod("applyHandlers", MessageBusImpl.class);
                    m.setAccessible(true);
                    m.invoke(factoryConfigurator, bus);
                } catch (ReflectiveOperationException ex) {
                    throw new RuntimeException("Failed to apply handlers", ex);
                }
            }
            return bus;
        }));

        inner.addSingleton(ReceiveEndpointConnector.class,
                sp -> () -> (ReceiveEndpointConnector) sp.getService(MessageBus.class));

        inner.addSingleton(LocalDelayScheduler.class, sp -> () -> new DefaultLocalDelayScheduler());
        inner.tryAddSingleton(InMemoryJobService.class,
                sp -> () -> new InMemoryJobService(
                        sp.getRequiredService(JobConsumerRegistry.class),
                        sp,
                        sp.getRequiredService(LocalDelayScheduler.class)));
        inner.tryAddSingleton(JobProvider.class,
                sp -> () -> sp.getRequiredService(InMemoryJobService.class));
        inner.tryAddSingleton(JobClient.class,
                sp -> () -> sp.getRequiredService(JobProvider.class));
        inner.tryAddSingleton(JobSource.class,
                sp -> () -> sp.getRequiredService(JobProvider.class));
        inner.tryAddSingleton(RecurringJobProvider.class,
                sp -> () -> new InMemoryRecurringJobProvider(
                        sp.getRequiredService(JobClient.class),
                        (LocalDelayScheduler) sp.getService(LocalDelayScheduler.class)));
        inner.tryAddSingleton(RecurringJobSource.class,
                sp -> () -> (RecurringJobSource) sp.getRequiredService(RecurringJobProvider.class));
        inner.tryAddSingleton(RecurringJobScheduler.class,
                sp -> () -> new RecurringJobSchedulerImpl(
                        (RecurringJobProvider) sp.getService(RecurringJobProvider.class)));
        inner.tryAddSingleton(InMemoryScheduledWorkSource.class, sp -> () -> new InMemoryScheduledWorkSource());
        inner.tryAddSingleton(ScheduledWorkSource.class,
                sp -> () -> sp.getRequiredService(InMemoryScheduledWorkSource.class));
        inner.tryAddScoped(ScheduleMessageProvider.class,
                sp -> () -> new InMemoryScheduleMessageProvider(
                        (PublishEndpoint) sp.getService(MessageBus.class),
                        (SendEndpointProvider) sp.getService(MessageBus.class),
                        (LocalDelayScheduler) sp.getService(LocalDelayScheduler.class),
                        sp.getRequiredService(InMemoryScheduledWorkSource.class),
                        sp.getServices(ScheduledWorkObserver.class)));
        inner.addScoped(MessageScheduler.class,
                sp -> () -> new MessageSchedulerImpl(
                        (ScheduleMessageProvider) sp.getService(ScheduleMessageProvider.class)));

        return inner;
    }
}
