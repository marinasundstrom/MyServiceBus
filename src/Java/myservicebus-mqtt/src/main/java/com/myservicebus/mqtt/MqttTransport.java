package com.myservicebus.mqtt;

import com.myservicebus.*;
import com.myservicebus.serialization.InboundMessageResolver;
import com.myservicebus.serialization.MessageSerializer;
import java.net.URI;

/** Registers MQTT as the transport used by the ordinary bus endpoints and consumers. */
public final class MqttTransport {
    private MqttTransport() { }

    public static void configure(BusRegistrationConfigurator bus, MqttFactoryConfigurator config) {
        var services = bus.getServiceCollection();
        services.addSingleton(MqttFactoryConfigurator.class, p -> () -> config);
        services.addSingleton(URI.class, p -> config::broker);
        services.addSingleton(TransportCapabilityDescriptor.class, p -> () -> MqttTransportFactory.CAPABILITIES);
        services.addSingleton(TransportFactory.class, p -> () -> new MqttTransportFactory(config.broker(), config::options,
                p.getService(InboundMessageResolver.class)));
        services.addSingleton(SendContextFactory.class, p -> DefaultSendContextFactory::new);
        services.addSingleton(PublishContextFactory.class, p -> DefaultPublishContextFactory::new);
        services.addSingleton(TransportSendEndpointProvider.class, p -> () -> new MqttSendEndpointProvider(
                p.getService(TransportFactory.class), p.getService(SendPipe.class),
                p.getService(MessageSerializer.class), config.broker(), p.getService(SendContextFactory.class)));
    }
}
