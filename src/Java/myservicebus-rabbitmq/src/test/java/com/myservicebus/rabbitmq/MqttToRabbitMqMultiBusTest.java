package com.myservicebus.rabbitmq;

import com.myservicebus.ConsumeContext;
import com.myservicebus.Consumer;
import com.myservicebus.MessageBus;
import com.myservicebus.MessageBusHost;
import com.myservicebus.MessageBusServices;
import com.myservicebus.di.ServiceCollection;
import com.myservicebus.mqtt.MqttFactoryConfigurator;
import java.net.URI;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.TimeUnit;
import javax.inject.Inject;
import org.eclipse.paho.client.mqttv3.MqttConnectOptions;
import org.junit.jupiter.api.Test;
import org.testcontainers.containers.GenericContainer;
import org.testcontainers.containers.RabbitMQContainer;
import org.testcontainers.images.builder.Transferable;
import org.testcontainers.utility.DockerImageName;

import static org.junit.jupiter.api.Assertions.assertEquals;
import static org.junit.jupiter.api.Assertions.assertNotNull;
import static org.junit.jupiter.api.Assertions.assertNotSame;

public class MqttToRabbitMqMultiBusTest {
    public interface RabbitBus extends MessageBus {}
    public record DeviceCommand(String id, boolean broadcast) {}

    static class ScopeLog {
        final LinkedBlockingQueue<CommandSession> closed = new LinkedBlockingQueue<>();
    }

    public static class CommandSession implements AutoCloseable {
        private final ScopeLog log;
        private DeviceCommand command;

        @Inject
        CommandSession(ScopeLog log) {
            this.log = log;
        }

        void record(DeviceCommand command) {
            this.command = command;
        }

        @Override
        public void close() {
            log.closed.add(this);
        }
    }

    public static class ForwardCommand implements Consumer<DeviceCommand> {
        private final CommandSession session;
        private final RabbitBus rabbit;

        @Inject
        ForwardCommand(CommandSession session, RabbitBus rabbit) {
            this.session = session;
            this.rabbit = rabbit;
        }

        @Override
        public CompletableFuture<Void> consume(ConsumeContext<DeviceCommand> context) {
            var command = context.getMessage();
            session.record(command);
            return command.broadcast() ? rabbit.publish(command)
                    : rabbit.getSendEndpoint("queue:device-commands").send(command);
        }
    }

    @Test
    void forwardsCommandsFromMqttWithOneApplicationScopePerDelivery() throws Exception {
        try (var rabbit = new RabbitMQContainer(DockerImageName.parse("rabbitmq:4.1.8-alpine"));
             var mqtt = new GenericContainer<>("eclipse-mosquitto:2.0.22")
                     .withCopyToContainer(Transferable.of("listener 1883\nallow_anonymous true\n"),
                             "/mosquitto/config/mosquitto.conf")
                     .withExposedPorts(1883)) {
            rabbit.start();
            mqtt.start();
            var target = new LinkedBlockingQueue<DeviceCommand>();
            var subscriber = new LinkedBlockingQueue<DeviceCommand>();
            var scopes = new ScopeLog();
            var services = ServiceCollection.create();
            services.addSingleton(ScopeLog.class, () -> scopes);
            services.addScoped(CommandSession.class);
            var registration = services.from(MessageBusServices.class);
            registration.addServiceBus(RabbitBus.class, bus -> bus.using(RabbitMqFactoryConfigurator.class,
                    (context, cfg) -> {
                        cfg.host(rabbit.getHost(), rabbit.getAmqpPort(), credentials -> {
                            credentials.username(rabbit.getAdminUsername());
                            credentials.password(rabbit.getAdminPassword());
                        });
                        cfg.receiveEndpoint("device-commands", ep -> ep.handler(DeviceCommand.class,
                                delivery -> collect(target, delivery)));
                        cfg.receiveEndpoint("audit", ep -> ep.handler(DeviceCommand.class,
                                delivery -> collect(subscriber, delivery)));
                    }));
            registration.addServiceBus(bus -> {
                bus.addConsumer(ForwardCommand.class);
                bus.using(MqttFactoryConfigurator.class, (context, cfg) -> cfg.host(
                        URI.create("mqtt://" + mqtt.getHost() + ":" + mqtt.getMappedPort(1883)),
                        MqttConnectOptions::new));
            });

            var app = services.buildServiceProvider();
            try (var host = app.getRequiredService(MessageBusHost.class)) {
                host.start();
                var ingress = app.getRequiredService(MessageBus.class);
                var directed = new DeviceCommand("device-17", false);
                var broadcast = new DeviceCommand("device-42", true);

                ingress.publish(directed).get(10, TimeUnit.SECONDS);
                assertEquals(directed, target.poll(10, TimeUnit.SECONDS));
                var first = scopes.closed.poll(10, TimeUnit.SECONDS);
                assertNotNull(first);
                assertEquals(directed, first.command);

                ingress.publish(broadcast).get(10, TimeUnit.SECONDS);
                assertEquals(broadcast, target.poll(10, TimeUnit.SECONDS));
                assertEquals(broadcast, subscriber.poll(10, TimeUnit.SECONDS));
                var second = scopes.closed.poll(10, TimeUnit.SECONDS);
                assertNotNull(second);
                assertNotSame(first, second);
                assertEquals(broadcast, second.command);
            }
        }
    }

    private static CompletableFuture<Void> collect(LinkedBlockingQueue<DeviceCommand> inbox,
            ConsumeContext<DeviceCommand> delivery) {
        inbox.add(delivery.getMessage());
        return CompletableFuture.completedFuture(null);
    }
}
