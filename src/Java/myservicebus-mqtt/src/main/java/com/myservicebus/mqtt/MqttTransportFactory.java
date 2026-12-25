package com.myservicebus.mqtt;

import com.myservicebus.*;
import com.myservicebus.serialization.InboundMessageResolver;
import com.myservicebus.topology.ReceiveEndpointTransportTopology;
import java.net.URI;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;
import java.util.LinkedHashSet;
import java.util.Map;
import java.util.UUID;
import java.util.concurrent.CompletableFuture;
import java.util.function.Function;
import java.util.function.Supplier;
import org.eclipse.paho.client.mqttv3.*;
import org.eclipse.paho.client.mqttv3.persist.MemoryPersistence;
import java.lang.System.Logger;
import java.lang.System.Logger.Level;

final class MqttTransportFactory implements TransportFactory, AutoCloseable {
    static final TransportCapabilityDescriptor CAPABILITIES = new TransportCapabilityDescriptor("mqtt", Map.of(
            TransportCapabilities.DIRECTED_SEND, TransportCapabilitySupport.NATIVE,
            TransportCapabilities.PUBLISH_SUBSCRIBE, TransportCapabilitySupport.NATIVE));
    private static final Logger LOG = System.getLogger(MqttTransportFactory.class.getName());
    private final String server;
    private final Supplier<MqttConnectOptions> options;
    private final InboundMessageResolver resolver;
    private MqttClient publisher;

    MqttTransportFactory(URI broker, Supplier<MqttConnectOptions> options, InboundMessageResolver resolver) {
        boolean tls = "mqtts".equals(broker.getScheme());
        int port = broker.getPort() > 0 ? broker.getPort() : (tls ? 8883 : 1883);
        this.server = (tls ? "ssl://" : "tcp://") + broker.getHost() + ":" + port;
        this.options = options;
        this.resolver = resolver;
    }

    private MqttClient client() throws MqttException {
        return new MqttClient(server, UUID.randomUUID().toString(), new MemoryPersistence());
    }

    private MqttConnectOptions session(boolean reconnect) {
        var settings = options.get();
        settings.setCleanSession(true);
        settings.setAutomaticReconnect(reconnect);
        return settings;
    }

    static String encode(String name) {
        return URLEncoder.encode(name, StandardCharsets.UTF_8).replace("+", "%20")
                .replace("*", "%2A").replace("%7E", "~");
    }

    public TransportCapabilityDescriptor getCapabilities() { return CAPABILITIES; }
    public String getPublishAddress(String entity) { return "exchange:" + encode(entity); }
    public String getSendAddress(String endpoint) { return "queue:" + encode(endpoint); }

    static String topic(URI address) {
        String kind = switch (address.getScheme()) {
            case "queue" -> "endpoint";
            case "exchange" -> "event";
            default -> throw new IllegalArgumentException("Unsupported MQTT destination " + address.getScheme());
        };
        return "myservicebus/" + kind + "/" + encode(address.getSchemeSpecificPart());
    }

    public SendTransport getSendTransport(URI address) {
        String topic = topic(address);
        return (body, headers, contentType) -> publish(topic, body);
    }

    private synchronized void publish(String topic, byte[] body) {
        try {
            if (publisher == null) publisher = client();
            if (!publisher.isConnected()) publisher.connect(session(false));
            publisher.publish(topic, body, 0, false);
        } catch (MqttException e) {
            throw new IllegalStateException("MQTT publish failed for " + topic, e);
        }
    }

    public ReceiveTransport createReceiveTransport(ReceiveEndpointTransportTopology topology,
            Function<TransportMessage, CompletableFuture<Void>> handler, Function<String, Boolean> registered) {
        var topics = new LinkedHashSet<String>();
        topics.add(topic(URI.create(getSendAddress(topology.name()))));
        topology.bindings().forEach(binding -> topics.add(topic(URI.create(getPublishAddress(binding.getEntityName())))));
        return new ReceiveTransport() {
            private MqttClient receiver;

            private void subscribe() throws MqttException {
                receiver.subscribe(topics.toArray(String[]::new), new int[topics.size()]);
            }

            public void start() throws MqttException {
                receiver = client();
                receiver.setCallback(new MqttCallbackExtended() {
                    public void connectComplete(boolean reconnect, String uri) {
                        if (reconnect) {
                            try { subscribe(); }
                            catch (MqttException e) { LOG.log(Level.ERROR, "MQTT resubscription failed", e); }
                        }
                    }
                    public void connectionLost(Throwable cause) { LOG.log(Level.WARNING, "MQTT connection lost", cause); }
                    public void deliveryComplete(IMqttDeliveryToken token) { }
                    public void messageArrived(String topic, MqttMessage message) {
                        try {
                            var packet = new TransportMessage(message.getPayload(), Map.of());
                            var types = resolver.resolve(packet).getMessageTypes();
                            if (registered == null || (types.isEmpty() ? registered.apply(null) :
                                    types.stream().anyMatch(registered::apply))) handler.apply(packet).join();
                        } catch (Exception e) { LOG.log(Level.ERROR, "Failed to consume " + topic, e); }
                    }
                });
                try {
                    receiver.connect(session(true));
                    subscribe();
                } catch (MqttException e) {
                    stop();
                    throw e;
                }
            }

            public void stop() throws MqttException { closeClient(receiver); }
        };
    }

    private static void closeClient(MqttClient client) throws MqttException {
        if (client == null) return;
        try { if (client.isConnected()) client.disconnect(); }
        finally { client.close(true); }
    }

    public synchronized void close() throws MqttException { closeClient(publisher); }
}
