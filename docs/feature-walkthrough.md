# Feature Walkthrough

This guide compares basic usage of MyServiceBus in C# and Java. It is split into basics and advanced sections so newcomers can focus on fundamental messaging patterns before exploring configuration and other features.

For an explanation of why the C# and Java examples differ, see the [design decisions](development/design-decisions.md).  
For Java build and run instructions, including JDK 17 setup and how to run the test app, see [`src/Java/README.md`](../src/Java/README.md). Kotlin uses the same JVM runtime through a native projection; see the [Kotlin guide](kotlin/how-to-use.md), [executable introduction](../src/Kotlin/sample), and [Ktor server sample](../src/Kotlin/ktor-sample).

## Contents

- [Basics](#basics)
  - [Setup](#setup)
  - [Publishing](#publishing)
  - [Sending](#sending)
  - [Consuming Messages](#consuming-messages)
  - [Retries](#retries)
  - [Error Handling](#error-handling)
  - [Request/Response](#requestresponse)
  - [Anonymous Messages](#anonymous-messages)
  - [Adding Headers](#adding-headers)
  - [Mediator (In-Memory Transport)](#mediator-in-memory-transport)
- [Advanced](#advanced)
  - [Configuration](#configuration)
  - [JSON interoperability profiles](#json-interoperability-profiles)
  - [Dependency Injection](#dependency-injection)
  - [Multiple buses](#multiple-buses)
  - [Logging](#logging)
  - [OpenTelemetry](#opentelemetry)
  - [Hooks and Runtime Monitoring](#hooks-and-runtime-monitoring)
  - [Health checks](#health-checks)
  - [Filters](#filters)
  - [Scheduling Messages](#scheduling-messages)
  - [Tracked Job Consumers](#tracked-job-consumers)
  - [Transactional Outbox and Inbox](#transactional-outbox-and-inbox)
  - [Unit Testing with the In-Memory Test Harness](#unit-testing-with-the-in-memory-test-harness)

## Basics

### Setup

The examples below use the fluent configuration pattern unless noted. The factory pattern is demonstrated as well.

> **Why the internal ServiceProvider abstraction exists**
>
> MyServiceBus relies on scoped services to create consumers per message and to flow contextual data (headers, cancellation tokens, tracing) through send/publish/consume pipelines. The container integration is how MyServiceBus achieves MassTransit-like behavior without global state.
> Java applications can start with the bus factory below without adopting or directly using this abstraction.

#### C#

Using the ASP.NET Core host builder (fluent configuration pattern):

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddServiceBus(x =>
{
    x.AddConsumer<SubmitOrderConsumer>();
    // or register all consumers in an assembly
    x.AddConsumers(typeof(SubmitOrderConsumer).Assembly);

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.ConfigureEndpoints(context);
    });
});

var app = builder.Build();
await app.StartAsync();

var bus = app.Services.GetRequiredService<IMessageBus>();
```

Consumer-specific policy can be kept with the consumer in a reusable definition
instead of being repeated in transport configuration:

```csharp
public sealed class SubmitOrderConsumerDefinition
    : ConsumerDefinition<SubmitOrderConsumer>
{
    public SubmitOrderConsumerDefinition()
    {
        EndpointName = "submit-order";
        ConcurrentMessageLimit = 8;
    }
}

x.AddConsumer<SubmitOrderConsumer>(new SubmitOrderConsumerDefinition());
```

For local configuration, the same definition model is available inline:

```csharp
x.AddConsumer<SubmitOrderConsumer>(definition =>
{
    definition.EndpointName = "submit-order";
    definition.ConcurrentMessageLimit = 8;
});
```

An explicitly configured receive endpoint overrides the definition; otherwise
the definition overrides transport defaults.

For .NET NativeAOT and trimmed applications, reference the `Sundstrom.MyServiceBus.Generators` analyzer and replace reflection-based assembly scanning with the generated catalog:

```csharp
using MyServiceBus.Generated;

builder.Services.AddServiceBus(x =>
{
    x.AddGeneratedConsumers();
});
```

The C# generator also discovers attributed methods and eligible methods on attributed classes. The method is the consumer; its containing C# type is only an organizational container. A static class can optionally group several related consumer methods on one endpoint instead of spreading them across one class per message. The first ordinary parameter is the message, known context and cancellation parameters come from the receive pipeline, and remaining parameters resolve as scoped services. `[Consumer("orders")]` sets the receive endpoint explicitly:

```csharp
[Consumer("orders")]
public static class OrderConsumers
{
    public static Task ReceiveOrder(
        Order order,
        ConsumeContext<Order> context,
        IOrderRepository orders,
        CancellationToken cancellationToken)
        => orders.Receive(order, cancellationToken);

    public static Task CancelOrder(
        CancelOrder command,
        IOrderRepository orders,
        CancellationToken cancellationToken)
        => orders.Cancel(command, cancellationToken);
}
```

One-way methods can return `Task`, `ValueTask`, or `void`. Request handlers can return `Task<TResponse>` or `ValueTask<TResponse>`; MyServiceBus awaits the operation and sends the value through the consume context as the correlated response. The context parameter is still optional: inject `ConsumeContext<TMessage>` when the method needs headers or other receive metadata. No `IConsumer` interface is required. Reflection discovery through `AddConsumers(...)` recognizes the same declarations. A class can instead be registered and mapped explicitly through the fluent API without an attribute:

Method names are unrestricted; discovery does not require the name `Consume`.

```csharp
x.AddConsumerMethods(typeof(OrderConsumers), "receive-order");
```

A bare method-level attribute uses the method name as the endpoint convention:

```csharp
public static class OrderFunctions
{
    [Consumer]
    public static Task OrderSubmittedConsumer(ConsumeContext<OrderSubmitted> context)
        => Task.CompletedTask;
}
```

A response-returning method provides request-response semantics without a consumer class:

```csharp
public static class OrderFunctions
{
    [Consumer("submit-order")]
    public static Task<SubmitOrderResponse> SubmitOrder(
        SubmitOrder order,
        IOrderService orders,
        CancellationToken cancellationToken)
        => orders.Submit(order, cancellationToken);
}
```

The request must carry a response address. Missing response routing and method failures use the normal consume fault path. Synchronous response values are not supported.

`[Consumer("orders")]` can also be placed on a normal class that implements `IConsumer<T>`. In that case it overrides the endpoint mapping and does not register `Consume` as a separate method consumer:

```csharp
[Consumer("orders")]
public sealed class SubmitOrderConsumer : IConsumer<SubmitOrder>
{
    public Task Consume(ConsumeContext<SubmitOrder> context) => /* ... */;
}
```

Consumer interfaces and attributes are local application declarations, not shared wire contracts. See [Consumer method dispatch](development/consumer-method-dispatch.md) and the website platform-parity matrix for the current C# and Java boundaries.

Choose between a consumer class and consumer methods based on size and grouping. A substantial consumer generally merits its own `IConsumer<T>` class. When a class would mainly act as a de-facto namespace for several related handlers, grouped static methods are the more direct shape. Preview Raven integration can apply the same `Consumer` attribute to a namespace-level function: Raven lowers it to an attributed CLR method, and assembly reflection discovers it without making the compiler-generated containing type part of the consumer model. The packaged .NET 11 experiment executes that form with a named parenthesized union, `union OrderCommand(SubmitOrder | CancelOrder)`, and verifies that only the two concrete contracts enter topology. Raven-generated registration for trimmed or NativeAOT applications remains future work. The Raven samples pin SDK 0.1.16, with the saga macro compiler API pinned to the same version. Record parameter patterns such as `func RecordSubmission(SubmitOrder(let orderId): SubmitOrder, audit: UnionConsumerAudit)` bind payloads at the function boundary; the union package smoke exercises this form. See the [Raven saga prototype](../test/Experiments/RavenSagaDsl/README.md#compiler-upgrade) for compiler migration notes.

Reflection and generation differ only in discovery and registration: reflection scans declarations at startup, while the generator scans the compilation and emits explicit typed registrations. Both use the same consumer topology and receive pipeline after registration.

The class itself does not need an attribute when individual methods are marked. Reflection scanning is bounded by the supplied assemblies and can optionally be narrowed with a type predicate:

```csharp
x.AddConsumers(
    type => type.Namespace == "Sales.Consumers",
    typeof(OrderFunctions).Assembly);
```

Java has the corresponding explicit catalog boundary and an optional standard annotation processor:

```java
cfg.addConsumer(SubmitOrderConsumer.class, SubmitOrder.class);
cfg.addConsumerMethod(
    OrderConsumers.class,
    Order.class,
    "orders",
    (provider, context) -> OrderConsumers.receive(context.getMessage()));
```

```groovy
dependencies {
    annotationProcessor project(':myservicebus-processor')
}
```

```java
GeneratedConsumerCatalog.INSTANCE.register(cfg);
```

Java uses the same definition semantics with its native fluent shape:

```java
cfg.addConsumer(SubmitOrderConsumer.class, definition -> definition
        .endpointName("submit-order")
        .concurrentMessageLimit(8));
```

Reusable Java definitions can extend `ConsumerDefinition<TConsumer>` and be
passed to the same registration overload. Definitions are retained separately
from realized topology so future Java and Kotlin projections can share policy
without sharing source-level API shapes. See
[Consumer definitions](development/consumer-definitions.md) for the current
boundary and planned additions.

See [NativeAOT](development/native-aot.md) for the current support boundary.

### Explicit wire contracts and integration APIs

Use separate names for the wire contract (URN), broker entity, and receive endpoint.
A broker entity override does not change the URN. Shared explicit names allow C# and
Java applications to use different local namespaces, packages, and type names.

```csharp
[MessageUrn("urn:message:Acme:OrderSubmitted", false)]
[EntityName("acme-order-submitted")]
public record LocalOrderSubmitted(string OrderId);

// Inside AddServiceBus; overrides the attribute for this bus.
x.SetMessageUrn<LocalOrderSubmitted>("urn:message:Acme:OrderSubmitted");
x.AddConsumer(runtimeConsumerType);

// IPublishEndpoint resolves the concrete runtime type, or accepts an explicit type.
await publishEndpoint.Publish(message, message.GetType());
```

```java
@MessageUrnName(value = "urn:message:Acme:OrderSubmitted", useDefaultPrefix = false)
@EntityName("acme-order-submitted")
public record JavaOrderSubmitted(String orderId) { }

cfg.setMessageUrn(JavaOrderSubmitted.class, "urn:message:Acme:OrderSubmitted");
cfg.addConsumer(OrderConsumer.class);
bus.publish(JavaOrderSubmitted.class, message).join();
```

The attribute/annotation defaults to the `urn:message:` prefix, matching the
[pinned MassTransit 8.5.1 attribute convention](https://github.com/MassTransit/MassTransit/blob/v8.5.1/src/MassTransit.Abstractions/Attributes/MessageUrnAttribute.cs).
Pass `false`/`useDefaultPrefix = false` when
supplying a complete URN. MyServiceBus also accepts the complete standard-prefixed URN with the flag set to
false; MassTransit 8.5.1 requires its standard-prefixed identity to be supplied as a
short name with the default flag.
Bus-local overrides freeze when configuration completes; duplicate registered
identities and late mutations fail. Configure identities before building the bus.

Definitions can combine endpoint naming, concurrency, prefetch, and retry policy:

```csharp
x.AddConsumer<OrderConsumer>(definition =>
{
    definition.EndpointName = "orders";
    definition.ConcurrentMessageLimit = 8;
    definition.PrefetchCount = 16;
    definition.ConfigureMessage<LocalOrderSubmitted>(pipe => pipe.UseRetry(3));
});
```

```java
cfg.addConsumer(OrderConsumer.class, new ConsumerDefinition<OrderConsumer>()
        .endpointName("orders").concurrentMessageLimit(8).prefetchCount(16)
        .configurePipeline(pipe -> pipe.useRetry(3)));
```

C# runtime-type registration/publication uses reflection; NativeAOT applications
should use the existing typed/generated paths. The Java class-token overload
publishes the selected contract, including when the object has a more specific type.

RabbitMQ publications install bindings from the selected concrete exchange to its
eligible base and interface exchanges, including for publisher-only buses. Consumers
match any advertised URN. The default JSON serializers materialize property-only C#
interfaces and Java getter interfaces; method behavior is not a message contract.
Custom serializers and NativeAOT applications must provide their own supported
contract materialization. Outbox publication persists the resolved exchange names
and creates bindings at dispatch, so capture does not require a broker connection.

Malformed and null payloads raise `MessageDeserializationException` before invoking
the consumer. RabbitMQ preserves the original body in `_error`. Unrecognized
contracts go to `_skipped` and emit a warning plus `MessageSkippedHookEvent` after
successful settlement. Monitoring exports a `skipped` observation with advertised
URNs, respecting message-identity capture settings. Repeated unchanged empty outbox
polls are exported at the heartbeat interval; work, failures, recovery, and backlog
changes remain immediate. Local outbox hooks still observe every cycle.

See [Contract migration](development/message-contract-migration.md) before updating
existing Java deployments or applications that use nested C# message types.

**Without host (fluent configuration pattern)**

Outside of an ASP.NET host (or generic host), the fluent configuration pattern can populate an `IServiceCollection` directly.

```csharp
var services = new ServiceCollection();

services.AddServiceBus(x =>
{
    x.AddConsumer<SubmitOrderConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.ConfigureEndpoints(context);
    });
});

IServiceProvider serviceProvider = services.BuildServiceProvider();
var bus = serviceProvider.GetRequiredService<IMessageBus>();
await bus.StartAsync(CancellationToken.None);
```

Standalone `StartAsync` executes consumer initialization once. Do not enumerate
`IPostBuildAction` manually; hosted and standalone startup share this initialization.
Dispose the service provider after stopping the bus.

**Factory pattern**

The factory pattern uses `MessageBus.Factory` to create a self-contained bus without building an `IServiceCollection`. The factory spins up its own service provider, so consumers must have parameterless constructors and cannot rely on application dependencies. This mirrors the Java pattern but in .NET the standard practice is to use dependency injection via `AddServiceBus`.

The factory uses `DefaultConstructorConsumerFactory` by default to instantiate consumers. A different factory can be supplied if your consumers require dependencies:

```csharp
IMessageBus bus = MessageBus.Factory.Create<RabbitMqFactoryConfigurator>(cfg =>
{
    cfg.SetConsumerFactory(typeof(ScopeConsumerFactory<>));
    cfg.ReceiveEndpoint("orders", e => e.Consumer<SubmitOrderConsumer, SubmitOrder>());
});
```

For Java, the bus factory is the recommended boundary when integrating MyServiceBus into an application that already has its own container. A complete bus can use an endpoint handler without constructing a MyServiceBus service collection:

```java
MessageBus bus = MessageBus.factory.create(RabbitMqFactoryConfigurator.class, cfg -> {
    cfg.host("localhost");
    cfg.receiveEndpoint("submit-order", endpoint ->
        endpoint.handler(SubmitOrder.class, context ->
            new SubmitOrderConsumer().consume(context)));
});

bus.start();
```

For class-based consumers, register the message-to-consumer mapping on the endpoint and adapt the application container through `setConsumerFactory`. The bus keeps its private provider for transport and pipeline services; the consumer factory can ignore that provider and resolve through the application container instead:

```java
var applicationContext = createApplicationContext();

MessageBus bus = MessageBus.factory.create(RabbitMqFactoryConfigurator.class, cfg -> {
    cfg.host("localhost");
    cfg.setConsumerFactory((busProvider, consumerType) ->
        new ApplicationConsumerFactory(applicationContext));
    cfg.receiveEndpoint("submit-order", endpoint ->
        endpoint.consumer(SubmitOrder.class, SubmitOrderConsumer.class));
});
```

`ApplicationConsumerFactory` implements `ConsumerFactory.send`, resolves the supplied consumer type from a native application scope, and passes a `ConsumerConsumeContext` to the supplied continuation. The scope must remain open until the returned `CompletableFuture` completes. This preserves the application container's construction and disposal rules without registering application consumers in the bus provider. RabbitMQ and Azure Service Bus provide the same Java factory integration.

The explicit endpoint-handler form remains the smallest integration when an application already has a singleton or framework-managed proxy:

```java
cfg.receiveEndpoint("submit-order", endpoint ->
    endpoint.handler(SubmitOrder.class, submitOrderConsumer::consume));
```

### Bound endpoint concurrency independently of prefetch

Prefetch controls how many unsettled deliveries the broker may send. The concurrent message limit controls how many application handlers an endpoint may run at once. Configure both when tuning a production endpoint:

```csharp
cfg.ReceiveEndpoint("submit-order", endpoint =>
{
    endpoint.PrefetchCount(32);
    endpoint.ConcurrentMessageLimit(8);
    endpoint.Consumer<SubmitOrderConsumer, SubmitOrder>();
});
```

```java
cfg.receiveEndpoint("submit-order", endpoint -> {
    endpoint.prefetchCount(32);
    endpoint.concurrentMessageLimit(8);
    endpoint.consumer(SubmitOrder.class, SubmitOrderConsumer.class);
});
```

The default concurrent message limit is one. RabbitMQ holds deliveries waiting for a permit unsettled; Azure Service Bus maps the limit to the processor's native concurrent-call setting.

### Bound graceful shutdown

Use the timed stop API when a host must not wait indefinitely for an application handler:

```csharp
await bus.StopAsync(TimeSpan.FromSeconds(30), appStopping);
```

```java
bus.stop(Duration.ofSeconds(30));
```

Both clients throw `BusStopTimeoutException` when the deadline expires. RabbitMQ cancels intake and aborts the receive channel, leaving unsettled deliveries eligible for redelivery. Azure stops its processor and initiates client teardown so active message locks are not completed as successful work. Applications should log this outcome distinctly from a graceful drain and keep handlers idempotent because forced shutdown is an at-least-once boundary.

You can also decorate the factory with additional services or a logger factory before creating the bus:

```csharp
var bus = MessageBus.Factory
    .WithLoggerFactory(LoggerFactory.Create(b => b.AddConsole()))
    .ConfigureServices(s => s.AddSingleton(new MyDependency()))
    .Create<RabbitMqFactoryConfigurator>(cfg => cfg.Host("localhost"));
```

```java
MessageBus bus = MessageBus.factory
    .withLoggerFactory(LoggerFactoryBuilder.create(b -> b.addConsole()))
    .configureServices(s -> s.addSingleton(MyDependency.class, MyDependency::new))
    .create(RabbitMqFactoryConfigurator.class, cfg -> cfg.host("localhost"));
```

#### Java

Java provides two practical starting points. A new MyServiceBus-first application will commonly use the established decorator style below and let MyServiceBus structure its registered service graph. An existing Java application can use the factory examples above to connect messaging to its current container. The decorator style is an optional, .NET-shaped application-structure proposal rather than a prerequisite for integration:

```java
ServiceCollection services = ServiceCollection.create();

services.from(MessageBusServices.class)
        .addServiceBus(cfg -> {
            cfg.addConsumer(SubmitOrderConsumer.class);
            cfg.using(RabbitMqFactoryConfigurator.class, (context, rbCfg) -> rbCfg.configureEndpoints(context));
        });

ServiceProvider serviceProvider = services.buildServiceProvider();
MessageBus bus = serviceProvider.getService(MessageBus.class);
bus.start();
```

`addServiceBus` activates consumers using `ScopeConsumerFactory`, so they can resolve dependencies from the `ServiceProvider`.

Java has no single standard dependency injection container. The MyServiceBus service collection is the stable programming model: it can be materialized by the included provider or by another framework through an adapter. Existing applications may alternatively use the bus factory with ordinary Java lambdas and method references when they do not want to adopt the collection model.

Java consumer methods use `@MessageConsumer` because `Consumer<TMessage>` already names the interface-consumer contract. The method can bind its message, `ConsumeContext<T>`, `CancellationToken`, and normal scoped services. Reflection registration inspects only the classes explicitly supplied; there is no implicit classpath scan or Java scan predicate.

```java
public final class OrderConsumers {
    @MessageConsumer("orders")
    public static CompletionStage<Void> receiveOrder(
            Order order,
            ConsumeContext<Order> context,
            OrderRepository orders,
            CancellationToken cancellationToken) {
        return orders.receive(order, cancellationToken);
    }
}
```

Java request handlers can return `CompletableFuture<TResponse>` or `CompletionStage<TResponse>`. The generated and reflection paths both send the completed value through `ConsumeContext.respond(...)`. Add a `ConsumeContext<TMessage>` parameter only when the handler needs headers or other receive metadata:

```java
public final class OrderConsumers {
    @MessageConsumer("submit-order")
    public static CompletionStage<SubmitOrderResponse> submitOrder(
            SubmitOrder order,
            OrderService orders) {
        return orders.submit(order);
    }
}
```

Use `cfg.addConsumerMethods(OrderConsumers.class)` for reflection discovery, or add `myservicebus-processor` to the build's `annotationProcessor` configuration and register `GeneratedConsumerCatalog.INSTANCE`. The processor is JSR 269 tooling and does not lock the application to Spring, Quarkus, Micronaut, or another framework.

For bounded reflection discovery across both Java `Consumer<T>` implementations
and annotated consumer methods, pass the finite candidate set to
`cfg.addConsumers(OrderConsumer.class, OrderFunctions.class)`. The predicate
overload provides the same filtering concept as .NET `AddConsumers(...)`
without introducing implicit JVM classpath scanning.

#### Kotlin

Kotlin uses native projection types and extension functions over the same service collection and
runtime rather than emulating extension methods with a decorator call:

```kotlin
val services = ServiceCollection.create()

services.addServiceBus {
    consumer<SubmitOrderConsumer>()
    transport<RabbitMqFactoryConfigurator> { context ->
        host("localhost")
        configureEndpoints(context)
    }
}

val provider = services.buildServiceProvider()
val bus = provider.getRequiredService<MessageBus>()
bus.start()
```

Kotlin consumers can suspend directly while retaining the shared scoped
consumer pipeline and delivery semantics:

```kotlin
class SubmitOrderConsumer : Consumer<SubmitOrder> {
    override suspend fun consume(context: ConsumeContext<SubmitOrder>) {
        context.publish(OrderSubmitted(context.message.orderId))
    }
}

runBlocking {
    bus.publish(SubmitOrder(UUID.randomUUID()))
}
```

MyServiceBus waits for the coroutine before acknowledging delivery. Failures
continue through retry and fault handling, while cancellation flows in both
directions between Kotlin coroutines and the JVM runtime. Kotlin owns this
`Consumer` and `ConsumeContext` surface, so its suspending methods keep familiar
messaging names without colliding with Java future-returning members. The same
projection owns `MessageBus`, `Mediator`, and scoped publish/send endpoint
contracts, so ordinary Kotlin application code uses `publish`, `send`, and
`request` throughout.

The Ktor sample exercises that projection as a server integration rather than
as an isolated language demo. Its generic application plugin builds and owns
the shared service provider from concise `services` and `bus` blocks, then
starts and drains the bus with Ktor's lifecycle using Kotlin `Duration`, exposes
readiness to health routes, and provides scoped services to suspending routes.
Routes get direct suspending `publish`, `send`, and `request` operations, with
an explicit scoped block only for less common services. A broker-backed test
verifies publish, directed send, request/response, and consumer completion
through RabbitMQ. The adapter remains in the sample until this framework-facing
shape is mature enough to publish.

#### Azure Service Bus preview

The verified-preview Azure Service Bus adapters deliberately keep the same entry
shape as the RabbitMQ adapters. In C#, install
`Sundstrom.MyServiceBus.AzureServiceBus` and use the MassTransit-familiar
transport configuration:

```csharp
builder.Services.AddServiceBus(x =>
{
    x.AddConsumer<SubmitOrderConsumer>();
    x.UsingAzureServiceBus((context, cfg) =>
    {
        cfg.Host(builder.Configuration.GetConnectionString("ServiceBus")!);
        cfg.ConfigureEndpoints(context);
    });
});
```

The corresponding Java module is
`io.github.marinasundstrom.myservicebus:myservicebus-azure-service-bus`:

```java
services.from(MessageBusServices.class)
        .addServiceBus(cfg -> {
            cfg.addConsumer(SubmitOrderConsumer.class);
            cfg.using(AzureServiceBusFactoryConfigurator.class, (context, asb) -> {
                asb.host(serviceBusConnectionString);
                asb.configureEndpoints(context);
            });
        });
```

Cloud namespaces use `Create` topology mode by default. For the checked-in
emulator or infrastructure-managed entities, call
`UsePreProvisionedTopology()` in C# or `usePreProvisionedTopology()` in Java.
Request clients use unique native auto-delete queues in the default `Create`
mode. A pre-provisioned environment must map generated logical response names to
an infrastructure-owned queue using `SetTemporaryEndpointNameFormatter` in C#
or `setTemporaryEndpointNameFormatter` in Java. The checked-in emulator fixture
maps them to `msb-response` and therefore runs request scenarios sequentially.
See the [Azure Service Bus transport profile](azure-service-bus-transport.md)
for the exact capability and conformance status.

#### Amazon SQS/SNS experimental transport

Install `Sundstrom.MyServiceBus.AmazonSqs` or
`io.github.marinasundstrom.myservicebus:myservicebus-amazon-sqs`. The adapters
use SQS queues for endpoints and SNS topics with raw SQS subscriptions for
publication:

```csharp
x.UsingAmazonSqs((context, cfg) =>
{
    cfg.Host("eu-north-1");
    cfg.SetScope("orders-prod-");
    cfg.ConfigureEndpoints(context);
});
```

```java
cfg.using(AmazonSqsFactoryConfigurator.class, (context, aws) -> {
    aws.host("eu-north-1");
    aws.setScope("orders-prod-");
    aws.configureEndpoints(context);
});
```

The normal AWS SDK credential chains are used for cloud hosts. Use
`LocalstackHost()` or `localstackHost()` with the checked-in emulator fixture.
Create mode provisions queues, topics, subscriptions, and queue policies;
pre-provisioned mode resolves existing entities without mutating topology.
Only standard queues are supported in this slice. See the
[Amazon SQS/SNS transport profile](amazon-sqs-transport.md) for addressing,
IAM, settlement, emulator, and compatibility details.

---

### Publishing

Publish raises an event 🎉 to all interested consumers. It is fan-out by message type and does not target a specific queue. Use it for domain events or notifications. Multiple queues can listen to the same exchange or topic to receive the event. See [Adding Headers](#adding-headers) to attach tracing or other metadata.

Publication is polymorphic in both clients. Publishing a concrete class reaches consumers of that class, its implemented message interfaces, and its non-root base classes. Each registered consumer runs at most once for a delivery even if more than one of its contracts is assignable from the message.

`IMessageBus` is a singleton and implements `IPublishEndpoint`, so you can publish directly from the bus as shown. In scoped code paths (such as an ASP.NET request or inside a consumer), prefer resolving `IPublishEndpoint` from the scope so headers and cancellation tokens flow automatically.

#### C#

```csharp
IMessageBus bus = serviceProvider.GetRequiredService<IMessageBus>();
// 🚀 publish event
await bus.Publish(new SubmitOrder { OrderId = Guid.NewGuid() });
```

#### Java

```java
MessageBus bus = serviceProvider.getService(MessageBus.class);
bus.publish(new SubmitOrder(UUID.randomUUID())); // 🚀 publish event
```

---

### Sending

Send delivers a command to a specific endpoint/queue, where exactly one consumer processes it. Use this for directed, point-to-point operations instead of broadcasting.

Sending and request/response operations rely on scoped abstractions. Resolve `ISendEndpointProvider` and `IRequestClient<T>` from a service scope rather than using the bus directly so contextual information like headers and cancellation tokens is propagated, in line with MassTransit.

To target a specific queue, obtain a send endpoint for its URI and ensure a consumer is wired to that queue.

#### C#

```csharp
// register the consumer and its endpoint
builder.Services.AddServiceBus(x =>
{
    x.AddConsumer<SubmitOrderConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.ReceiveEndpoint("submit-order", e =>
        {
            e.ConfigureConsumer<SubmitOrderConsumer>(context);
        });
    });
});

// resolve a send endpoint for the queue
ISendEndpointProvider provider = serviceProvider.GetRequiredService<ISendEndpointProvider>();
ISendEndpoint endpoint = await provider.GetSendEndpoint(new Uri("queue:submit-order"));
await endpoint.Send(new SubmitOrder { OrderId = Guid.NewGuid() });
```

#### Java

```java
// register the consumer and its endpoint
ServiceCollection services = ServiceCollection.create();

services.from(MessageBusServices.class)
        .addServiceBus(cfg -> {
            cfg.addConsumer(SubmitOrderConsumer.class);
            cfg.using(RabbitMqFactoryConfigurator.class, (context, rbCfg) -> rbCfg.receiveEndpoint("submit-order",
                    e -> e.configureConsumer(context, SubmitOrderConsumer.class)));
        });

ServiceProvider serviceProvider = services.buildServiceProvider();

// resolve a send endpoint for the queue
SendEndpointProvider provider = serviceProvider.getService(SendEndpointProvider.class);
SendEndpoint endpoint = provider.getSendEndpoint("rabbitmq://localhost/submit-order");
endpoint.send(new SubmitOrder(UUID.randomUUID())).join();
```

| Target | URI format | Example | Notes |
|--------|------------|---------|-------|
| Queue (logical) | `queue:<name>` | `queue:submit-order` | Transport shortcut that resolves against the configured transport |
| Exchange (logical) | `exchange:<name>` | `exchange:orders` | Transport shortcut for publishing to an exchange |
| Queue (RabbitMQ) | `rabbitmq://<host>/<queue>` | `rabbitmq://localhost/submit-order` | Sends to a queue via the default exchange |
| Exchange (RabbitMQ) | `rabbitmq://<host>/exchange/<name>` | `rabbitmq://localhost/exchange/orders` | Publishes to the specified exchange; append `?durable=false&autodelete=true` to control exchange properties |

---

### Consuming Messages

Define consumers to handle messages. The consume context provides the message, headers, and helpers to publish, send, or respond. Completing successfully acknowledges the message ✅; throwing triggers retries and eventual failure ❌.

Consumers can bind to the same topic or exchange to subscribe to notifications or events. Multiple replicas of a service may bind to the same queue; the first instance to dequeue a message processes it, supporting scaling and resilience.

Multiple consumer types can handle the same message. Each matched consumer is an independent delivery: MyServiceBus invokes all of them and waits for all deliveries to settle. If any consumer fails, the overall dispatch fails, but that failure does not prevent the other matched consumers from being invoked. No registration, start, or completion order is guaranteed between independent consumers. Filters inside one consumer pipeline still follow their configured order. Consumers can also bind to different queues for the same message type, such as processing an `_error` queue alongside the primary endpoint.

#### C#

```csharp
class SubmitOrderConsumer : IConsumer<SubmitOrder>
{
    public async Task Consume(ConsumeContext<SubmitOrder> context)
    {
        await context.Publish(new OrderSubmitted(context.Message.OrderId));
    }
}
```

The generator automates ordinary typed registrations. The equivalent calls can also be maintained by hand:

```csharp
x.AddConsumer<SubmitOrderConsumer, SubmitOrder>();
```

#### Java

```java
class SubmitOrderConsumer implements Consumer<SubmitOrder> {
    @Override
    public CompletableFuture<Void> consume(ConsumeContext<SubmitOrder> context) {
        return context.publish(new OrderSubmitted(context.getMessage().getOrderId()));
    }
}
```

---

### Retries

Transient issues like network hiccups or temporary I/O errors may succeed on a subsequent attempt. MyServiceBus lets you opt into retry policies using filters, similar to MassTransit. Configure a consumer with `UseMessageRetry` in C# or `useMessageRetry` in Java to automatically re-invoke it before faulting. After the retry limit is reached, the message is faulted; see [Faults](#faults) for details.

---

## Error Handling

MyServiceBus separates consumer failures into **faults** and **errors**.
This distinction is intentional and mirrors MassTransit semantics.

* **Faults** are *messages* that describe a failure.
* **Errors** are *dead-lettered originals* that require manual intervention.

You may subscribe to **both** fault and error queues, but they serve very different purposes and must be handled differently.

### Faults

A **fault** is published when a consumer throws an unhandled exception and all configured retry policies are exhausted.

When this happens, MyServiceBus publishes a `Fault<T>` message containing:

* The original message payload
* Details of the exception(s) that occurred
* Metadata for diagnostics, correlation, and compensation

If no explicit fault address is provided, the fault is published to a queue named:

```
<queue>_fault
```

Fault messages are **first-class messages**. They are meant to be consumed, observed, logged, or used to trigger compensating actions.

This is the same mechanism used by request/response clients: if a request results in a fault, the client receives a `Fault<T>` response instead of a successful reply.

#### Consuming fault messages

Bind a consumer to the fault queue to inspect or react to failures:

##### C#

```csharp
cfg.ReceiveEndpoint("submit-order_fault", e =>
{
    e.Handler<Fault<SubmitOrder>>(context =>
    {
        var original = context.Message.Message;
        var exceptions = context.Message.Exceptions;

        // log, notify, or trigger compensation
        return Task.CompletedTask;
    });
});
```

##### Java

```java
cfg.receiveEndpoint("submit-order_fault", e ->
    e.handler(Fault.class, ctx -> {
        Object original = ctx.getMessage().getMessage();
        return CompletableFuture.completedFuture(null);
    })
);
```

Fault consumers **must not** re-publish the original message blindly. Faults describe a failure; they do not imply the message is safe to retry.

### Errors

An **error** represents a message that could not be processed successfully *even after* all retry and redelivery policies were exhausted.

In this case, the **original message** is moved to an error queue named:

```
<queue>_error
```

This behavior mirrors MassTransit.

Messages may also land in the error queue if deserialization or middleware fails before the consumer runs.

> **Important**
> Do **not** re-publish messages from an error queue.
>
> Error messages retain failure headers and routing metadata. Republishing them can cause loops, immediate re-faulting, or duplicate deliveries.

Inspect and process the error queue with a dedicated consumer or tool, then send the message back to the original queue once the issue is resolved.

---

### Request/Response

Use request/response for RPC-style interactions over the bus. A consumer responds to a request, and the client correlates replies, propagates headers, and manages timeouts.

Request clients apply a default 30-second deadline. Configure `RequestTimeout.After(...)` when creating a client to use another deadline, or `RequestTimeout.None` to wait without a deadline. An elapsed deadline completes with a timeout error; caller cancellation remains cancellation. In Java, cancelling the supplied token cancels the returned `CompletableFuture` and allows transport-specific temporary request resources to be released.

#### C#

```csharp
class CheckOrderStatusConsumer : IConsumer<CheckOrderStatus>
{
    public async Task Consume(ConsumeContext<CheckOrderStatus> context)
    {
        await context.RespondAsync(new OrderStatus(context.Message.OrderId, "Pending"));
    }
}

var client = serviceProvider.GetRequiredService<IRequestClient<CheckOrderStatus>>();
Response<OrderStatus> response = await client.GetResponseAsync<OrderStatus>(new CheckOrderStatus { OrderId = Guid.NewGuid() });
Console.WriteLine(response.Message.Status);
```

#### Java

```java
class CheckOrderStatusConsumer implements Consumer<CheckOrderStatus> {
    @Override
    public CompletableFuture<Void> consume(ConsumeContext<CheckOrderStatus> context) {
        return context.respond(new OrderStatus(context.getMessage().getOrderId(), "Pending"));
    }
}

RequestClientFactory factory = serviceProvider.getService(RequestClientFactory.class);
RequestClient<CheckOrderStatus> client = factory.create(CheckOrderStatus.class);
OrderStatus response = client.getResponse(new CheckOrderStatus(UUID.randomUUID()), OrderStatus.class).join();
System.out.println(response.getStatus());
```

#### Kotlin

```kotlin
class CheckOrderStatusHandler : Handler<CheckOrderStatus, OrderStatus> {
    override suspend fun handle(context: ConsumeContext<CheckOrderStatus>): OrderStatus =
        OrderStatus(context.message.orderId, "Pending")
}

val mediator = services.createMediator {
    handler<CheckOrderStatusHandler>()
}

val response: OrderStatus = mediator.request(CheckOrderStatus(UUID.randomUUID()))
println(response.status)
```

`Handler` is a Kotlin-owned contract. Its normalized definition and invocation
adapter enter the shared scoped JVM pipeline, deliver
the returned value through the request's response address, and preserves its
correlation metadata.

The C# client provides the analogous `IRequestClientFactory` for creating `IRequestClient<T>` instances when you need to specify a destination address or default timeout. Kotlin can use the JVM `RequestClientFactory` and call the suspending `client.request(...)` projection for broker-backed requests.

If the consumer faults while the client waits for `OrderStatus`, the request completes with `RequestFaultException`. A client can also declare a second business response, such as `OrderNotFound`.

#### Handling Multiple Response Types

Clients can await more than one possible business response. Each language projection preserves which declared case arrived, even when the response types overlap.

##### C#

```csharp
var client = serviceProvider.GetRequiredService<IRequestClient<CheckOrderStatus>>();
Response<OrderStatus, OrderNotFound> response =
    await client.GetResponseAsync<OrderStatus, OrderNotFound>(new CheckOrderStatus { OrderId = Guid.NewGuid() });

if (response.Is(out Response<OrderStatus> status))
    Console.WriteLine(status.Message.Status);
else if (response.Is(out Response<OrderNotFound> notFound))
    Console.WriteLine(notFound.Message.OrderId);
```

##### Java

```java
RequestClientFactory factory = serviceProvider.getService(RequestClientFactory.class);
RequestClient<CheckOrderStatus> client = factory.create(CheckOrderStatus.class);
Response2<OrderStatus, OrderNotFound> response =
    client.getResponse(new CheckOrderStatus(UUID.randomUUID()),
        OrderStatus.class, OrderNotFound.class).join();

String description = response.match(
    status -> "Status: " + status.getStatus(),
    notFound -> "Not found: " + notFound.getOrderId());
System.out.println(description);
```

##### Kotlin

```kotlin
val factory = scopedProvider.getRequiredService<RequestClientFactory>()
val client = factory.create<CheckOrderStatus>()
val response: RequestResult<OrderStatus, OrderNotFound> =
    client.requestOneOf(CheckOrderStatus(UUID.randomUUID()))

when (response) {
    is RequestResult.First -> println("Status: ${response.message.status}")
    is RequestResult.Second -> println("Not found: ${response.message.orderId}")
}
```

---

### Anonymous Messages

MassTransit lets you pass anonymous objects that are mapped to message interfaces. MyServiceBus mirrors this behavior for send, publish, and respond in both languages.

#### C#

```csharp
await bus.Publish<IOrder>(new { Id = 42 });
await endpoint.Send<IOrder>(new { Id = 42 });
await context.RespondAsync<IOrder>(new { Id = 42 });
```

#### Java

```java
bus.publish(Order.class, Map.of("id", 42));
endpoint.send(Order.class, Map.of("id", 42));
context.respond(Order.class, Map.of("id", 42));
```

Anonymous payloads must include properties that match the message interface; any missing members are defaulted.

---

### Adding Headers

Headers let you attach metadata such as tracing information or correlation identifiers. Set them using the send, publish, or request context.

#### C#

```csharp
IMessageBus bus = serviceProvider.GetRequiredService<IMessageBus>();
await bus.Publish(new SubmitOrder { OrderId = Guid.NewGuid() }, ctx => ctx.Headers["trace-id"] = Guid.NewGuid());

IRequestClient<CheckOrderStatus> client = serviceProvider.GetRequiredService<IRequestClient<CheckOrderStatus>>();
Response<OrderStatus> response = await client.GetResponseAsync<OrderStatus>(
    new CheckOrderStatus { OrderId = Guid.NewGuid() },
    ctx => ctx.Headers["trace-id"] = Guid.NewGuid());
```

#### Java

```java
MessageBus bus = serviceProvider.getService(MessageBus.class);
bus.publish(new SubmitOrder(UUID.randomUUID()), ctx -> ctx.getHeaders().put("trace-id", UUID.randomUUID()));

RequestClientFactory factory = serviceProvider.getService(RequestClientFactory.class);
RequestClient<CheckOrderStatus> client = factory.create(CheckOrderStatus.class);
OrderStatus response = client.getResponse(
    new CheckOrderStatus(UUID.randomUUID()),
    OrderStatus.class,
    ctx -> ctx.getHeaders().put("trace-id", UUID.randomUUID())).join();
```

---

### Mediator (In-Memory Transport)

Run the same messaging model entirely in-process without a broker. Ideal for tests, local tools, or lightweight modules.

#### C#

```csharp
builder.Services.AddServiceBus(x =>
{
    x.AddConsumer<SubmitOrderConsumer>();
    x.UsingMediator();
});
```

To use compatibility handler interfaces that provide a MassTransit-style `Handle` method, derive from the `Handler<T>` base class (or implement `IHandler<T>`/`IHandler<T,TResult>`):

```csharp
public class SubmitOrderHandler : Handler<SubmitOrder>
{
    public override Task Handle(SubmitOrder message, CancellationToken cancellationToken = default)
        => Console.Out.WriteLineAsync($"Processing {message.OrderId}");
}

builder.Services.AddServiceBus(x =>
{
    x.AddHandler<SubmitOrderHandler>();
    x.UsingMediator();
});

var mediator = serviceProvider.GetRequiredService<IMediator>();
await mediator.Send(new SubmitOrder(Guid.NewGuid()));
```

#### Java

```java
public final class SubmitOrderHandler extends HandlerBase<SubmitOrder> {
    @Override
    public CompletableFuture<Void> handle(
            SubmitOrder message,
            CancellationToken cancellationToken) {
        return submit(message, cancellationToken);
    }
}

ServiceCollection services = ServiceCollection.create();
MediatorBus bus = MediatorBus.configure(services, cfg -> {
    cfg.addHandler(SubmitOrderHandler.class, SubmitOrder.class);
});
Mediator mediator = bus;

mediator.send(new SubmitOrder(UUID.randomUUID())).join();
mediator.publish(new OrderSubmitted(UUID.randomUUID())).join();
bus.sendTo("queue:submit-order", new SubmitOrder(UUID.randomUUID())).join();
```

Java handlers implement `Handler<T>` directly or derive from `HandlerBase<T>`. Response-bearing handlers implement `HandlerWithResult<TMessage, TResult>`. All of these interfaces adapt to the ordinary consumer pipeline, so filters, scopes, retries, generated catalogs, and broker-backed reuse remain available.

Mediator `Send` selects exactly one compatible handler and rejects missing or ambiguous registrations. `Publish` invokes every compatible handler. A C# request implementing `IRequest<TResponse>` supports `TResponse result = await mediator.Send(request)`. Java provides the equivalent with `Request<TResponse>` and its runtime `responseType()` token. Explicit `Send<TRequest,TResponse>` and `send(message, ResponseType.class)` overloads remain available for existing contracts. Directed bus delivery is intentionally separate: use a C# send endpoint or Java `sendTo(...)` when the destination is part of the operation.

Handlers, consumers, and consumer methods all use the same topology and consume pipeline. A handler can run behind a normal broker transport, while an ordinary consumer or a reflected/generated consumer method can satisfy mediator `Send` or `Publish`. `AddHandler` communicates mediator intent but remains an alias over consumer registration.

Application code can depend on the smaller C# `IMediator` or Java `Mediator` contract. Destination-aware operations remain on `IMessageBus` and the concrete Java `MediatorBus`, keeping bus infrastructure out of command/query-facing components.

C# contracts may use the optional mediator-only `IRequest`, `IRequest<TResponse>`, and `INotification` intent markers. Java provides the idiomatic counterparts `Command`, `Request<TResponse>`, and `Notification`. These markers do not alter broker, topology, serialization, or consumer behavior, and unmarked contracts remain supported.

The Java in-memory test harness also implements `PublishEndpoint`, so tests can use `publish` for fan-out semantics and `getSendEndpoint(...).send(...)` for directed-send semantics without treating the two operations as interchangeable.

The mediator dispatches messages in-memory, making it useful for tests, local tools, modular-monolith boundaries, and interactions that are intentionally confined to the current process. It reuses the consumer model and pipelines, but it does not provide broker durability or independent delivery.

The standalone mediator is ready for local dispatch immediately after construction. Hosted buses and the in-memory test harness are intentionally different: they are created stopped, require `Start`/`start` before publish or send operations, and reject those operations after `Stop`/`stop`. Repeated start and stop calls are safe, a stopped bus can be restarted, and a failed start returns the bus to the stopped state after rolling back transports that were already started.

When an application also has a broker-backed bus, publish events that represent externally observable facts through that bus. Avoid publishing the same event through both the mediator and the bus as interchangeable paths: they have different retry, durability, observability, and failure semantics. Use both only when the local and distributed interactions are deliberately different.

---

## Advanced

### Declaring choreography intent (preview)

The first choreography API builds a portable, payload-free description of reactions owned by one application. It is the current low-level descriptor and registration surface, not a commitment that every future C#, Java, or Raven authoring DSL must reproduce this builder syntax. Registering the fragment makes it part of the normalized topology and inspection metadata exported to monitoring. It does not register consumers, execute reactions, add message headers, or create a coordinator.

#### C#

```csharp
builder.Services.AddServiceBus(configurator =>
{
    configurator.AddChoreography(
        "order-fulfillment",
        definitionVersion: "1",
        owner: "orders",
        workflow => workflow
            .Step<OrderSubmitted>("reserve-inventory", step => step
                .OwnedBy<SubmitOrderConsumer>()
                .Sends<ReserveInventory>("queue:reserve-inventory", output => output
                    .Exactly(1)
                    .Within(TimeSpan.FromSeconds(5))))
            .Step<OrderCompleted>("complete-order", step => step
                .Terminates()));
    // Register the consumers and transport normally.
});
```

#### Java

```java
services.from(MessageBusServices.class).addServiceBus(configurator -> {
    configurator.addChoreography(
        "order-fulfillment",
        "1",
        "orders",
        workflow -> workflow
            .step("reserve-inventory", OrderSubmitted.class, step -> step
                .ownedBy(SubmitOrderConsumer.class)
                .sends(ReserveInventory.class, "queue:reserve-inventory", output -> output
                    .exactly(1)
                    .within(Duration.ofSeconds(5))))
            .step("complete-order", OrderCompleted.class, step -> step
                .terminates()));
    // Register the consumers and transport normally.
});
```

The fluent registration overload is convenience over `ChoreographyBuilder`; it produces and registers the same normalized `ChoreographyFragment`. Applications may instead pass an existing builder, or pass a prebuilt fragment from generated code, a fixture, reusable configuration, or another tool. Use `sends`, `publishes`, `responds`, `schedules`, or `terminates` to describe an outcome. An outcome is expected by default and may instead be informational or optional. Count and time expectations are diagnostic intent, not delivery guarantees or executable business predicates. Explicit message-URN overloads are available when cross-language contracts do not derive the same portable identity from their local type names. Registration rejects an unsupported schema, an invalid fragment, or two fragments with the same choreography and owner identity.

When runtime monitoring is enabled, `GET /api/monitoring/v1/choreographies` merges the fragments reported by participating applications. Identical declarations from replicas collapse into one fragment view with reporting and online instance counts. The query supplies version-scoped `declared_contract` connections from each output to steps consuming the same contract, and the Dashboard's **Workflows** page renders those relationships by application. `GET /api/monitoring/v1/choreographies/runtime?windowSeconds=300` separately overlays exact consumed-message-to-send or consumed-message-to-publish counts for the selected window. Contract continuity is not proof that a route exists or a message was delivered, and no exact evidence is not a failure. Definition-version, owner, and step-ownership disagreement remains visible as configuration evidence; neither query executes the choreography or claims authoritative workflow state.

The repository's mixed Aspire sample declares progressively richer views: `sample-local-order-observation` is one C# terminal reaction, `sample-order-submission` combines C# and Java declarations, `sample-parallel-order-checks` is a deterministic three-step C# fan-out, and `sample-fulfillment-handoff` follows a linear C# → Java → C# chain. Start the parallel sample with `POST /workflows/parallel-checks` and the handoff with `POST /workflows/fulfillment` on the C# app. `POST /workflows/orchestration` starts the separate `sample-order-orchestration` saga: a C# coordinator sends inventory work to Java, advances after Java publishes its result, sends payment work to a C# participant, and publishes completion before deleting its finalized instance. Under Aspire, the coordinator persists each intermediate state in PostgreSQL and captures outgoing work in the same transaction; the response identifies the selected repository. Standalone TestApp execution falls back explicitly to the volatile repository when no `outbox` connection string is configured. Every choreography declaration matches real consumers and emitted messages; the orchestration sample instead has one explicit process owner. The RabbitMQ acceptance suite additionally reverses ownership—Java coordinates C# work—while MassTransit starts and observes both variants. In the monitoring Dashboard, **Workflows → Workflow runs** queries retained runs by type, status, or identity and opens a direct, failure-aware diagram and detail URL. Exactly connected deliveries are assembled into one run; the list and detail identify linear, branching, and converging observed shapes, and the graph labels root fan-out, internal forks, and convergence without claiming business-level join semantics. Each step's **Declared output comparison** shows exact observed sends, publications, or a terminal outcome against declared count and timing intent. Expected absence is only reported after 15 seconds of inactivity with complete monitoring coverage; otherwise it remains awaiting or inconclusive. Findings are operational evidence, not an authoritative business-workflow failure. PostgreSQL-backed monitoring preserves those projections across collector restarts for the configured retention period and removes partial projections superseded by a later exact connection. **Declared workflows** is a shared catalog; each choreography and saga opens on its own definition page. Saga runs open a separate current-state and committed-transition view, while `Live activity`, `terminal observed`, and `no recent activity` remain choreography evidence labels rather than authoritative lifecycle states. Use the Dashboard's **Density** selector to retain the default comfortable layout or show a compact application-wide view.

The opt-in RabbitMQ interoperability suite also verifies the workflow boundary with real peers: MassTransit publishes a workflow-start event, a C# MyServiceBus saga sends correlated work to a Java MyServiceBus participant, Java publishes the result, and the saga publishes completion back to a MassTransit consumer. This proves interoperability at the service contracts and envelopes; it does not imply that local choreography declarations or saga persistence models are shared with MassTransit.

### Experimental saga state-machine registration

After defining a native state machine as described in [Saga Native DSL](development/saga-native-dsl.md), register it with the same bus configurator used for consumers.

#### C#

```csharp
services.AddServiceBus(configurator =>
{
    configurator.AddSagaStateMachine<OrderStateMachine, OrderState>();
});
```

Pass an existing `OrderStateMachine` instance when construction needs application configuration, or pass an endpoint name to override the default state-machine ID.

The overload accepting `ISagaRepository<OrderState>` selects an explicit provider. The capabilities-plus-factory overload instead resolves a repository inside each consumer scope, which is the appropriate boundary for transaction-scoped durable providers. A machine can call `RepositoryRequirements(...)` during construction to require durable storage, a concurrency mode, or a transactional outbox. Registration compares those requirements with the declared capabilities and throws `SagaRepositoryCapabilityException` before endpoint startup when they are incompatible. `InMemorySagaRepository<TSaga>` advertises identity correlation, single-process concurrency, volatile durability, a logical outbox boundary, and final-instance deletion. The PostgreSQL package adds `AddPostgreSqlSagaStateMachine(...)`: it advertises durable identity storage, pessimistic correlation-scoped concurrency, final deletion, and an atomic PostgreSQL outbox.

#### Java

```java
services.from(MessageBusServices.class).addServiceBus(configurator ->
    configurator.addSagaStateMachine(OrderStateMachine.class));
```

Java also accepts a state-machine supplier and endpoint override. Its four-argument registration overload accepts a `SagaRepository<OrderState>` provider; the capabilities-plus-factory form resolves one from the active `ServiceProvider`. `repositoryRequirements(...)` declares the same capability needs as C#. In both clients, registration binds every declared event contract to one endpoint and runs the machine through the ordinary consumer retry and fault pipeline. Saga activities use scoped send and publish providers: without an active outbox they retain consume-context behavior, while an active outbox captures them in the provider's transaction. `PostgreSqlSagas.addSagaStateMachine(...)` selects the same durable and transactional profile as the C# helper. The in-memory profile remains useful for development and samples; it does not provide restart durability or atomic broker intent.

---

### Configuration

Configure the bus by registering consumers, selecting a transport, connecting to the broker, customizing entity names, and auto-configuring endpoints with a name formatter. These examples use the fluent configuration pattern; similar options exist when using the factory pattern.

#### C#

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddServiceBus(x =>
{
    x.AddConsumer<SubmitOrderConsumer>();
    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });
        cfg.Message<SubmitOrder>(m =>
        {
            m.SetEntityName("submit-order-exchange");
            // or
            m.SetEntityNameFormatter(new KebabCaseEntityNameFormatter<SubmitOrder>());
        });
        cfg.ReceiveEndpoint("submit-order-queue", e =>
        {
            e.ConfigureConsumer<SubmitOrderConsumer>(context);
        });
        cfg.SetEndpointNameFormatter(KebabCaseEndpointNameFormatter.Instance);
        cfg.SetEntityNameFormatter(new KebabCaseEntityNameFormatter());
        cfg.ConfigureEndpoints(context); // auto-configure remaining consumers
    });
});
```

#### Java

```java
ServiceCollection services = ServiceCollection.create();

services.from(MessageBusServices.class)
        .addServiceBus(cfg -> {
            cfg.addConsumer(SubmitOrderConsumer.class);
            cfg.using(RabbitMqFactoryConfigurator.class, (context, rbCfg) -> {
                rbCfg.host("localhost");
                rbCfg.message(SubmitOrder.class, m -> {
                    m.setEntityName("submit-order-exchange");
                    // or
                    m.setEntityNameFormatter(new KebabCaseEntityNameFormatter<>());
                });
                rbCfg.receiveEndpoint("submit-order-queue", e -> {
                    e.configureConsumer(context, SubmitOrderConsumer.class);
                });
                rbCfg.setEndpointNameFormatter(KebabCaseEndpointNameFormatter.INSTANCE);
                rbCfg.setEntityNameFormatter(new KebabCaseEntityNameFormatter());
                rbCfg.configureEndpoints(context); // auto-configure remaining consumers
            });
        });

ServiceProvider provider = services.buildServiceProvider();
try (ServiceScope scope = provider.createScope()) {
    ServiceProvider sp = scope.getServiceProvider();
    MessageBus bus = sp.getService(MessageBus.class);
    bus.start().join();
}
```

Messages can also specify a fixed entity name:

```csharp
[EntityName("order-submitted")]
public record OrderSubmitted;
```

```java
@EntityName("order-submitted")
public record OrderSubmitted() { }
```

Built-in endpoint name formatters include `DefaultEndpointNameFormatter`, `KebabCaseEndpointNameFormatter`, and `SnakeCaseEndpointNameFormatter`. Like MassTransit, automatic endpoint names are derived from the consumer type rather than the message type, and the `Consumer`, `Saga`, and `Activity` suffixes are removed before casing is applied. The suffix rules remain independent of the experimental saga state-machine runtime and do not imply durable saga support.

### JSON interoperability profiles

Raw JSON and NServiceBus compatibility are intentionally separate. Select `RawJsonMessageSerializer` for a plain JSON body without peer-specific headers. Select `NServiceBusJsonMessageSerializer` only for the documented NServiceBus RabbitMQ boundary.

#### C#

```csharp
builder.Services.AddServiceBus(x =>
{
    x.AddSerializer(new NServiceBusJsonSerializerFactory(), isSerializer: true);
    x.UsingRabbitMq((context, rabbit) => rabbit.ConfigureEndpoints(context));
});
```

#### Java

```java
services.from(MessageBusServices.class)
        .addServiceBus(cfg -> {
            cfg.addSerializer(new NServiceBusJsonSerializerFactory(), true);
            cfg.using(RabbitMqFactoryConfigurator.class,
                    (context, rabbit) -> rabbit.configureEndpoints(context));
        });
```

The serializer supplies NServiceBus message identity, intent, time, conversation, correlation, and reply headers. Use `NServiceBusMessageType` on a contract when its C# and Java names must map to a shared NServiceBus identity. See [NServiceBus interoperability](nservicebus-interoperability.md) for the verified versions, conventional topology requirement, and current directed-send boundary.

Both clients register the same serializer-factory model without reflective activation. A factory creates the matching serializer and deserializer, and `AddSerializer`/`addSerializer` and `AddDeserializer`/`addDeserializer` independently select outbound and accepted inbound formats.

### Optional MassTransit BSON

The optional BSON artifacts use the same factory registration model and the MassTransit content type `application/vnd.masstransit+bson`.

#### C#

```csharp
using MyServiceBus.Serialization.Bson;

builder.Services.AddServiceBus(x =>
{
    var bson = new BsonSerializerFactory();
    x.AddSerializer(bson, isSerializer: true);
    x.AddDeserializer(bson, isDefault: false);
});
```

#### Java

```java
services.from(MessageBusServices.class)
        .addServiceBus(cfg -> {
            SerializerFactory bson =
                    new BsonSerializerFactory(applicationObjectMapper());
            cfg.addSerializer(bson, true);
            cfg.addDeserializer(bson, false);
        });
```

Registering only the deserializer accepts BSON without changing the default outbound JSON profile. BSON lives in `Sundstrom.MyServiceBus.Serialization.Bson` on .NET and `myservicebus-serialization-bson` on Java, so the default clients do not acquire BSON dependencies. The initial runtime claim covers managed .NET and the JVM.

### Queue Arguments

Customize RabbitMQ queues with broker-specific arguments.

#### C#

```csharp
cfg.ReceiveEndpoint("submit-order-queue", e =>
{
    e.SetQueueArgument("x-queue-type", "quorum");
    e.ConfigureConsumer<SubmitOrderConsumer>(context);
});
```

#### Java

```java
cfg.receiveEndpoint("submit-order-queue", e -> {
    e.setQueueArgument("x-queue-type", "quorum");
    e.configureConsumer(context, SubmitOrderConsumer.class);
});
```

---

### Dependency Injection

MyServiceBus registers common messaging abstractions in each client's dependency injection container so application code can depend on interfaces rather than concrete implementations.

> **Short version**
>
> The DI integration exists so message operations can be scoped and contextual:
> a consumer message handler, an HTTP request, or any unit of work can carry the same headers/tracing/cancellation through publish/send/respond without thread-local hacks.

#### C#

`AddServiceBus` wires up several services with the following scopes:

- `IMessageBus` – **singleton** that starts, stops, and routes messages.
- `IPublishEndpoint` – **scoped** facade for publishing events.
- `ISendEndpoint` – **scoped** handle to the default send queue. Use `ISendEndpointProvider` (also scoped) to resolve endpoints by URI.
- `IRequestClient<T>` – **scoped** helper for request/response exchanges.

In scoped handlers or web requests, depend on these interfaces instead of `IMessageBus` so that headers, cancellation tokens, and other context flow as expected. This matches MassTransit's guidance of using scoped endpoint providers rather than the bus for send or request interactions.

Consumers are registered as scoped dependencies and created per message.

```csharp
public class MyService
{
    private readonly IPublishEndpoint publishEndpoint;

    public MyService(IPublishEndpoint publishEndpoint)
    {
        this.publishEndpoint = publishEndpoint;
    }

    public async Task DoWork(MyEvent ev)
    {
        await publishEndpoint.Publish(ev);
    }
}
```

#### Java

`services.from(MessageBusServices.class).addServiceBus(cfg -> ...)` populates a `ServiceCollection` with analogous services:

- `MessageBus` – **singleton** providing `start`, `publish`, and transport management.
- `PublishEndpoint` – **scoped** facade for publishing events.
- `SendEndpoint` – **scoped** handle for sending to queues derived from message types.
- `SendEndpointProvider` – **scoped** for resolving endpoints by URI when needed.
- `RequestClientFactory` – **scoped** used to create transient `RequestClient<T>` instances for request/response.

In scoped handlers or web requests, depend on these interfaces instead of `MessageBus` so that headers and cancellation tokens flow as expected, mirroring MassTransit's guidance.

Consumers are registered as scoped services. Because Java's container cannot infer generic types, endpoints and request clients are typically obtained from providers or factories rather than injected directly. A `SendEndpoint` is registered directly for convenience and routes messages based on their type.

```java
public class MyService {
    private final PublishEndpoint publishEndpoint;

    public MyService(PublishEndpoint publishEndpoint) {
        this.publishEndpoint = publishEndpoint;
    }

    public CompletableFuture<Void> doWork(MyEvent event) {
        return publishEndpoint.publish(event);
    }
}
```

---

### Multiple buses

Most services register one bus and add all their receive endpoints to it. When one service needs two brokers, keep the ordinary bus registration and declare an empty marker interface for the additional bus. Register application dependencies once. Consumers on either bus can inject them, with scoped dependencies owned by the message scope.

For example, a RabbitMQ order consumer can look up a device using the service's repository and publish a command on MQTT. Here MQTT is registered first so its transport is available when RabbitMQ begins receiving with sequential startup.

```csharp
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddServiceBus<IMqttBus>(bus =>
{
    bus.AddConsumer<DeviceCommandConsumer>();
    bus.UsingMqtt(new Uri("mqtt://localhost:1883"));
});
builder.Services.AddServiceBus(bus =>
{
    bus.AddConsumer<DispatchDeviceCommand>();
    bus.UsingRabbitMq((context, rabbit) => rabbit.ConfigureEndpoints(context));
});

public interface IMqttBus : IMessageBus { }

public sealed class DispatchDeviceCommand(IOrderRepository orders, IMqttBus mqtt)
    : IConsumer<OrderAccepted>
{
    public async Task Consume(ConsumeContext<OrderAccepted> context)
    {
        var deviceId = await orders.GetDeviceId(context.Message.OrderId);
        await mqtt.Publish(new DeviceCommand(deviceId));
    }
}
```

The .NET host starts and stops the registered buses. Application code injects `IMessageBus` for the default bus and `IMqttBus` for MQTT. For NativeAOT, reference the `Sundstrom.MyServiceBus.Generators` analyzer in the application and make the empty marker interface accessible to generated code. The same `AddServiceBus<IMqttBus>` call then uses a compiled adapter. The ordinary JIT runtime can also create a proxy when the analyzer is absent.

For the reverse flow, an MQTT consumer can forward the received command itself. For example, with MQTT as the default bus, register `ForwardDeviceCommand` on MQTT and configure RabbitMQ with `AddServiceBus<IRabbitBus>(...)`. The injected bus selects the outbound transport. Obtain a send endpoint from it to address one queue:

```csharp
public interface IRabbitBus : IMessageBus { }

public sealed class ForwardDeviceCommand(IRabbitBus rabbit) : IConsumer<DeviceCommand>
{
    public async Task Consume(ConsumeContext<DeviceCommand> context)
    {
        var endpoint = await rabbit.GetSendEndpoint(new Uri("queue:device-commands"));
        await endpoint.Send(context.Message, cancellationToken: context.CancellationToken);
    }
}
```

To publish the same command to RabbitMQ subscribers by message type, use `await rabbit.Publish(context.Message, cancellationToken: context.CancellationToken)` in the consumer. Calling `context.Publish` uses the receiving MQTT bus.

In Java, declare the additional bus as an interface and pass its class token during registration. The application container constructs consumers and their dependencies. Each registration configures its own transport and endpoint bindings.

```java
public interface MqttBus extends MessageBus {}

public final class DispatchDeviceCommand implements Consumer<OrderAccepted> {
    private final OrderRepository orders;
    private final MqttBus mqtt;

    @Inject
    public DispatchDeviceCommand(OrderRepository orders, MqttBus mqtt) {
        this.orders = orders;
        this.mqtt = mqtt;
    }

    public CompletableFuture<Void> consume(ConsumeContext<OrderAccepted> context) {
        return orders.getDeviceId(context.getMessage().orderId())
                .thenCompose(id -> mqtt.publish(new DeviceCommand(id)));
    }
}
```

```java
var services = ServiceCollection.create();
services.addScoped(OrderRepository.class, SqlOrderRepository.class);
var registration = services.from(MessageBusServices.class);
registration.addServiceBus(MqttBus.class, bus -> {
    bus.addConsumer(DeviceCommandConsumer.class);
    bus.using(MqttFactoryConfigurator.class, (ctx, mqtt) ->
            mqtt.host(URI.create("mqtt://localhost:1883"), MqttConnectOptions::new));
});
registration.addServiceBus(bus -> {
    bus.addConsumer(DispatchDeviceCommand.class);
    bus.using(RabbitMqFactoryConfigurator.class,
            (ctx, rabbit) -> rabbit.configureEndpoints(ctx));
});

var application = services.buildServiceProvider();
try (var host = application.getRequiredService(MessageBusHost.class)) {
    host.start();
    runService(application);
}
```

For MQTT ingress and RabbitMQ egress in Java, inject the registered RabbitMQ bus into the MQTT consumer. Return `rabbit.publish(context.getMessage())` to publish by type, or `rabbit.getSendEndpoint("queue:device-commands").send(context.getMessage())` to send to one queue.

The Java host starts the buses in registration order and stops them in reverse order. A failed startup stops buses that already started. This follows the default-bus and marker-interface conventions in [MassTransit MultiBus](https://masstransit.io/documentation/configuration/multibus).

### Logging

Both clients rely on their platform's logging abstractions so bus activity can be observed using familiar tooling.

> **Why not a custom logger?**
>
> Logging is intentionally “bring your own” so MyServiceBus can integrate with whatever your service already uses (Microsoft.Extensions.Logging on .NET, SLF4J/logback/log4j/etc. on Java) without forcing a new logging model.

#### C#

Enable console logging with the extensions framework:

```csharp
var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddConsole();

builder.Services.AddServiceBus(x =>
{
    // bus configuration
});
```

#### Java

Register a logging provider using the `Logging` decorator:

```java
ServiceCollection services = ServiceCollection.create();

services.from(Logging.class)
        .addLogging(b -> b.addConsole());

services.from(MessageBusServices.class)
        .addServiceBus(cfg -> {
            // consumers and other options
            cfg.using(RabbitMqFactoryConfigurator.class, (context, rbCfg) -> rbCfg.host("localhost"));
        });

ServiceProvider provider = services.buildServiceProvider();
try (ServiceScope scope = provider.createScope()) {
    ServiceProvider sp = scope.getServiceProvider();
    MessageBus bus = sp.getService(MessageBus.class);
    bus.start().join();
}
```

---

### OpenTelemetry

MyServiceBus automatically creates spans for send and consume operations and propagates W3C `traceparent` headers. Any active span when publishing or sending is injected into the message headers, and consumers create child spans from those headers. This mirrors MassTransit's OpenTelemetry integration so traces flow across both C# and Java services.

That propagation preserves causality across asynchronous boundaries. If an HTTP request reaches one service, that service sends a command, its consumer publishes an event, and another service consumes the event, an OpenTelemetry backend can present the entire sequence as one distributed trace:

```text
HTTP request → Checkout.Api
  └─ send SubmitOrder
      └─ consume SubmitOrder → Order.Worker
          └─ publish OrderAccepted
              └─ consume OrderAccepted → Inventory.Worker
```

The runtime-monitoring dashboard complements this trace view rather than replacing it. Monitoring summarizes aggregate system behavior and current topology; OpenTelemetry explains the path and timing of an individual request or message chain. The monitoring collector does not ingest OpenTelemetry spans today, although monitoring observations retain trace identifiers that can support links to a separately configured trace backend later.

In the repository's Aspire stack, the Aspire dashboard telemetry trace view shows this end-to-end picture directly. An inbound HTTP request and the producer and consumer spans created as messages cross services appear in one trace, as long as each participating application exports the propagated context. Use the MyServiceBus monitoring dashboard for the aggregate runtime view and Aspire telemetry for an individual request-and-message path.

For C# apps, OpenTelemetry must subscribe to the `MyServiceBus` activity source. The shared Aspire `AddServiceDefaults()` setup in this repository now does that automatically. If you configure OpenTelemetry manually, include `AddSource("MyServiceBus")` in your tracing setup or the bus spans and propagated trace headers will be missing.

---

### Hooks and Runtime Monitoring

Hooks are general-purpose, read-only handlers for immutable bus lifecycle and message-operation events. They are not specific to the dashboard or collector. A hook may feed tests, diagnostics, an application-specific counter, or another addon. Hook exceptions are logged and isolated from messaging; implementations should still return quickly and must not perform remote I/O on the message-processing path.

#### C# custom hook

```csharp
public sealed class AuditCounterHook : IBusHook
{
    public void Handle(BusHookEvent busEvent)
    {
        // Copy the immutable event into your own bounded buffer or counter.
    }
}

builder.Services.AddServiceBus(cfg =>
{
    cfg.AddHook<AuditCounterHook>();
    cfg.UsingRabbitMq((context, rabbit) => rabbit.ConfigureEndpoints(context));
});
```

#### Java custom hook

```java
public final class AuditCounterHook implements BusHook {
    @Override
    public void handle(BusHookEvent busEvent) {
        // Copy the immutable event into your own bounded buffer or counter.
    }
}

services.from(MessageBusServices.class).addServiceBus(cfg -> {
    cfg.addHook(AuditCounterHook.class);
    cfg.using(RabbitMqFactoryConfigurator.class,
            (context, rabbit) -> rabbit.configureEndpoints(context));
});
```

MyServiceBus Monitoring is one optional hook integration. Its exporter copies events into a bounded local queue, batches them, and sends them to the central monitoring service. Applications do not retain queryable monitoring history and do not host monitoring endpoints.

```csharp
builder.Services.AddServiceBusMonitoring(options =>
{
    options.ServiceAddress = new Uri("http://localhost:5310");
    options.ApplicationName = "Orders.Api";
    options.Labels["group"] = "commerce";
});
```

```java
services.from(InspectionServices.class).addInspection();

MonitoringExporterOptions options = new MonitoringExporterOptions();
options.setServiceAddress(URI.create("http://localhost:5310"));
options.setApplicationName("Orders.Api");
options.getLabels().put("group", "commerce");
MonitoringExporter exporter = MonitoringServices.addMonitoring(services, options);

ServiceProvider provider = services.buildServiceProvider();
MessageBus bus = provider.getRequiredService(MessageBus.class);
bus.start();
exporter.start(provider.getRequiredService(BusInspectionProvider.class));
```

The proof-of-concept service accepts metadata, observation batches, and heartbeats under `/api/monitoring/v1`. Its query API exposes applications, replicas, metadata, bounded-window metrics, bucketed real-time series, recent observations, observed flow, outbox dispatcher operations, and a WebSocket invalidation stream. Replicas group automatically by application name; optional bounded labels such as `group`, `environment`, and `role` provide another display dimension. `MyServiceBus.Dashboard` is a separate Blazor application that consumes only those service APIs. OpenTelemetry collection remains separate; observations carry trace identifiers only as optional correlation references.

Observed flow prefers exact envelope message identity when connecting a producer observation to consumption. Flow edges expose `matchConfidence` as `exact_message` when that identity is present on both sides or `correlated` when the collector must fall back to correlation, conversation, or trace identity. Consumer-originated outgoing operations also retain the consumed message identity, and the separate causal-flow query exposes those exact local trigger-to-output reactions as `exact_causation`. Choreography declarations and the first completeness-aware exact reaction overlay build on that evidence; broader graph comparison and diagnostics remain future work.

See [Runtime Monitoring](runtime-monitoring.md) for the complete Aspire walkthrough, service API, deployment boundary, and current MVP limitations.

---

### Health checks

MyServiceBus exposes a health check that verifies the underlying RabbitMQ connection. In ASP.NET Core, register it via `AddHealthChecks().AddMyServiceBus()` to surface bus connectivity on liveness or readiness endpoints. Java services can instantiate `RabbitMqHealthCheck` and integrate it with their preferred health check framework.

---

### Filters

Filters let you insert cross-cutting behavior into the consume pipeline.

#### Defining a Filter

Filters are regular classes that implement `IFilter`/`Filter`.

##### C#

```csharp
class LoggingFilter<TMessage> : IFilter<ConsumeContext<TMessage>> where TMessage : class
{
    public async Task Send(ConsumeContext<TMessage> context, IPipe<ConsumeContext<TMessage>> next)
    {
        Console.WriteLine($"Received {typeof(TMessage).Name}");
        await next.Send(context);
    }
}
```

##### Java

```java
class LoggingFilter<T> implements Filter<ConsumeContext<T>> {
    @Override
    public CompletableFuture<Void> send(ConsumeContext<T> context, Pipe<ConsumeContext<T>> next) {
        System.out.println("Received " + context.getMessage().getClass().getSimpleName());
        return next.send(context);
    }
}
```

#### Adding Filters to the Bus

Use the consumer registration to configure the pipe and attach filters.

##### C#

```csharp
builder.Services.AddServiceBus(x =>
{
    x.AddConsumer<SubmitOrderConsumer, SubmitOrder>(cfg =>
    {
        cfg.UseMessageRetry(r => r.Immediate(3));
        cfg.UseFilter(new LoggingFilter<SubmitOrder>());
        cfg.UseFilter<LoggingFilter<SubmitOrder>>();
        cfg.UseScopedFilter<LoggingFilter<SubmitOrder>>();
        cfg.UseExecute(ctx =>
        {
            Console.WriteLine($"Processing {ctx.Message}");
            return Task.CompletedTask;
        });
    });
    x.ConfigureSend(cfg => cfg.UseExecute(ctx => { ctx.Headers["source"] = "api"; return Task.CompletedTask; }));
    x.ConfigurePublish(cfg => cfg.UseExecute(ctx => { ctx.Headers["published"] = true; return Task.CompletedTask; }));
    x.UsingRabbitMq((_, cfg) => { /* transport config */ });
});
```

##### Java

```java
ServiceCollection services = ServiceCollection.create();

services.from(MessageBusServices.class)
        .addServiceBus(cfg -> {
            cfg.addConsumer(SubmitOrderConsumer.class, SubmitOrder.class, c -> {
                c.useMessageRetry(r -> r.immediate(3));
                c.useFilter(new LoggingFilter<>());
                c.useFilter(LoggingFilter.class);
                c.useScopedFilter(LoggingFilter.class);
                c.useExecute(ctx -> {
                    System.out.println("Processing " + ctx.getMessage());
                    return CompletableFuture.completedFuture(null);
                });
            });
            cfg.configureSend(c -> c.useExecute(ctx -> {
                ctx.getHeaders().put("source", "api");
                return CompletableFuture.completedFuture(null);
            }));
            cfg.configurePublish(c -> c.useExecute(ctx -> {
                ctx.getHeaders().put("published", true);
                return CompletableFuture.completedFuture(null);
            }));
            cfg.using(RabbitMqFactoryConfigurator.class, (context, rbCfg) -> rbCfg.host("localhost"));
        });

ServiceProvider provider = services.buildServiceProvider();
try (ServiceScope scope = provider.createScope()) {
    ServiceProvider sp = scope.getServiceProvider();
    MessageBus bus = sp.getService(MessageBus.class);
    bus.start().join();
}
```

#### Replacing Mediator Pipeline Behaviors

Mediator handlers use the same consume pipeline as broker-backed consumers. Attach validation, logging, authorization, transaction, and retry filters while registering the handler. This is the MyServiceBus equivalent of wrapping a MediatR handler with `IPipelineBehavior<TRequest, TResponse>`.

In C#, `AddHandler<THandler, TMessage>` exposes the pipe configurator directly:

```csharp
builder.Services.AddScoped<LoggingFilter<SubmitOrder>>();

builder.Services.AddServiceBus(x =>
{
    x.AddHandler<SubmitOrderHandler, SubmitOrder>(pipe =>
    {
        pipe.UseScopedFilter<LoggingFilter<SubmitOrder>>();
        pipe.UseMessageRetry(retry => retry.Immediate(3));
    });

    x.UsingMediator();
});
```

In Java, handlers implement `Consumer<T>`, so use the configurable `addConsumer` overload when attaching the pipe. The handler still participates in mediator `send` and `publish` dispatch:

```java
ServiceCollection services = ServiceCollection.create();
services.addScoped(LoggingFilter.class);

Mediator mediator = MediatorBus.configure(services, cfg ->
    cfg.addConsumer(
        SubmitOrderHandler.class,
        SubmitOrder.class,
        pipe -> {
            pipe.useScopedFilter(LoggingFilter.class);
            pipe.useMessageRetry(retry -> retry.immediate(3));
        }));
```

Registration order defines wrapping order. The first filter is outermost; code before `next` runs in registration order and code after `next` runs in reverse order. A scoped filter's scope remains alive until the asynchronous downstream pipeline completes.

---

### Scheduling Messages

Delay message delivery by setting the scheduled enqueue time on the send or publish context or by using the `IMessageScheduler` service. `IMessageScheduler` returns a `ScheduledMessageHandle` that can be used to cancel a scheduled message when the selected provider supports cancellation. The default provider is volatile and process-bound. Durable integrations implement the message-aware `IScheduleMessageProvider`/`ScheduleMessageProvider`; callback-only `ILocalDelayScheduler`/`LocalDelayScheduler` implementations cannot survive restart.

#### C#

```csharp
await bus.Publish(new OrderSubmitted(), ctx => ctx.SetScheduledEnqueueTime(TimeSpan.FromSeconds(30)));
var endpoint = await bus.GetSendEndpoint(new Uri("queue:submit-order"));
await endpoint.Send(new SubmitOrder(), ctx => ctx.SetScheduledEnqueueTime(TimeSpan.FromSeconds(30)));

await bus.SchedulePublish(new OrderSubmitted(), TimeSpan.FromSeconds(30));
await endpoint.ScheduleSend(new SubmitOrder(), TimeSpan.FromSeconds(30));

var scheduler = provider.GetRequiredService<IMessageScheduler>();
var handle = await scheduler.SchedulePublish(DateTime.UtcNow.AddSeconds(30), new OrderSubmitted());
await scheduler.CancelScheduledPublish(handle);
await scheduler.ScheduleSend(new Uri("queue:submit-order"), DateTime.UtcNow.AddSeconds(30), new SubmitOrder());
```

#### Java

```java
bus.publish(new OrderSubmitted(), ctx -> ctx.setScheduledEnqueueTime(Duration.ofSeconds(30))).join();
SendEndpoint endpoint = bus.getSendEndpoint("queue:submit-order");
endpoint.send(new SubmitOrder(), ctx -> ctx.setScheduledEnqueueTime(Duration.ofSeconds(30))).join();

MessageScheduler scheduler = serviceProvider.getService(MessageScheduler.class);
ScheduledMessageHandle handle = scheduler.schedulePublish(Instant.now().plusSeconds(30), new OrderSubmitted())
    .toCompletableFuture().join();
scheduler.cancelScheduledPublish(handle).toCompletableFuture().join();
scheduler.scheduleSend("queue:submit-order", Instant.now().plusSeconds(30), new SubmitOrder())
    .toCompletableFuture().join();
```

##### Custom in-process timers

`AddServiceBus` registers a simple timer-based `DefaultLocalDelayScheduler`. Replace `ILocalDelayScheduler`/`LocalDelayScheduler` to control process-local timing or deterministic tests. Use `IScheduleMessageProvider`/`ScheduleMessageProvider` for durable scheduling because a callback cannot be persisted safely.

Register a message-aware provider before `AddServiceBus` so the default provider does not replace it.

**C# durable-provider registration**

```csharp
services.AddScoped<IScheduleMessageProvider, QuartzScheduleMessageProvider>();
services.AddServiceBus(cfg => { /* ... */ });
```

**Java durable-provider registration**

```java
ServiceCollection services = ServiceCollection.create();
MessageBusServices busServices = services.from(MessageBusServices.class);
busServices.tryAddScoped(ScheduleMessageProvider.class,
    sp -> () -> new QuartzScheduleMessageProvider(/* ... */));
busServices.addServiceBus(cfg -> { /* ... */ });
```

These adapter names illustrate the extension boundary; first-party Quartz adapters are not shipped yet. A durable provider must persist a serializable message command or final envelope, not a delegate, lambda, or closure. See [Message Scheduling](scheduling.md) for the current PostgreSQL outbox path and promotion requirements.

---

### Tracked Job Consumers

Job consumers are intended for long-running application work whose execution lifecycle should not depend on holding the original broker delivery lock. The preview executor records jobs and attempts, applies per-consumer concurrency, timeout and retry settings, supports cooperative cancellation and progress, and exposes authoritative snapshots through `IJobSource` / `JobSource`.

The default executor is in-memory and process-local. Both runtimes can opt into the built-in PostgreSQL provider for durable intent, execution leases, restart recovery, attempt history, cancellation, and progress. Recurring providers promote each occurrence into the selected executor and retain its correlation; PostgreSQL performs the durable promotion transactionally. Both runtimes export bounded payload-free snapshots to the monitoring service, and the supplied dashboard presents current jobs under their owning application with progress, freshness, provider, and expandable attempt outcomes.

#### C#

```csharp
public sealed class RebuildSearchIndexConsumer : IJobConsumer<RebuildSearchIndex>
{
    public async Task Run(JobContext<RebuildSearchIndex> context)
    {
        for (var index = 0; index < context.Job.Partitions; index++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            await RebuildPartition(index, context.CancellationToken);
            await context.SetProgress(index + 1, context.Job.Partitions);
        }
    }
}

services.AddServiceBus(configurator =>
{
    configurator.AddJobConsumer<RebuildSearchIndexConsumer, RebuildSearchIndex>(options => options
        .SetConcurrentJobLimit(2)
        .SetJobTimeout(TimeSpan.FromMinutes(30))
        .SetRetry(retry => retry.Interval(3, TimeSpan.FromMinutes(1))));
    configurator.UsingRabbitMq((_, rabbit) => rabbit.Host("localhost"));
});

// Optional: replace the development executor with the embedded durable worker.
services.AddSingleton(dataSource);
services.AddBuiltInJobsWithPostgreSql("orders-service");

var jobs = serviceProvider.GetRequiredService<IJobClient>();
var receipt = await jobs.Submit(new RebuildSearchIndex(16));
await jobs.Cancel(receipt.JobId);
```

The MassTransit-familiar discovery overload is also available as `AddJobConsumer<RebuildSearchIndexConsumer>()`. The explicit job-type overload is the current reflection-free registration path.

#### Java

```java
public final class RebuildSearchIndexConsumer implements JobConsumer<RebuildSearchIndex> {
    @Override
    public CompletionStage<Void> run(JobContext<RebuildSearchIndex> context) {
        // Observe context.getCancellationToken() and report progress at safe boundaries.
        return context.setProgress(1, (long) context.getJob().partitions());
    }
}

services.from(MessageBusServices.class).addServiceBus(configurator ->
    configurator.addJobConsumer(
        RebuildSearchIndexConsumer.class,
        RebuildSearchIndex.class,
        options -> options
            .setConcurrentJobLimit(2)
            .setJobTimeout(Duration.ofMinutes(30))
            .setRetry(retry -> retry.interval(3, Duration.ofMinutes(1)))));

// Optional: replace the development executor with the embedded durable worker.
PostgreSqlJobs.addBuiltInProvider(services, dataSource, "orders-service");

JobClient jobs = serviceProvider.getRequiredService(JobClient.class);
JobSubmissionReceipt receipt = jobs.submit(new RebuildSearchIndex(16)).toCompletableFuture().join();
jobs.cancel(receipt.jobId()).toCompletableFuture().join();
```

See [Job Consumers](development/job-consumers.md) for the lifecycle, scheduling relationship, provider boundary, monitoring contract, and MVP evidence.

---

### Transactional Outbox and Inbox

Install `Sundstrom.MyServiceBus.PostgreSql` for C# or `myservicebus-postgresql` for Java. Enable Bus Outbox during registration, initialize the versioned schema once at application startup or deployment, and attach the scoped outbox session to the same PostgreSQL transaction as the application change. The caller owns the transaction; MyServiceBus never commits it independently.

#### C#

```csharp
services.AddServiceBus(configurator =>
{
    configurator.UseBusOutbox();
    configurator.UsingRabbitMq((_, rabbit) => rabbit.Host("localhost"));
});

await PostgreSqlSchema.EnsureCreatedAsync(dataSource);
await using var scope = serviceProvider.CreateAsyncScope();
await using var connection = await dataSource.OpenConnectionAsync();
await using var transaction = await connection.BeginTransactionAsync();

// Execute the application UPDATE/INSERT with this connection and transaction.

using (scope.ServiceProvider.GetRequiredService<OutboxSession>()
    .UsePostgreSql(connection, transaction, "orders-service"))
{
    var publish = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();
    await publish.Publish(new OrderSubmitted(orderId), context =>
        context.CorrelationId = orderId.ToString());
}

await transaction.CommitAsync();
```

#### Java

```java
services.from(MessageBusServices.class).addServiceBus(configurator -> {
    configurator.useBusOutbox();
    configurator.using(RabbitMqFactoryConfigurator.class,
            (context, rabbit) -> rabbit.host("localhost"));
});

PostgreSqlSchema.ensureCreated(dataSource);
try (ServiceScope scope = serviceProvider.createScope();
     Connection connection = dataSource.getConnection()) {
    connection.setAutoCommit(false);

    // Execute the application UPDATE/INSERT with this connection.

    ServiceProvider scoped = scope.getServiceProvider();
    try (OutboxSession.Registration ignored =
            PostgreSqlOutboxSession.useTransaction(
                    scoped.getRequiredService(OutboxSession.class), connection, "orders-service")) {
        PublishEndpoint publish = scoped.getRequiredService(PublishEndpoint.class);
        publish.publish(new OrderSubmitted(orderId), context ->
                context.setCorrelationId(orderId)).join();
    }

    connection.commit();
}
```

The inbox follows the same rule. Create `PostgreSqlInboxStore` with the transaction and logical service name that own the protected application effect. Continue only for `Acquired`; `Completed` is a safe duplicate and `InProgress` must remain eligible for retry. Add responses or publications through the acquired transaction's outbox, complete the inbox record, commit the database transaction, and only then settle the broker message.

Resolve `IPublishEndpoint` / `ISendEndpointProvider` and their Java equivalents from the same scope as `OutboxSession`. Calling the singleton bus directly bypasses capture. Scheduled messages in an active outbox session persist their due time and remain unavailable to the dispatcher until then. Register `AddPostgreSqlMessageScheduler` / `PostgreSqlScheduling.addMessageScheduler` to receive a persisted handle and cancel after the producing transaction commits; cancellation reports whether it won or the dispatcher had already leased the record.

Compose delivery once for the same logical service name. .NET hosts it with the application:

```csharp
services.AddSingleton(dataSource);
services.AddPostgreSqlOutboxDelivery("orders-service");
```

Java owns the corresponding lifecycle explicitly:

```java
try (OutboxDeliveryService delivery = PostgreSqlOutboxDelivery.create(
        dataSource,
        provider.getRequiredService(TransportFactory.class),
        "orders-service",
        options -> options.setOwnerId("orders-" + instanceId),
        provider.getServices(BusHook.class))) {
    bus.start();
    delivery.start();
    // Run the application.
} finally {
    bus.stop();
}
```

For EF Core, begin an explicit `Database.BeginTransactionAsync()`, obtain its `NpgsqlConnection` and `NpgsqlTransaction` through `GetDbConnection()` / `GetDbTransaction()`, and pass those objects to `UsePostgreSql`. Keep `SaveChangesAsync`, captured sends/publications, and commit inside that one caller-owned transaction. Do not rely on EF's implicit per-save transaction.

`PostgreSqlOutboxStore` supplies atomic PostgreSQL leases within its required logical-service partition. Delivery may run embedded in a producer or in a standalone worker assigned to that partition. Supported transport composition, delivery lifecycles, backlog health, optional monitoring export, one-time durable scheduling, and persisted cancellation are implemented; Consumer Outbox middleware, crash-window promotion evidence, inbox monitoring, and cleanup remain in progress. The dashboard reports dispatcher backlog, oldest-undispatched age, throughput, failures, lost leases, and cycle latency without exporting record identities or message data. See [Transactional Outbox and Inbox](transactional-outbox.md) for guarantees, status, and limits.

### Unit Testing with the In-Memory Test Harness

#### C#

```csharp
[Fact]
public async Task publishes_order_submitted()
{
    var harness = new InMemoryTestHarness();
    await harness.Start();

    harness.RegisterHandler<SubmitOrder>(async context =>
    {
        await context.Publish(new OrderSubmitted(context.Message.OrderId));
    });

    await harness.Send(new SubmitOrder { OrderId = Guid.NewGuid() });

    Assert.True(harness.WasConsumed<SubmitOrder>());

    await harness.Stop();
}
```

#### Java

```java
@Test
public void publishesOrderSubmitted() {
    InMemoryTestHarness harness = new InMemoryTestHarness();
    harness.start().join();

    harness.registerHandler(SubmitOrder.class, ctx ->
        ctx.publish(new OrderSubmitted(ctx.getMessage().getOrderId()))
    );

    harness.send(new SubmitOrder(UUID.randomUUID())).join();
    assertTrue(harness.wasConsumed(SubmitOrder.class));

    harness.stop().join();
}
```

The harness enables verifying message flows in isolation without needing a running broker.

#### With Dependency Injection

```csharp
var services = new ServiceCollection();
services.AddServiceBusTestHarness(cfg => cfg.AddConsumer<SubmitOrderConsumer>());

var provider = services.BuildServiceProvider();
var harness = provider.GetRequiredService<InMemoryTestHarness>();
await harness.Start();

await harness.Publish(new SubmitOrder());

await harness.Stop();
```

#### Java

```java
ServiceCollection services = ServiceCollection.create();
TestingServiceExtensions.addServiceBusTestHarness(services, cfg -> {
    cfg.addConsumer(SubmitOrderConsumer.class);
});

ServiceProvider provider = services.buildServiceProvider();
InMemoryTestHarness harness = provider.getService(InMemoryTestHarness.class);
harness.start().join();

harness.send(new SubmitOrder(UUID.randomUUID())).join();

harness.stop().join();
```

The harness is registered for `IMessageBus` and `ITransportFactory`, so existing abstractions like `IRequestClient<T>` resolve from the container without special test hooks.

---

## Next Steps

- Read the [design goals](development/design-goals.md) for MyServiceBus.
- Explore the [design guidelines](development/design-guidelines.md) for architectural patterns and feature parity.

### Cloud transport contract routing

Azure Service Bus create-topology mode forwards a published concrete contract to its
base/interface topics. Pre-provisioned deployments must create the forwarding
subscriptions described in [contract migration](development/message-contract-migration.md).
Amazon SNS/SQS publishes to the selected contract topic; use `Publish<IOrder>(order)`
in C# or `publish(order, IOrder.class)` in Java for an interface subscription.
Both cloud receivers accept matching contracts anywhere in the envelope's type list.

## MQTT device messaging

Use the [MQTT transport](mqtt-transport.md) to send a typed command to one named device endpoint and publish its completion to connected subscribers.
