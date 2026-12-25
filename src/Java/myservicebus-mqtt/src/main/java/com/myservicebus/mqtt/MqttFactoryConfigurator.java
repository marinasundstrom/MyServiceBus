package com.myservicebus.mqtt;

import com.myservicebus.*;
import com.myservicebus.di.ServiceCollection;
import java.net.URI;
import java.util.ArrayList;
import java.util.List;
import java.util.Objects;
import java.util.concurrent.CompletableFuture;
import java.util.function.Function;
import java.util.function.Supplier;
import org.eclipse.paho.client.mqttv3.MqttConnectOptions;

public final class MqttFactoryConfigurator implements BusFactoryConfigurator {
    private URI broker = URI.create("mqtt://localhost:1883");
    private Supplier<MqttConnectOptions> options = MqttConnectOptions::new;
    private final List<Registration> handlers = new ArrayList<>();

    public void host(URI address, Supplier<MqttConnectOptions> settings) {
        if (!("mqtt".equals(address.getScheme()) || "mqtts".equals(address.getScheme()))
                || address.getHost() == null || address.getUserInfo() != null || address.getFragment() != null
                || address.getQuery() != null || !(address.getPath().isEmpty() || address.getPath().equals("/"))) {
            throw new IllegalArgumentException("Expected a credential-free mqtt or mqtts broker URI.");
        }
        broker = address;
        options = Objects.requireNonNull(settings);
    }

    URI broker() { return broker; }
    MqttConnectOptions options() { return options.get(); }

    public <T> void handler(String endpoint, Class<T> contract, Function<ConsumeContext<T>, CompletableFuture<Void>> action) {
        handlers.add(bus -> bus.addHandler(endpoint, contract, EntityNameFormatter.format(contract),
                action, null, null, null, null, null));
    }

    void applyHandlers(MessageBusImpl bus) throws Exception {
        for (var registration : handlers) registration.apply(bus);
    }

    private interface Registration { void apply(MessageBusImpl bus) throws Exception; }

    public MessageBus build() {
        var services = ServiceCollection.create();
        configure(services);
        return services.buildServiceProvider().getService(MessageBus.class);
    }

    public void configure(ServiceCollection services) {
        services.from(MessageBusServices.class).addServiceBus(registration -> registration.using(
                MqttFactoryConfigurator.class, (context, transport) -> {
                    transport.host(broker, options);
                    transport.handlers.addAll(handlers);
                }));
    }
}
