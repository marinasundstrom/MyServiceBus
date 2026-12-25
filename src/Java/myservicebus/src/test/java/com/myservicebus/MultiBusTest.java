package com.myservicebus;

import com.myservicebus.serialization.EnvelopeMessageSerializer;
import com.myservicebus.di.ServiceCollection;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.CompletionException;
import javax.inject.Inject;
import org.junit.jupiter.api.Test;
import static org.junit.jupiter.api.Assertions.*;

class MultiBusTest {
    public record Probe(String value) { }
    static class Inbox extends ArrayList<String> { }

    public static class Orders implements Consumer<Probe> {
        private final Inbox inbox;

        @Inject
        Orders(Inbox inbox) {
            this.inbox = inbox;
        }

        @Override
        public CompletableFuture<Void> consume(ConsumeContext<Probe> context) {
            inbox.add("order-" + context.getMessage().value());
            return CompletableFuture.completedFuture(null);
        }
    }

    public static class Devices implements Consumer<Probe> {
        private final Inbox inbox;

        @Inject
        Devices(Inbox inbox) {
            this.inbox = inbox;
        }

        @Override
        public CompletableFuture<Void> consume(ConsumeContext<Probe> context) {
            inbox.add("device-" + context.getMessage().value());
            return CompletableFuture.completedFuture(null);
        }
    }

    @Test
    void dispatchesOnlyToConsumersOfTheSelectedBus() throws Exception {
        var inbox = new Inbox();
        var services = ServiceCollection.create();
        services.addSingleton(Inbox.class, () -> inbox);
        var registration = services.from(MessageBusServices.class);
        registration.addServiceBus(bus -> {
            bus.addConsumer(Orders.class);
            configureTransport(bus);
        });
        registration.addServiceBus(DeviceBus.class, bus -> {
            bus.addConsumer(Devices.class);
            configureTransport(bus);
        });
        assertThrows(IllegalArgumentException.class, () -> registration.addServiceBus(DeviceBus.class, bus -> {}));
        var app = services.buildServiceProvider();
        try (var host = app.getRequiredService(MessageBusHost.class)) {
            host.start();
            app.getRequiredService(MessageBus.class).publish(new Probe("1")).join();
            app.getRequiredService(DeviceBus.class).publish(new Probe("2")).join();
            assertEquals(List.of("order-1", "device-2"), inbox);
        }
    }

    @Test
    void startupFailureStopsPreviouslyStartedBuses() throws Exception {
        var services = ServiceCollection.create();
        var registration = services.from(MessageBusServices.class);
        registration.addServiceBus(OrderBus.class, this::configureTransport);
        registration.addServiceBus(DeviceBus.class, bus -> {
            configureTransport(bus);
            bus.requireTransportCapability("missing-capability");
        });
        var app = services.buildServiceProvider();
        try (var host = app.getRequiredService(MessageBusHost.class)) {
            assertThrows(UnsupportedTransportCapabilityException.class, host::start);
            var failure = assertThrows(CompletionException.class,
                    () -> app.getRequiredService(OrderBus.class).publish(new Probe("stopped")).join());
            assertInstanceOf(IllegalStateException.class, failure.getCause());
        }
    }

    public interface DeviceBus extends MessageBus {}
    public interface OrderBus extends MessageBus {}
    public record Order(String deviceId) {}

    static class Session implements AutoCloseable {
        private final Inbox inbox;

        @Inject
        Session(Inbox inbox) { this.inbox = inbox; }

        @Override
        public void close() { inbox.add("disposed"); }
    }

    public static class DispatchDevice implements Consumer<Order> {
        private final Session session;
        private final DeviceBus devices;

        @Inject
        DispatchDevice(Session session, DeviceBus devices) {
            this.session = session;
            this.devices = devices;
        }

        public CompletableFuture<Void> consume(ConsumeContext<Order> context) {
            session.inbox.add("order-" + context.getMessage().deviceId());
            return devices.publish(new Probe(context.getMessage().deviceId()));
        }
    }

    @Test
    void markerBusesUseSharedApplicationDependenciesInsideConsumerScope() throws Exception {
        var services = ServiceCollection.create();
        var registration = services.from(MessageBusServices.class);
        registration.addServiceBus(OrderBus.class, bus -> {
            bus.addConsumer(DispatchDevice.class);
            configureTransport(bus);
        });
        registration.addServiceBus(DeviceBus.class, bus -> {
            bus.addConsumer(Devices.class);
            configureTransport(bus);
        });
        var inbox = new Inbox();
        services.addSingleton(Inbox.class, () -> inbox);
        services.addScoped(Session.class);
        var app = services.buildServiceProvider();
        try (var host = app.getRequiredService(MessageBusHost.class)) {
            host.start();
            app.getRequiredService(OrderBus.class).publish(new Order("42")).join();
            assertEquals(List.of("order-42", "device-42", "disposed"), inbox);
        }
    }

    private void configureTransport(BusRegistrationConfigurator bus) {
        var local = bus.getServiceCollection();
        var transport = new MessageBusLoggingTest.InMemoryTransportFactory();
        local.addSingleton(TransportFactory.class, () -> transport);
        local.addSingleton(TransportSendEndpointProvider.class, () ->
                new MessageBusLoggingTest.InMemoryTransportSendEndpointProvider(transport, new EnvelopeMessageSerializer()));
    }
}
