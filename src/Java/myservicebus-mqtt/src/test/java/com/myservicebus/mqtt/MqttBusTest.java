package com.myservicebus.mqtt;

import com.myservicebus.MessageBus;
import java.net.URI;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.LinkedBlockingQueue;
import java.util.concurrent.TimeUnit;
import org.eclipse.paho.client.mqttv3.MqttConnectOptions;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;
import static org.junit.jupiter.api.Assertions.assertEquals;

class MqttBusTest {
    public record Probe(String value) { }

    @Test
    @EnabledIfEnvironmentVariable(named = "MQTT_TEST_BROKER", matches = ".+")
    void roundTripsThroughDirectedAndPublishedBusEndpoints() throws Exception {
        var received = new LinkedBlockingQueue<String>();
        var bus = MessageBus.factory.create(MqttFactoryConfigurator.class, cfg -> {
            cfg.host(URI.create(System.getenv("MQTT_TEST_BROKER")), () -> {
                var options = new MqttConnectOptions();
                if (System.getenv("MQTT_TEST_PASSWORD") != null) {
                    options.setUserName("blink");
                    options.setPassword(System.getenv("MQTT_TEST_PASSWORD").toCharArray());
                }
                return options;
            });
            cfg.handler("java-probe", Probe.class, ctx -> {
                received.add(ctx.getMessage().value());
                return CompletableFuture.completedFuture(null);
            });
        });
        bus.start();
        try {
            bus.getSendEndpoint("queue:java-probe").send(new Probe("command")).join();
            assertEquals("command", received.poll(10, TimeUnit.SECONDS));
            bus.publish(new Probe("event")).join();
            assertEquals("event", received.poll(10, TimeUnit.SECONDS));
        } finally { bus.stop(); }
    }
}
