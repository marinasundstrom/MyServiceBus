# MQTT transport

Use MQTT for commands addressed to live devices and events delivered to currently connected subscribers. Applications use the standard MyServiceBus send endpoints, publish endpoint and typed consumers.

| MyServiceBus operation | MQTT topic or behavior |
| --- | --- |
| Send to `queue:device-42` | Publish to `myservicebus/endpoint/device-42`. The receiver subscribes using its configured endpoint name. |
| Publish a contract | Publish to `myservicebus/event/{entity}` using the contract's entity name. Each receiver subscribes to its bound entities. |
| Message body | The default MyServiceBus JSON envelope carries the contract URNs, headers, body and correlation metadata. |
| Endpoint lifecycle | Each receiver has a clean session and restores its subscriptions on reconnect. |

Names are UTF-8 percent-encoded as single topic levels. A slash or MQTT wildcard in a name is literal data. For cross-language publishing, use matching entity names and wire contract URNs on both peers.

## .NET

Reference `Sundstrom.MyServiceBus.Mqtt`. The optional configuration delegate configures MQTTnet authentication and connection settings. The adapter assigns a separate client ID to each connection.

```csharp
services.AddServiceBus(bus =>
{
    bus.AddConsumer<BlinkHandler, BlinkCommand>("device-42");
    bus.UsingMqtt(new Uri("mqtts://broker.example:8883"),
        options => options.WithCredentials(username, password));
});

var endpoint = await messageBus.GetSendEndpoint(new Uri("queue:device-42"));
await endpoint.Send(command, cancellationToken: cancellationToken);
await messageBus.Publish(completion, cancellationToken: cancellationToken);
```

## JVM

Reference `io.github.marinasundstrom.myservicebus:myservicebus-mqtt`. Register consumers with the standard Java bus configuration. Supply a fresh Paho options instance per connection.

```java
services.from(MessageBusServices.class).addServiceBus(bus -> {
    bus.addConsumer(BlinkHandler.class, definition -> definition.endpointName("device-42"));
    bus.using(MqttFactoryConfigurator.class, (context, mqtt) -> {
        mqtt.host(URI.create("mqtts://broker.example:8883"), () -> {
            var options = new MqttConnectOptions();
            options.setUserName(username);
            options.setPassword(password);
            return options;
        });
    });
});
```

Run `gradle :myservicebus-mqtt:test` for the address tests. Set `MQTT_TEST_BROKER` to a local broker URI to enable the bus-level send and publish test.

## Delivery semantics

Both directions use QoS 0 and unretained messages. A successful send allows the application to report that it submitted the command. An application-level completion event can confirm device execution. Commands issued during a disconnect may be lost. One logical device should own each directed endpoint name. Multiple sessions using the same name each receive a copy.

The capability descriptor advertises directed sends and publish/subscribe. This transport provides live subscriptions to concrete contract entities. Durable queues, competing consumers, broker acknowledgements, offline command replay and dead-letter storage are outside its supported capabilities. The default envelope is the supported interoperability format.
