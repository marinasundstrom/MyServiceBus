package com.myservicebus.mqtt;

import static org.junit.jupiter.api.Assertions.*;
import java.net.URI;
import org.junit.jupiter.api.Test;

class MqttAddressTest {
    @Test
    void escapesEndpointNamesAndSeparatesEventAndCommandTopics() {
        var encoded = MqttTransportFactory.encode("rack/+/LED #1");
        assertEquals("rack%2F%2B%2FLED%20%231", encoded);
        assertEquals("myservicebus/endpoint/" + encoded, MqttTransportFactory.topic(URI.create("queue:" + encoded)));
        assertEquals("myservicebus/event/" + encoded, MqttTransportFactory.topic(URI.create("exchange:" + encoded)));
        assertThrows(IllegalArgumentException.class, () -> MqttTransportFactory.topic(URI.create("file:/tmp")));
    }
}
