# Changelog

## 0.1.0-preview.13

- Reorganized the documentation website around setup, transports, and feature guides, with filterable navigation and a mobile topic menu.

- Added optional marker-interface buses in C# and Java. Consumers can use shared application services and publish through another transport in the same service. The .NET source generator also emits marker adapters for NativeAOT.

- Add a [live MQTT transport](docs/mqtt-transport.md) for device commands and published events.

This changelog summarizes the bigger themes in the repository history rather than every individual commit.

## 2026-10-26

- Update Raven code highlighting for whole backtick and `@`-escaped identifiers, including function names and references; verify grammar-only rendering.

- Updated Raven sample SDK and macro compiler dependencies to 0.1.16, demonstrated record parameter deconstruction in the consumer guide and union package smoke, and refreshed website syntax highlighting from the release. Installed the published compiler’s .NET 11 RC3 runtime in package-validation CI and documented compiler rebuild requirements and the Optional, Result failure-case, range, propagation, and macro-provider naming migrations without changing shared C# or Java messaging behavior.

## 2026-10-07 — 0.1.0-preview.12

- Added Azure Service Bus inherited-topic forwarding in create-topology mode for both clients, including persisted-outbox topology preparation. SNS/SQS retains explicit selected-contract publication.

- Validate saga/choreography declarations against bus-level contract overrides at startup, and match every advertised contract when receiving Azure Service Bus and SNS/SQS envelopes in both clients.

- Preserved configured wire identities and inherited publish topology in outbox records in both clients; capture remains offline and dispatch prepares exchange bindings before delivery.

- Preserved original malformed RabbitMQ payloads in error queues and emitted structured skipped-message hooks and monitoring observations in both clients.

- Aligned wire identity and RabbitMQ delivery across C# and Java: explicit bus-local URNs, isolated entity naming, package-based Java defaults, version 3 topology snapshots and inherited exchange bindings. Added C#↔Java and MassTransit 8.5.1 broker coverage. Existing Java deployments should pin their old URN and entity names before upgrading.

- Added runtime-type C# publication and consumer registration, preserved selected Java class-token publication contracts, and allowed consumer definitions to combine naming, concurrency, prefetch, and pipeline policy.

- Unified C# hosted and standalone endpoint initialization, with restart/idempotence coverage in both clients and late RabbitMQ host configuration reflected in the bus address. Azure and SQS callbacks now run before their transport clients are constructed.

- Made invalid or null payloads fail before consumer execution with a deserialization-specific exception and preserved causes. Added JSON property-interface materialization in both clients and excluded platform implementation interfaces from advertised message contracts.

- Throttled unchanged empty outbox observations to the monitoring heartbeat interval in both clients, while exporting work, failures, recovery, and backlog changes immediately. Local dispatcher hooks remain unchanged.

- Preserved message identifiers through consumer wrappers and restored direct scoped-send observations in both C# and Java.

## 0.1.0-preview.11 - 2026-09-04

- Made detached JVM dependency-injection scopes safe for service resolution after a Kotlin coroutine resumes on another thread, fixing scoped request clients in the Ktor integration sample while retaining one owned scoped instance set.
- Added an experimental Kotlin saga state-machine DSL that combines the explicit C#/Java state-machine structure with Kotlin property delegates, receivers, property references, reified message types, and suspending activities. Java retains its C#-shaped canonical JVM DSL. Both JVM frontends now lower through a shared saga registration model for repository-capability validation, topology registration, event consumers, outgoing dispatch, and monitoring.
- Added Kotlin consumer functions with direct message binding, optional scoped dependency and consume-context injection, suspending execution, and automatic responses. Explicit function-reference reflection remains a compatibility path, while a new KSP processor generates direct registration for Kotlin consumer classes, request handlers, and annotated consumer functions through the same normalized definition and invocation seam.

## 0.1.0-preview.10 - 2026-09-04

- Added the first cross-platform consumer- and endpoint-definition layer for .NET and the Java platform. Reusable or inline definitions can assign endpoint identity, consumer concurrency, and prefetch policy before topology materialization, while normalized definitions retain the resolved consumer, message, and endpoint intent for tooling and language projections. Explicit endpoint configuration takes precedence and transport defaults remain the fallback. Definitions establish the shared policy boundary for future pipeline, durability, transport-option, generated-registration, and Kotlin projection work.
- Added the first experimental Kotlin-native JVM projection with a Kotlin-owned configuration DSL, reified consumer, handler, transport, and request-client creation, coroutine-awaitable messaging operations, typed suspending request handlers, and exhaustive multiple-response results with bidirectional cancellation. Kotlin now reconstructs the application-facing `MessageBus`, `Mediator`, publish/send endpoint providers, configured `PublishContext` and `SendContext` receivers, scoped `RequestClientFactory` and suspending `RequestClient`, `Consumer`, `Handler`, and `ConsumeContext` contracts as composition facades, preserving familiar suspending `publish`, `send`, `request`, `respond`, `forward`, and `respondFault` terms without inheriting Java's future-returning overloads, class tokens, timeout wrappers, or accessor conventions; the former `SuspendConsumer` and `SuspendHandler` names remain as source-migration aliases. Scoped projections retain consume/outbox metadata behavior and expose explicit `jvm { ... }` escape hatches. Bus lifecycle now uses Kotlin `Duration`, supports untimed shutdown through `Duration.INFINITE`, and implements `AutoCloseable`. Kotlin consumers and handlers normalize into definitions and adapters under the shared `com.myservicebus.core` capability boundary while Java retains its established `com.myservicebus` projection and `ConsumerMethodInvoker` shape. The Kotlin consume, send, publish, endpoint, and provider contracts compose over those shared foundations without adopting Java's accessor or async shape. The projection work also hardened the shared mediator's inherited generic response discovery and evolved Java's two-response result into nominal sealed record cases. Runnable RabbitMQ, mediator, and Ktor server samples, focused Kotlin tests, a generic sample-first Ktor plugin that builds and owns the service provider from concise `services` and `bus` blocks, and a real lifecycle, scope, publish, directed-send, request/response, and consumer completion gate establish the framework path alongside staged package consumption, Maven publication wiring, three-language website samples, and a dedicated experimental Kotlin guide. The MVP keeps the established runtime and Java projection together in `myservicebus`, with `myservicebus-kotlin` selected separately by Kotlin applications.

## 0.1.0-preview.9 - 2026-09-01

- Updated the .NET, interoperability, NuGet publication, and monitoring-image workflows to Node 24-compatible checkout and .NET setup actions before tagging the release candidate.
- Added the previously documented `Sundstrom.MyServiceBus.Generators` analyzer to the NuGet publication, artifact verifier, staged package consumer, public artifact catalog, and release checklist.
- Added an executable Raven `saga!` macro experiment that generates an ordinary MyServiceBus .NET saga data type and native state machine, then verifies correlation, mutation, send, publish, transition, and finalization through the existing runtime. The prototype contributes declaration-aware completion for saga-owned positions and typed Raven expression fragments only where values are admitted; unsupported guarded, named-final, and durable-timeout semantics remain explicit prototype gaps. A dedicated website guide presents the broader preview Raven integration through a compilable RabbitMQ quick start, record deconstruction, consumer functions, named parenthesized unions, exhaustive pattern matching, and the saga DSL. The packaged union smoke now proves a namespace-level consumer function over Raven's named union while keeping the concrete messages in topology.
- Separated retained failure history from the recent-failure signal. The monitoring service now provides paginated failure/retry queries with application, category, and broad operational-identity search; the Dashboard keeps those filters in the URL while a configurable window controls only overview and navigation notifications.
- Restored consistent vertical spacing between the message-flow map and request/response panel in both comfortable and compact Dashboard densities. Failed request/response exchanges now use the failure indicator and label their completed failure lane as a fault response instead of an indefinitely awaiting response.
- Made paginated Dashboard views safe under live updates. The newest page continues to refresh automatically, while later pages hold a stable snapshot to prevent row drift and surface an explicit “Show latest” action when monitoring data changes.
- Added server-side pagination and retained-result counts to the Dashboard message and failure indexes, with URL-backed message search and status filters that remain applied while paging. Workflow runs, declared workflows, and potentially large current-state tables for throughput, endpoints, replicas, scheduled work, recurring jobs, and tracked jobs now share the same reusable list pager.
- Improved the Dashboard shell at phone widths with concise live-status text, fully readable theme and density choices, a visual continuation cue for the horizontally scrollable section navigation, and route-aware scrolling that keeps the active section visible. Workflow guidance now describes saga transition retention as monitoring-service policy instead of the obsolete live-window-only limitation.
- Preserved authoritative committed saga state when retained monitoring history is merged with later failed and recovered delivery attempts. Saga run detail now labels the sequence as delivery-attempt history so visible failures are not described as committed transitions.
- Added matching C# and Java PostgreSQL saga recovery gates over the real state-machine runtime. They verify rollback of state and transactionally staged outgoing envelopes after a failed attempt, restart recovery through newly constructed runtimes, pessimistic serialization of competing same-correlation deliveries, durable final-instance deletion, and retention of only committed outbox records.
- Added durable monitoring retention for authoritative saga-instance projections. The collector now merges newly committed transition evidence with retained history, PostgreSQL stores one bounded snapshot per state-machine/application/correlation identity, and startup restoration preserves saga detail and workflow-index visibility across collector restarts.
- Added a stable request/response exchange inspector over the monitoring-owned relationship projection. Exact request and response message identities link to their independent lifecycles, ordered exchange evidence remains available without payload inspection, and bodies are requested only when both the Dashboard message feature and collector disclosure policy allow them.
- Clarified monitoring terminology around messages, bodies, and transport envelopes, and defined request/response as a relationship projection with exporter-first header minimization and independent collector disclosure.

- Added a monitoring-owned individual-message projection that merges exact producer and consumer evidence, caused operations, request-response observations, participant applications, outcomes, and disclosure-safe body state. A compact Dashboard message index and detail timeline consume that projection. Dashboard feature policy now keeps message inspection development-only by default and allows optional workflow and message domains to be hidden and skipped without making fundamental operations views configurable.
- Added a separate monitoring-service disclosure boundary for retained message bodies. Recent-observation queries omit bodies by default and can globally return a whole-body redaction placeholder or the retained exporter-redacted body; disclosure operates on response copies without rewriting storage, while caller-specific authorization and audit remain future work.
- Added explicit bounded message-body capture to the C# and Java monitoring exporters. Capture stays off in every environment profile until enabled, can select message types and redact serialized JSON before transmission, enforces a UTF-8 byte limit, and reports capture or truncation status without extending capture to arbitrary headers, scheduled work, jobs, or outbox records.
- Added environment-aware monitoring capture profiles in C# and Java. Development capture can export detailed operational identities, addresses, request metadata, and exception messages; production defaults to aggregate-safe facts, with independent exporter overrides. The exporter remains the ingestion privacy boundary, while monitoring retention and future caller-specific disclosure/redaction remain separate collector concerns.
- Added explicit request/response observability. Request clients and message hooks export request identity, response address, and intent; the monitoring service reconstructs partial, completed, and failed round trips with stage timing; and Message flow presents paired forward and return messages without inferring relationships from correlation alone.
- Overhauled Dashboard workflow discovery and visualization. Declared choreography and saga pages now include zoomable kind-specific diagrams, saga runs overlay committed paths and failures, workflow run and definition catalogs use compact responsive filtering, applications expose participating workflows and recent runs, failed runs surface in navigation, and Message flow groups exact paths into internal and cross-application relationships without conflating declarations, reconstructed choreography evidence, or committed saga state.
- Upgraded the Aspire order-orchestration sample to use the PostgreSQL saga repository and transactional outbox when the shared sample database is available, while retaining an explicit in-memory fallback for standalone development. The workflow start response reports the selected repository profile.
- Added the inverse three-party workflow acceptance path: MassTransit initiates and observes, a Java MyServiceBus saga owns coordination, and a C# MyServiceBus consumer performs the commanded work and publishes the correlated result. Together with the C#-coordinator path, this verifies matching orchestration behavior and MassTransit-compatible messages in both language directions.
- Added matching C# and Java PostgreSQL saga repositories and schema version 6. Correlation-scoped execution uses database transaction locks, persists language-owned saga data as JSON, supports final-instance deletion, and commits saga mutations atomically with outgoing messages captured by the scoped PostgreSQL outbox. Registration helpers select the durable provider without coupling the core runtime to PostgreSQL.
- Made saga repository resolution consume-scope aware in C# and Java. Registration can now validate declared provider capabilities while resolving the repository from the active service scope, and saga activities dispatch through scoped send/publish providers. An active bus outbox now takes precedence over the current consume context, preventing saga messages from escaping a repository-owned transaction.
- Added a RabbitMQ workflow interoperability acceptance test spanning all three supported participants: MassTransit initiates a declared C# MyServiceBus workflow, a C# saga coordinates work through a Java MyServiceBus participant, Java publishes the correlated result, and the saga finalizes by publishing an event consumed by MassTransit.
- Added matching public C# and Java saga repository contracts. State-machine runtimes now execute through provider-neutral correlation-scoped transactions, providers declare correlation, concurrency, durability, outbox, and final-deletion capabilities, and native DSL definitions can require those capabilities. The in-memory repositories implement the same seam, registration accepts an explicit provider, and startup rejects unsupported requirements before consuming messages.
- Added monitoring-owned shared workflow projections without merging underlying bus models. `/workflows` now catalogs choreography and saga definitions with explicit kind and authority, while `/workflow-runs/index` combines reconstructed choreography runs and observed saga instances as references to separate detail APIs. The Dashboard uses the shared index, gives every declared choreography and saga its own kind-specific definition page, and adds a committed-transition saga instance view.
- Added matching C# and Java saga-delivery lifecycle observations after repository commit, including state-machine and event identity, correlation, source and target state, creation/completion flags, duration, failure details, and message identity without saga payloads. The monitoring service keeps a dedicated bounded `/sagas/instances` projection with committed transition history, active/completed status, and filters separate from reconstructed choreography runs.
- Added separate saga state-machine topology and monitoring catalogs in C# and Java. Registered state machines now export their normalized definition and endpoint attachment through inspection metadata, while the collector's `/sagas` query aggregates replicas and reports definition conflicts without treating saga definitions as choreography or reconstructed workflow runs.
- Added a runnable mixed-language order-orchestration sample to the existing Aspire environment. A C# saga coordinates a Java inventory participant and a C# payment participant through ordinary compatible messages, then publishes completion and removes its volatile instance; the sample endpoint and focused tests document the boundary between coordinator knowledge and participant behavior.
- Added experimental C# and Java saga bus registration: one state machine registers all declared event contracts on a shared endpoint, executes through the ordinary consumer retry/fault pipeline, and dispatches sends and publications through the active consume context. Monitoring documentation now keeps choreography and saga records as separate bus models while defining `workflow` as their shared query and Dashboard projection.
- Added matching C# and Java saga outgoing-dispatch hooks that run inside the volatile repository transaction. Dispatch failures now prevent the state transition from committing so ordinary receive retries can replay the event; the contract is explicitly logical rather than a durable transactional outbox.
- Added experimental native saga state-machine DSL foundations in C# and Java. Both expose related state, event, identity-correlation, initial, exact-state, any-state, mutation, send, publish, transition, ignore, finalization, and completion constructs; hide low-level activity indexes; generate deterministic activity identities; normalize to the same canonical definition; and execute the same canonical lifecycle through the existing low-level runtime rather than a parallel engine.
- Sharpened the workflow-knowledge boundary in the architecture and website guide: choreography decisions commonly live inline with each participant's message reaction and declarations enrich that distributed intent with context, while orchestration defines the cross-service process separately in a coordinating saga without moving participant business capabilities into it. Also corrected the architecture's feature-status summary for the implemented choreography run views and low-level saga executors.
- Defined the first executable acceptance contract and usable-MVP boundary for the native saga DSLs: an Automatonymous-shaped C# order state machine and a structurally equivalent idiomatic Java definition, an explicit construct-to-descriptor/runtime lowering table, deterministic activity identity requirements, construction validation, and cross-language lowering and execution gates. The MVP must register with the real bus pipeline and ship focused plus Aspire order-orchestration samples before advanced state-machine features expand the surface.
- Selected an Automatonymous-shaped model as the preferred starting point and primitive-completeness boundary for the native C# saga DSL, preserving familiar state, event, behavior, activity, transition, ignore, and finalization composition while explicitly allowing documented MyServiceBus improvements instead of promising exact MassTransit source compatibility. Every common DSL construct must lower through the public saga primitives rather than a hidden execution path. Java will retain the same concepts and behavior through an idiomatic JVM projection, with Raven as a higher-level macro frontend over the shared .NET runtime.
- Added matching low-level C# and Java saga execution foundations over volatile transactional in-memory repositories. A shared delivery-sequence fixture now verifies initial creation, exact state selection before `DuringAny`, ordered mutation and outgoing-message capture, transitions, ignored events, missing-instance discard and fault, retained and deleted final instances, and rollback when an activity fails. Broker dispatch, endpoint registration, durable persistence, and a transactional outbox remain outside this slice.
- Applied the same layered API principle to choreography: the normalized fragment and causal evidence remain shared semantics, the existing builders become the low-level descriptor surface, and future C#, Java, and Raven authoring experiences may use more idiomatic projections without requiring identical syntax or inheriting another library's API baggage.
- Clarified the saga abstraction stack: shared semantics and normalized declarations, low-level C# and Java runtime APIs, native authoring DSLs built above them, and an optional Raven macro projection over the same .NET runtime. MassTransit remains the conceptual and behavioral baseline rather than an exact public-API template.
- Added matching C# and Java saga state-machine declaration models and fluent builders. Both clients validate and deterministically normalize states, events, identity correlation, creation and missing-instance policies, ordered mutation and messaging activities, transitions, ignores, finalization, completion policy, and repository requirements against the same portable fixture.
- Defined the portable version 1 saga state-machine behavior from the MassTransit 8.5.1 baseline, including explicit creation and missing-instance policies, deterministic behavior selection, ordered activities, finalization versus completion, failure and durability boundaries, and a canonical cross-language declaration fixture. The first runtime profile is deliberately limited to identity correlation and an in-memory repository while reserving durable, request, scheduling, composite, and named-terminal-outcome profiles.
- Improved the shared Dashboard shell with a global live, polling, or unavailable monitoring status, last-update context, keyboard skip navigation, and clearer horizontal-navigation affordance at small widths.
- Corrected workflow activity layout so sibling branches in the same application occupy distinct vertical slots, with wider levels and bounded labels that keep observed fork nodes and causal edges readable.
- Defined request/response workflow visualization as one correlated paired interaction with an activity-graph overview, sequence-style timing detail, and distinct fault or timeout returns rather than an apparent independent fork.
- Added completeness-gated declared-versus-observed diagnostics to retained choreography runs. Exact send, publish, and terminal evidence is compared with declared counts, destinations, and timing; missing expectations remain awaiting or inconclusive until inactivity and monitoring coverage support the finding.
- Presented per-run output comparisons in the Dashboard run index and step detail, clearly separating operational findings from authoritative business-workflow failure and retaining explicit unsupported or incomplete states.
- Reconciled exact-evidence workflow runs as connected graphs. Same-message delivery fan-out remains one run, later exact convergence replaces superseded partial roots in memory and PostgreSQL, and retained runs report root, branch, merge, and observed-shape metadata.
- Extended workflow-run presentation with linear, branching, and converging shape summaries plus D3 activity labels for root fan-out, internal forks, and observed convergence. Chronological evidence cards no longer imply linear causation for non-linear runs, and the UI explicitly avoids treating convergence as a declared business join.
- Added a deterministic runnable `sample-parallel-order-checks` choreography to the Aspire environment. One C# reaction publishes independent payment and inventory checks, producing a real three-step exact fan-out for Dashboard demonstrations and manual validation.
- Added a monitoring-owned retained workflow-run projection with PostgreSQL restart durability, stable direct lookup, server-side type/status/identity filters, pagination, explicit reconstructed-evidence authority, and completeness metadata.
- Added a persisted Dashboard density setting. Comfortable remains the default, while Compact tightens the application shell, navigation, cards, tables, filters, and workflow detail for higher-information and small-screen views.
- Split the Dashboard's Workflows domain into a default filterable run index and a separate declared-workflow catalog. Run rows expose coordination type, status, timing, and step count and open a dedicated failure-aware D3 activity detail whose pan, zoom, and reset state survives live data refreshes.
- Expanded the Aspire sample with simple, fan-out, and cross-language linear choreography declarations, including a runnable C# → Java → C# fulfillment handoff.

- Added live-updating reconstructed choreography runs to monitoring and the Dashboard. Exact message and causation identity now assemble bounded declared steps across applications, preserving handler duration, outgoing-operation duration, observed handoff time, retries, downstream targets, and localized consumer or outbound faults. A D3 activity diagram places steps in application swimlanes above the ordered evidence breakdown, while the UI distinguishes live activity, observed terminal reactions, inactivity, and faults without claiming authoritative choreography state.
- Prioritized a Dashboard workflow-run drill-down for the choreography MVP: a monitoring-owned bounded causal reconstruction presented as a flow diagram and ordered step breakdown, with application and consumer mapping, separate handler and handoff duration, emitted messages, retries, and localized failures. The design keeps reconstructed choreography evidence distinct from an authoritative saga instance.
- Added the first declared-choreography runtime overlay. The monitoring service now compares declared send and publish reactions with exact consume-to-outbound causal observations inside a bounded window, reports counts, timestamps, evidence status, dropped observations, participant availability, and completeness, and the Workflows page displays that evidence without interpreting silence as a missed reaction or workflow failure.
- Clarified the monitoring service boundary around collection, retention, retrieval, and reusable projection construction. Workflow merging, future pattern identification, and deviation analysis are service-owned query semantics rather than Dashboard logic; declared-workflow projections now use a bounded five-second output cache. A future alerting service consumes supported monitoring data but separately owns rules, evaluation state, alert lifecycle, notifications, and audit.
- Added explicit version-scoped connections to the declared-choreography monitoring read model. The collector now links output contracts to matching declared trigger steps, and the Workflows page consumes those shared relationships instead of independently inferring downstream participants; the links remain declaration evidence rather than routing or delivery claims.
- Added matching C# and Java fluent choreography-registration overloads so applications can declare workflow steps directly inside bus configuration while preserving overloads for an existing builder or prebuilt fragment from generated definitions, fixtures, reuse, and tooling.
- Added an executable cross-language choreography sample to the existing Aspire environment. The C# and Java applications declare separately owned `SubmitOrder` to `OrderSubmitted` reactions under one definition, allowing the monitoring service and Workflows page to demonstrate merged decentralized intent over real sample consumers.
- Added the first declared-workflow Dashboard view. It groups choreography reactions by application, connects triggers to outputs and matching downstream participants, and exposes definition versions, conflicts, replica availability, and freshness without presenting declarations as observed execution or authoritative workflow state.
- Documented future workflow-pattern discovery for monitoring: recurring causal paths may be presented as explicitly inferred coordination candidates, while new branches, participants, contracts, cycles, or fan-out can be visualized as baseline deviations without claiming a formal workflow or automatic failure.
- Added a read-only declared-choreography monitoring query that merges registered fragments across applications, collapses identical replica declarations, retains freshness and availability, and reports definition-version, owner, and step-ownership conflicts without changing message delivery or inferring workflow failure.
- Added explicit choreography-fragment registration to the C# and Java bus configurators. Normalized topology version 2, inspection, and monitoring metadata now carry validated, deterministically ordered declarations while leaving message delivery and the MassTransit-compatible wire protocol unchanged.
- Added matching C# and Java choreography declaration builders and a versioned canonical fixture. Applications can describe locally owned trigger-to-output reactions—including send, publish, respond, schedule, terminal outcomes, multiplicity, and timing expectations—as deterministic monitoring metadata without changing message envelopes or executing a coordinator.
- Added cross-language consume-to-outbound causal monitoring for choreography diagnostics. Consumer-originated sends, publications, responses, and faults now retain the consumed message identity through direct delivery and PostgreSQL outbox dispatch, and the monitoring service exposes exact local reactions separately from aggregate delivery flow.
- Improved observed message-flow attribution by exporting envelope message identity from C# and Java hooks, preferring exact producer-to-consumer matches before correlation fallback, and exposing the match confidence on application and replica flow edges. Shared-correlation regression coverage prevents concurrent messages from being attributed to the last observed producer.
- Defined choreography modeling and diagnostics as the first workflow-coordination investment before the saga runtime: portable C# and Java reaction declarations, separate configured/declared/observed graphs, exact message and causal observation identities, confidence- and completeness-gated diagnostics, bounded monitoring state, and no hidden coordinator or inferred business failure. Made MassTransit compatibility an acceptance gate: choreography definitions and Dashboard projections remain local operations metadata and cannot silently add wire-envelope fields or broker conventions. Positioned choreography and orchestration as an innovation plane above the verified MassTransit wire profile without overstating shared metadata or saga-instance compatibility.
- Defined the future saga and state-machine feature as matching MyServiceBus-owned C# and Java reimplementations based on MassTransit's architecture and behavior, with independent native library DSLs, shared conformance evidence, and no MassTransit runtime dependency. Recorded the fuller Raven `saga!` macro syntax as an optional compiler projection and future executable sample rather than the foundation of the feature.
- Reframed MyServiceBus as a living, language-neutral specification evolved alongside its C# and Java reference implementations. The top-level specification now leads with concepts, relationships, portable operations, and observable behavior; client-specific documents are implementation notes rather than required interface definitions.
- Fixed observed message flow for the C# and Java transactional outbox by emitting the outbound operation only when a persisted envelope is actually dispatched to the broker. Application-level flow and throughput continue to aggregate cleanly across producer and consumer replicas.
- Added a replica-preserving monitoring flow projection with explicit source and target application, instance, and bus identities, while retaining the compact application-aggregated projection for overview dashboards.
- Added an opt-in detailed D3 message-flow view that groups replicas inside application boundaries, displays direct replica-to-replica throughput, and automatically becomes the application Flow drill-down while the system view remains application-oriented by default.

## 0.1.0-preview.8 - 2026-08-31

- Stabilized PostgreSQL scheduler persistence gates in C# and Java by accepting the database's documented microsecond timestamp precision in either rounding direction.
- Clarified orchestration—including sagas and state machines—and choreography as distinct future product areas. The architecture, roadmap, and public website now distinguish application-composed event choreography from a future first-class lifecycle model and state explicitly that no saga runtime or workflow engine is currently included.
- Extended the experimental .NET 11 union path into the C# registration generator, which now expands named-union inputs into direct per-case adapters with ordinary concrete topology. The preview-pinned Runtime Async NativeAOT smoke executes both generated union cases without runtime ABI discovery, while Raven continues to use the shared reflection ABI until it has a language-owned generated manifest.
- Added a five-second cached monitoring shell summary for rolling failures and affected applications, unhealthy outbox dispatchers, faulted and running tracked jobs, and explicit completeness and freshness. The responsive dashboard now shows a capped rolling Failures badge that naturally clears after recovery while remaining distinct from the future alert-service lifecycle.
- Defined a MassTransit-familiar, cross-language tracked-job surface with `IJobConsumer<TJob>` / `JobConsumer<TJob>`, job and attempt state, submission and control clients, progress, and monitoring sources. Added matching C# and Java explicit registration plus volatile executors that prove immediate and delayed submission, per-consumer concurrency, timeout, automatic and manual retry, cooperative cancellation, progress, and attempt history. Matching PostgreSQL workers persist intent and attempts, use fenced leases and heartbeats, survive provider restart, expose durable progress and history, execute each other's stored envelopes, and accept transactionally promoted recurring occurrences. Both clients export bounded payload-free job and attempt snapshots with explicit capture and instance availability through the monitoring service, whose PostgreSQL history provider restores the latest authoritative snapshot after restart. The application-centric dashboard now presents global and per-application lifecycle, progress, provider, freshness, and expandable attempt outcomes, while the Aspire sample proves C#, Java, in-memory, durable, delayed, retried, faulted, and recurring paths together. Retained occurrence history remains a later boundary.
- Defined recurring jobs as durable, revisioned definitions that create independently tracked occurrences, added matching validated C#/Java contracts and an overridable provider boundary, and generalized scheduling durability across message and recurring providers. The built-in in-memory provider supplies a volatile development baseline, with fixed-interval misfire behavior verified by shared cross-language fixtures and occurrences submitted to the process-local tracked-job executor. PostgreSQL schema version 4 and matching .NET/Java provider implementations persist idempotent definitions and controls, transactionally materialize unique due or manual occurrences into correlated tracked jobs, and project execution, retry, cancellation, and terminal outcomes back to each occurrence. Restart, competing-materializer, and bidirectional C#/Java shared-storage gates verify the durable boundary. Command-body-free recurring definition snapshots flow through durable monitoring storage into distinct system and application dashboard views, and the Aspire demo proves recurring and one-time scheduled work together. Retained occurrence-history monitoring remains an explicit later boundary.
- Renamed the callback-only scheduling seam to `ILocalDelayScheduler` / `LocalDelayScheduler` in C# and Java, making its process-local volatility explicit and reserving job terminology for future tracked application jobs and recurring work.
- Added optional PostgreSQL-backed monitoring history with Entity Framework Core migrations, deduplicated JSONB observation batches, bounded retention, active-window restoration, and explicit dashboard reporting for durability, freshness, and incomplete coverage.
- Published the preview monitoring service's versioned HTTP ingest and query surface as OpenAPI 3.1 at `/openapi/v1.json`, with explicit operation groups, schemas, summaries, and response codes. Documented the separate bounded WebSocket invalidation protocol and reconnect requirements for custom dashboards and exporters.
- Added application-specific Overview, Metrics, and D3 Flow drill-downs and documented the dashboard as an application-oriented distributed-development and operations tool that progressively reveals MyServiceBus topology and transport details.
- Added C# and Java scheduled-work export, current-state collection, PostgreSQL monitoring history, and application-focused global and per-application dashboard views. Shared in-memory and authoritative PostgreSQL sources restore bounded schedule state across scopes and restarts while preserving the separation between observation and privileged commands.
- Recorded the unprioritized monitoring and control backlog, including recurring jobs, job-consumer conveniences, broker data, shared alerting, guarded provider-specific controls, and a future value-versus-architecture prioritization pass.
- Reorganized the monitoring dashboard around a concise responsive overview and focused application, endpoint, throughput, message-flow, failure, and outbox views; added first-class endpoint availability and activity projections, persistent theme navigation, and stable widget identities for future layout configuration.
- Added an interactive D3 monitoring flow map with application health, throughput-weighted directional paths, stable streamed updates, neighbor highlighting, dragging, and zoom controls.
- Reframed the public website for technical evaluation: the landing page now exposes pre-1.0, scope, and transport boundaries up front, while documentation pages lead with concise factual overviews and then focus on implementation, verified behavior, limitations, operational consequences, and alternatives.
- Moved all public documentation prose into Markdown-compatible MDX sources while preserving the existing routes, interactive components, design, and copy; documentation route files are now thin presentation wrappers.

## 0.1.0-preview.7 - 2026-08-30

- Added experimental .NET 11 union support with ABI-based reflection consumer expansion, C# union-semantic response results, concrete-case topology, and staged NuGet consumers in both C# and Raven. The two core NuGet packages now carry both `net10.0` and experimental `net11.0` assets, while Java interoperability remains at the ordinary concrete message-contract boundary. Published guidance positions C# as the primary .NET API and highlights Raven's idiomatic `Message1 | Message2` projection.
- Added an eight-direction Azure Service Bus emulator matrix for bidirectional C#/Java and MassTransit 8.5.1 sends and publications, and documented an emulator-first policy with periodic ephemeral Azure runs limited to management-plane and cloud-fidelity gaps.
- Added matching experimental C# and Java Amazon SQS/SNS transports with standard-queue directed delivery, raw SNS subscriptions, bounded long polling, visibility renewal, native redelivery, temporary request queues, `_error`/`_skipped`/fault handling, create and pre-provisioned topology modes, LocalStack integration coverage, and complete NuGet/Maven artifact wiring. The low-level profile now has real-AWS acceptance evidence and bidirectional C#/Java interoperability coverage with MassTransit 8.5.1 for direct sends and publications.

## 0.1.0-preview.6 - 2026-08-29

- Fixed Java scoped endpoint registration so an `OutboxSession` is resolved only when Bus Outbox is explicitly enabled, preserving ordinary test-harness and non-outbox send/publish resolution.
- Added matching C# and Java outbox delivery observations, PostgreSQL backlog snapshots, collector aggregation, and a dashboard dispatcher-operations view for embedded and standalone workers. The bounded monitoring contract reports partition, worker, backlog, lag, throughput, failures, lost leases, and cycle latency without message or database-record data.
- Added equivalent C# and Java PostgreSQL durable message schedulers with persisted handles, explicit cancellation outcomes, atomic cancellation-versus-lease behavior, and cancelled-backlog health state.
- Documented embedded and standalone outbox dispatcher topologies and the bounded operational signals needed to identify dispatcher bottlenecks.
- Added an API-first C#/Java capability and readiness matrix that distinguishes verified preview, MVP preview, and experimental surfaces, shows likely pre-1.0 change, and classifies aligned interoperability, idiomatic equivalents, deliberate divergence, MyServiceBus-native design, and temporary gaps.
- Added incremental migration guides for introducing MyServiceBus at MassTransit service boundaries and for replacing MediatR one application slice at a time, including explicit API maps, ownership handoffs, and verification checkpoints.
- Added matching C# and Java PostgreSQL outbox/inbox packages with a versioned, logical-service-partitioned schema, caller-transaction-enlisted writers and inbox acquisition, atomic shared-storage leasing, stable-envelope rehydration, supported delivery composition, backlog health, Testcontainers integration tests, and complete NuGet/Maven artifact wiring. Consumer Outbox middleware, cleanup, inbox monitoring, and complete O01–O06 production evidence remain explicitly open.
- Added a separate Aspire Transactional Outbox showcase with PostgreSQL, RabbitMQ, C#, and Java participants. Each service commits application state plus outbox intent, owns a distinct delivery partition, exposes delivery health, and consumes both language origins.
- Added matching message-aware scheduling provider seams in C# and Java, retained the default cancellable in-memory provider as explicitly volatile, and aligned the primary absolute-time C# scheduler overloads with MassTransit while keeping Java-native time and async types.
- Added durable delayed intent to the PostgreSQL Bus Outbox in both clients: scheduled envelopes commit with application state, remain unavailable to dispatchers until due, and preserve record and message identities through recovery.
- Fixed deferred .NET RabbitMQ host and credential configuration so early transport resolution—such as outbox hosted-service construction—does not capture default connection settings before the bus callback runs.
- Added matching background outbox delivery lifecycles and transport dispatchers that preserve persisted bytes and message identity, plus live RabbitMQ gates for persisted C# envelopes consumed by Java and persisted Java envelopes consumed by C#.
- Added supported PostgreSQL delivery composition: a .NET hosted-service registration and a Java explicit-lifecycle factory wire the service-partitioned store, transport dispatcher, retry policy, and polling service.
- Added opt-in scoped Bus Outbox sessions in C# and Java so ordinary publish and send endpoint calls capture their final envelopes in the caller-owned PostgreSQL transaction; direct singleton bus calls remain an explicit bypass, and scheduled capture now persists delayed intent until its due time.
- Added matching outbox message factories that capture the final serialized body, content type, contract URNs, headers, destination, intent, and correlation metadata directly from normal C# and Java send contexts.
- Defined the portable transactional outbox and inbox boundary, including logical-service ownership, stable identity, shared-storage leasing, duplicate acquisition outcomes, broker/database commit gaps, cleanup, schema rollout, observability, and real-database promotion evidence. The persistence promise is MyServiceBus C# ↔ Java rather than compatibility with MassTransit outbox tables or future releases.
- Added first-class mediator semantics in C# and Java: publish fans out, send enforces exactly one type-routed handler, response-typed request contracts enable inferred result calls, and explicit `AddHandler` registration aliases complement `AddConsumer` without changing broker-backed bus contracts.
- Clarified the project motivation—focused improvements on MassTransit with a continued permissively licensed core—the two primary adoption paths, and the MIT-versus-MassTransit-v9 commercial fit without hiding preview maturity or support trade-offs.
- Added a dedicated mediator guide for local commands, queries, notifications, generated reflection-free consumer registration and direct invocation, the current MediatR licensing comparison, and the broker durability boundary in both C# and Java.
- Elevated the mediator from a supporting local execution mode to a primary product path and explicit MediatR-replacement target, while accurately distinguishing it from MassTransit's distributed-framework positioning.
- Reoriented the product roadmap toward enterprise production adoption, with evidence-based gates for delivery integrity, security and supply chain, operations, resilience, and stable support lifecycle.
- Added an enterprise-readiness assessment that separates current interoperability strengths from transactional messaging, idempotency, secure deployment, observability, load evidence, and lifecycle gaps.
- Specified the current and target broker delivery guarantees, including producer acceptance, settlement, duplicate and loss windows, request timeouts, non-durable scheduling, shutdown, and the outbox/inbox boundary.
- Added an executable cross-language failure matrix for producer ambiguity, process crashes, retry, failed-message preservation, consume-and-produce consistency, requests, shutdown, overload, and scheduling.
- Corrected RabbitMQ recovery guidance to distinguish automatic connection recovery from publish confirmation and the differing initial-connect behavior of the C# and Java clients.
- Enabled RabbitMQ publisher confirmations in both clients, persistent Java messages, mandatory directed-queue and skipped-message routing, and confirmed Java request publication.
- Changed RabbitMQ receive settlement so handler or compatibility-copy failures without a confirmed error move are negatively acknowledged for redelivery rather than acknowledged and lost.
- Required RabbitMQ routing for error, fault, and skipped compatibility exchanges so a deleted or unbound preservation destination fails visibly before the source can settle.
- Made RabbitMQ receivers cancel new delivery before waiting for active callbacks to settle during graceful shutdown in both C# and Java.
- Added portable per-endpoint concurrent-message limits, independently of broker prefetch, mapped to RabbitMQ handler permits and Azure processor concurrency in C# and Java.
- Added timed bus shutdown APIs with an explicit `BusStopTimeoutException`; RabbitMQ aborts timed-out receive channels so unsettled work remains redeliverable, while Azure initiates processor teardown.
- Added RabbitMQ 4.1.8 broker-backed forced-stop gates in C# and Java, proving bounded return and same-identity redelivery to a replacement connection; also closed a C# deadline hole while consumer cancellation or channel abort is still completing.
- Added matching RabbitMQ saturation gates that prove endpoint concurrency and prefetch keep excess work at the broker; changed the C# receive callback path so live handlers can reach the configured concurrency without losing tracked settlement or shutdown draining.
- Added the BSON projects to NuGet and Maven release workflows, artifact verification, Maven Central bundling, staged package consumers, and the public artifact catalog.
- Added an optional .NET MassTransit BSON envelope package with serializer/deserializer factories, Base64 body handling, configurable Newtonsoft BSON settings, and no dependency from the default JSON runtime.
- Added the corresponding optional Java BSON module with application `ObjectMapper` payload mapping, .NET GUID byte-order normalization, Base64 bodies, and bidirectional C#↔Java fixtures.
- Verified the .NET BSON adapter in both directions against MassTransit 8.5.1's own Newtonsoft BSON serializer and envelope contracts.
- Documented optional BSON installation, symmetric C#/Java factory registration, migration-only deserializer registration, and the initial managed/JVM capability boundary.
- Added a .NET JSON serialization comparison matrix covering reflective and source-generated metadata for MassTransit envelopes and raw payloads, including throughput and allocation measurements.
- Documented source-generated JSON as a distinct .NET managed and NativeAOT mode in the repository and public AOT guides, including its native smoke proof and measurement boundaries.
- Split AOT guidance and benchmark evidence by platform, distinguishing .NET NativeAOT from Java GraalVM Native Image and linking to each platform's official compatibility guidance.
- Reframed native performance as an optimization ladder within each application platform rather than a C#-versus-Java selection, with separate metrics for throughput, startup, memory, allocation, size, and build time.
- Added application-supplied `JsonSerializerOptions`/source-generated metadata to the .NET JSON factories on send and receive, plus corresponding application `ObjectMapper` configuration in Java.
- Added MassTransit-shaped serializer registration and immutable inbound format selection in C# and Java, injected the resolver into broker transports, and moved raw dispatch metadata out of the portable serializer/deserializer contracts.
- Added corresponding whole-format deserializer and serializer-factory contracts in C# and Java, with matching MassTransit-envelope, Raw JSON, and NServiceBus JSON implementations.
- Aligned C# and Java outbound serializer contracts with MassTransit's message-body model, added corresponding byte-array body implementations, and moved transport byte materialization behind that boundary.
- Proposed a bidirectional serialization registry that separates envelope protocols from application payload metadata, defines source-generated JSON and strict AOT boundaries, and scopes BSON to an optional cross-language MassTransit compatibility profile.

## 0.1.0-preview.5 - 2026-08-28

- Reworked the website concepts area into concise technical pages for contracts, intent, receive endpoints, topology, dispatch, requests, and reliability, with prose stored separately as MDX and fenced samples rendered through Monaco.
- Rebuilt the landing-page hero around a responsive messaging diagram and promoted its cream, deep-green, mint, and coral palette into shared site-wide design tokens with corresponding dark-theme contrast.
- Defined consumer-method endpoint precedence consistently across C# and Java: fluent overrides method attributes, method attributes override class attributes, and explicit endpoints override conventions and formatters.
- Grouped all consumer-method bindings for one endpoint into a single receive transport, preserving multi-method dispatch in generated, reflection, and mediator paths.
- Added C# static-container fluent registration and retained method-name conventions for bare method attributes, including generated catalogs.
- Added automatic request-response semantics for C# `Task<T>`/`ValueTask<T>` and Java `CompletableFuture<T>`/`CompletionStage<T>` consumer methods in both reflection and generated dispatch.
- Added a preview-pinned .NET 11 NativeAOT smoke that suspends and resumes a Runtime Async consumer method through generated dispatch.
- Added an opt-in .NET 11 Runtime Async target for the core abstractions and mediator runtime while preserving .NET 10 as the default build and package target.
- Completed the Java bus-factory container integration path with explicit endpoint consumer mappings for RabbitMQ and Azure Service Bus, allowing `ConsumerFactory` to resolve application consumers without binding them into the bus's isolated provider, and documented async-safe scope ownership.

### NativeAOT registration

- Added the first .NET NativeAOT registration path: an incremental source generator now emits typed consumer catalogs, and consumer registration, broker endpoint configuration, retry configuration, and inbound consume-context construction avoid runtime generic reflection when using generated or explicit typed registration.
- Kept reflection-based consumer and assembly discovery as a supported convenience mode while annotating its dynamic-code and trimming requirements; generated catalogs provide the optimized NativeAOT alternative.
- Added a matching explicit Java consumer/message registration overload so manual and future generated catalogs share the same capability boundary without requiring Java to adopt Roslyn-style tooling.
- Added a framework-neutral Java JSR 269 processor that emits ordinary consumer catalogs and direct method invokers, plus a GraalVM Native Image mediator smoke test in Java CI.
- Added factory-based generated adapter activation on .NET so generated consumer methods execute in a BenchmarkDotNet NativeAOT child process without reflective constructor discovery.
- Added a dedicated .NET NativeAOT CI application that publishes and runs generated mediator dispatch, giving both clients an end-to-end native executable smoke test.
- Added service-provider serializer factories in .NET and Java, plus a Java deserializer factory, so AOT applications can construct custom serialization extensions without reflection.
- Added `ServiceCollection.createAot()` as a factory-only Java container and removed tracing-agent metadata from the GraalVM mediator smoke path; the conventional Guice-backed container remains available. No-argument service factories can bridge an existing Java container without exposing the MyServiceBus provider abstraction.
- Added reproducible BenchmarkDotNet and JMH harnesses. Local proof-of-concept results show lower typed-registration cost in both clients, while NativeAOT and GraalVM native steady-state dispatch still trail their JIT counterparts and remain optimization work.
- Clarified that reflection is an AOT reachability and trimming responsibility rather than an automatic blocker; generated catalogs reduce the preservation metadata and retained code required from the application.
- Consolidated the website's AOT proof, benchmark results, methodology, and remaining-work boundary on one page, while moving general consumer-method and reflection-discovery guidance out of the AOT narrative.
- Standardized every standalone website code sample on the read-only Monaco viewer with language-aware syntax support and accessible labels.

### Java adoption

- Clarified the two Java adoption paths: prefer the established MyServiceBus-first decorator style for new projects and the bus-factory boundary when integrating with an existing application's container.
- Added concrete Spring, Jakarta CDI, Dagger, and application-owned factory examples that keep the existing container responsible for consumer construction, injection, and lifetime management without connecting it to the included Guice implementation.
- Replaced the custom zero-argument Java service-factory contract with the JDK-standard `Supplier`, allowing `javax.inject.Provider`, `jakarta.inject.Provider`, Spring `ObjectProvider`, Dagger providers, and application factories to adapt through method references without selecting one DI namespace.
- Clarified that Java's service collection and provider contracts are the stable programming model: applications may use the included implementation, materialize the same registrations through another framework's adapter, or choose the direct bus-factory boundary. Documented the adapter mapping for singleton, per-message scoped, transient, cleanup, provider-aware factory, and multi-binding semantics.

### Attributed consumer methods

- Added `[Consumer]` declarations for static methods, instance methods, and classes containing eligible methods without requiring `IConsumer<T>`.
- Added message, consume-context, cancellation-token, and scoped service parameter binding with equivalent reflection discovery and generated typed adapters.
- Added class-level attributes and explicit `AddConsumerMethods<TConsumer>(...)` registration as alternatives for discovering and mapping method consumers without an `IConsumer` marker.
- Made grouped static methods on an attributed class the primary standalone-consumer shape, allowing several message methods to share one endpoint.
- Allowed `[Consumer("endpoint")]` on `IConsumer<T>` classes to override their endpoint mapping in reflection and generated catalogs without duplicate method registration.
- Documented declaration guidance based on consumer size and grouping, noting namespace-level functions only as a consideration for an external Raven integration.
- Confirmed method-level `[Consumer]` as a complete declaration without a class attribute and added optional type-filtered assembly discovery.
- Added a public platform-parity page that separates .NET runtime, C# generator, and Java runtime/tooling support.
- Added corresponding Java `@MessageConsumer` declarations, explicit reflection registration, endpoint overrides, parameter binding, service injection, direct generated invocation, and mediator dispatch without introducing classpath scanning or a mandatory framework.

### NServiceBus interoperability

- Separated neutral Raw JSON serialization from an explicit NServiceBus JSON compatibility profile in both C# and Java.
- Added NServiceBus message headers, intents, contract-identity overrides, case-insensitive inbound JSON, and RabbitMQ conventional endpoint routing in both clients.
- Added live RabbitMQ directed-send tests in both directions between NServiceBus and the C# and Java MyServiceBus clients, pinned to NServiceBus `10.2.8` and its RabbitMQ transport `11.2.1`.
- Added an isolated Aspire test stack with a real NServiceBus peer and a MyServiceBus peer configured for the NServiceBus profile, and documented the verified boundary without implying untested features.

### Runtime monitoring direction

- Published the optional inspection and monitoring client integrations as corresponding NuGet and Maven packages, with the collector and dashboard distributed independently as versioned multi-architecture container images.
- Added an end-to-end monitoring proof of concept with a central in-memory service, HTTP ingestion and query APIs, WebSocket invalidations, and a standalone Blazor dashboard orchestrated through Aspire.
- Added corresponding general-purpose immutable bus hooks for C# and Java; hook failures are isolated and the extension point is independent of the monitoring collector.
- Added optional C# and Java monitoring exporters that self-register metadata, emit heartbeats, and batch observations through bounded local queues without placing remote I/O in the messaging pipeline.
- Removed the sample applications' experimental embedded inspection endpoints and local dashboard state; both samples now export to the shared monitoring service.
- Added collector aggregation, lease tracking, batch deduplication, recent observations, and C#/Java hook and exporter coverage.
- Added automatic replica grouping, bounded resource labels, retry observations, per-application and per-instance windowed rates, consume latency, completeness indicators, observed message flow, and bounded real-time series queries.
- Expanded the Blazor prototype with label-grouped application views, replica load comparisons, live throughput graphs, and recent retry and failure detail driven by WebSocket invalidations with a polling fallback.
- Added expandable failed-message inspection for endpoint, retry, exception, correlation, conversation, and trace metadata while keeping payload and arbitrary-header capture out of scope.
- Validated the complete Aspire stack with live C# and Java traffic, fault observations, trace correlation, HTTP queries, WebSocket invalidations, and the Blazor dashboard; fixed endpoint discovery, exporter lifetime/draining, topology remapping, and Java timestamp interoperability defects found by that exercise.
- Added runtime-monitoring guides to the repository documentation and public documentation website, including the experimental MVP and production-readiness boundaries.
- Proposed a collector-style monitoring pipeline in which optional C# and Java hook handlers enqueue bus metadata, heartbeats, and bounded observation batches for export to a central monitoring service.
- Assigned instance registration, aggregation, flow analysis, query APIs, and all future persistence to the monitoring service while keeping client applications free of monitoring history.
- Defined the standalone Blazor dashboard as a consumer of the monitoring query API and aligned the vocabulary with MassTransit's monitoring, observability, observer, metrics, flow, and dashboard terminology.
- Kept OpenTelemetry collection separate and reserved optional dashboard providers for trace links and external telemetry queries.
- Scoped the implementation to MyServiceBus-specific hooks, export, aggregation, and query models while reusing existing infrastructure for telemetry, security, live updates, and persistence.
- Defined bounded exporter batching by interval, observation count, and payload size, with independent heartbeats, retry backoff, drop reporting, and a short shutdown flush.

### Azure Service Bus transport groundwork

- Defined the proposed Azure Service Bus transport profile, including initial capabilities, addressing, topology projection, message-property mapping, peek-lock settlement, compatibility error destinations, request/response, and the cross-language conformance boundary.
- Added a pinned Docker Compose emulator fixture with declarative queues, topics, forwarding subscriptions, health readiness, and structural validation for future C# and Java transport tests.
- Added corresponding experimental C# and Java Azure Service Bus adapters with MassTransit-familiar configuration, queue and topic addressing, profile-neutral topology projection, native message mapping, explicit peek-lock settlement, and pre-provisioned emulator mode.
- Added matching emulator-backed direct-delivery, publish/forwarding, and public factory-configuration tests, while reporting unimplemented request/response and temporary-endpoint behavior as unsupported.
- Added both adapters to the NuGet and Maven package, verification, release-bundle, and consumer-smoke surfaces.
- Aligned direct Java bus publication with C# by resolving the singleton transport endpoint directly while retaining send logging; scoped endpoint providers remain reserved for operations that carry a consumer or application scope.
- Added emulator-backed C#↔Java directed-send and publish conformance, plus matching retry recovery/exhaustion, `_error` and `_skipped` settlement, and endpoint-fault checks for both clients.
- Added corresponding Azure Service Bus request composition in C# and Java, including transport-produced temporary endpoint addresses, correlated responses and faults, pre-provisioned emulator mapping, and bidirectional C#↔Java request conformance.
- Added bidirectional Azure Service Bus conformance for MassTransit envelope metadata, application headers, and corresponding native broker properties.
- Added corresponding C# and Java Azure Service Bus competing-consumer conformance with duplicate-delivery detection.
- Added an opt-in cloud smoke gate for C# and Java consumption of messages sent by the pinned MassTransit Azure Service Bus transport.
- Added secret-free Azure CLI lifecycle orchestration, including failure-safe ephemeral namespace teardown, and live Standard-tier acceptance tests that prove C# and Java Create-mode topology provisioning, publication, forwarding, consumption, and cleanup.
- Extended the live gate with corresponding C# and Java correlated request/response scenarios that inspect native temporary response queues and verify their auto-delete configuration.
- Made the pinned MassTransit live-Azure gate self-provisioning and collision-free, and verified its messages are consumed by both the C# and Java MyServiceBus clients.
- Made per-message entity-name configuration authoritative for publication and transport-composed requests in both implementations, including corresponding RabbitMQ resolution, after live Azure exposed the previous default-name fallback.
- Added live Azure delivery-lock renewal coverage for C# and Java using handlers that outlive the entities' initial locks, with single-delivery and settlement verification.
- Defined bidirectional MassTransit interoperability and matching transport naming as promotion requirements for every supported broker profile, and published the experimental Azure Service Bus status and evidence on the documentation website.
- Aligned the default Azure Service Bus message-entity formatter with MassTransit in both clients, including namespace/package, nested-type, generic-type, and array conventions where the host type system exposes them, while keeping formatter configuration scoped to the transport.
- Added live bidirectional default-name Azure publication between MassTransit and both MyServiceBus clients, using corresponding C# and Java contract identities and public client APIs.
- Completed the live Azure directed-send matrix with public C# and Java MyServiceBus sends to MassTransit queues, complementing the verified reverse directions.
- Verified live correlated MassTransit responses to C# and Java MyServiceBus request clients through unique native Azure Service Bus response queues.
- Completed the live Azure request/response matrix with correlated C# and Java MyServiceBus responses to MassTransit request clients.
- Completed the live bidirectional Azure fault matrix between MassTransit and the C# and Java MyServiceBus request clients and services.
- Aligned automatic consumer endpoint naming with MassTransit across C# and Java and both broker transports, including consumer-type derivation and suffix trimming, and verified the resulting Azure queues, subscriptions, and companion entities live.
- Completed the Azure Service Bus promotion gate by verifying live C# and Java terminal failures preserve the original MassTransit request in `_error`, publish a correlated fault, and complete the source delivery; the documented initial profile is now a verified preview with explicit limitations.

### Documentation website

- Expanded the Core concepts guide around transport-neutral contracts, intent, endpoints, settlement, envelopes, and failure behavior, with publish-versus-send examples and inline RabbitMQ and Azure Service Bus mappings.
- Added practical guides for distributed-systems fundamentals, choosing asynchronous messaging, modeling communication before selecting a broker, and evaluating MyServiceBus as a community-driven preview alongside MassTransit and direct broker APIs.
- Added a focused public documentation website with a C#/Java switch for the introduction and getting-started examples.
- Curated the published information architecture around core messaging concepts, RabbitMQ, testing, and verified interoperability while keeping development documentation repository-only.
- Added an independently triggered GitHub Pages deployment workflow that does not restore, build, test, or release the .NET and Java projects.
- Added a browser-only light/dark theme switch that respects the visitor's system preference and remembers an explicit choice locally.
- Reworked the public Azure Service Bus page into an application-facing setup guide for provisioning, secret handling, C# and Java configuration, topology ownership, interoperability, and teardown while retaining maintainer conformance detail in the repository development docs.
- Added browser-side Google Analytics 4 measurement for the public documentation site.
- Made website deployment explicitly dispatched so release documentation can be published after its matching NuGet and Maven packages.

### Stable cross-language topology foundation

- Added corresponding versioned topology snapshots for C# and Java with stable identities, logical endpoint addresses, and canonical conformance fixtures.
- Added synchronized public snapshot-version constants and explicit additive/breaking evolution rules.
- Added corresponding RabbitMQ receive-topology projections that validate profile inputs before broker provisioning.
- Moved the C# and Java bus runtimes onto corresponding profile-neutral receive-endpoint transport topology contracts while retaining legacy transport overload adapters.
- Completed the topology stability gate with a prospective extension model for saga nodes, outbox policies, and materially different durable-broker projections.
- Made inspection consume the normalized topology snapshot and stopped inferring RabbitMQ-specific details that are not supplied by an authoritative transport projection.

### MVP API stabilization

- Added MassTransit-compatible conversation and initiator identifiers across C#, Java, local runtimes, and serialized envelopes.
- Aligned consumer-initiated publish cancellation inheritance across C# and Java while keeping arbitrary headers and outbound correlation explicit, matching MassTransit semantics.
- Exposed request and correlation identifiers to consumers, preserved request identifiers through responses, and isolated Java response matching by request identifier.
- Aligned C# and Java request timeout and caller-cancellation behavior, including deadline-free requests.
- Declared profile-neutral receive-endpoint topology as the supported transport extension point and deprecated legacy C# and Java receive-transport overloads without removing compatibility.
- Made Java cancellation APIs idiomatic with method-based accessors, tokenless context construction, and a standard `CancellationException` guard while retaining the shared cancellation-policy concept.

### MVP dependency hygiene

- Updated Aspire hosting, ASP.NET Core OpenAPI, and OpenTelemetry package families to patched releases so the resolved MVP application dependency graph is clear of known NuGet advisories.
- Updated the RabbitMQ Testcontainers dependency to resolve the patched SSH.NET release required by the release advisory gate.
- Made .NET CI fail restoration when NuGet reports a low, moderate, high, or critical package advisory.

### MVP packaging

- Defined the four supported `Sundstrom.MyServiceBus` .NET artifacts as explicit `0.1.0-preview.1` NuGet packages with repository, license, description, readme, and symbol metadata; all non-package projects are excluded by default.
- Defined seven foundational Java modules as `0.1.0-preview.1` Maven publications with source, Javadoc, license, project, developer, and source-control metadata; preview inspection and sample applications remain unpublished.
- Scoped Java production dependencies to the modules that own them so published POMs do not expose unrelated broker, serialization, dependency-injection, logging, or telemetry libraries.
- Added NuGet and Maven package construction to the regular .NET and Java CI workflows.
- Added a NuGet preview publication workflow using NuGet.org trusted publishing and short-lived GitHub OIDC credentials.
- Added NuGet package discovery, installation guidance, and a main-package version badge to the project README.
- Added signed Maven Central bundle publication through the Central Portal API, including automatic validation, release-status polling, and synchronized .NET/Java version checks.
- Added Maven Central artifact discovery and a coordinated tagged release procedure for keeping NuGet and Maven releases on the same commit.
- Published Java artifacts under the GitHub-verified `io.github.marinasundstrom.myservicebus` Maven group.
- Declared the sample application's fat-JAR inputs as task dependencies so the aggregate Gradle build remains valid under Gradle 9.

### Product and hosting boundaries

- Defined broker-backed, basic MassTransit replacement scenarios as the stable product scope; positioned mediator as deliberately local execution and explicitly kept multiple hosted buses outside the supported application model.
- Made cross-language mediator and in-memory harness stability the first implementation priority before additional broker transports.
- Fixed Java mediator publication to resolve scoped endpoint services inside an active message scope and enabled its consumer and handler delivery tests to match the existing C# scenarios.
- Preserved Java consume-context routing in scoped send-endpoint providers across asynchronous consumer continuations.
- Made mediator handler snapshots and in-memory harness registration and consumption observations safe under concurrent dispatch in both reference clients.
- Defined the portable pipeline and filter execution contract and added matching C# and Java conformance scenarios for wrapping, short-circuiting, failures, and cancellation propagation.
- Kept Java consumer scopes alive through asynchronous pipeline completion and deterministically closed scoped services afterward.
- Added explicit operation-scoped filter registration with constructor injection and asynchronous disposal in both reference clients.
- Added matching immutable pipeline and filter descriptors for validation and future inspection without exposing runtime middleware objects.
- Corrected Java publish filters to use `PublishContext` and verified matching publish-then-send-then-transport ordering in both clients.
- Verified matching mediator consume-filter wrapping and downstream-only retry re-entry in C# and Java.
- Verified matching mediator retry-exhaustion attempt counts, filter observations, and terminal failure propagation.
- Made Java fixed-delay retries react immediately to cancellation, matching C# behavior and preventing another attempt.
- Verified that mediator consumer failures are attempted once and propagate immediately when retry is not configured.
- Added the shared C# and Java mediator/in-memory conformance matrix, identifying verified behavior and the remaining stability gaps.
- Defined matching explicit, idempotent lifecycle behavior for the C# and Java in-memory test harnesses while keeping standalone mediators immediately usable.
- Defined the same stopped, started, restart, and failed-start recovery semantics for hosted C# and Java buses, including explicit rejection of outbound work while stopped.
- Verified distinct dependency-injection scopes per consumer delivery in both in-memory harnesses and kept scoped resources alive through asynchronous completion and disposal.
- Aligned polymorphic mediator and in-memory dispatch so concrete messages reach concrete, interface, and non-root base contracts once in both clients.

## 2026-03-24 to 2026-03-19

### Aspire, runtime modernization, and parity cleanup

- Added Aspire-based local orchestration work, including RabbitMQ configuration and shared service defaults.
- Upgraded the .NET stack to .NET 10.
- Reworked telemetry setup and brought logging behavior closer to parity between C# and Java.
- Refactored message conventions and serialization, including fixes for raw message serialization.
- Updated sample scenarios to keep the C# and Java experiences aligned.
- Removed use of the CheckedExceptions analyzer as the Java implementation matured.

## 2025-12-16 to 2025-10-30

### Developer experience and hosting direction

- Added `AspireApp`, establishing the direction for orchestrated local development.
- Expanded top-level documentation, including README updates, Java FAQ material, and feature walkthrough improvements.
- Continued tightening the onboarding story for both languages without introducing a large new feature wave.

## 2025-09-10 to 2025-09-09

### Scheduling, bus factory cleanup, and logging ergonomics

- Added message scheduling support and follow-up test tolerance fixes in Java.
- Refined the bus factory surface, including a more self-contained factory model and Java API alignment.
- Renamed `IScopedClientFactory` to `IRequestClientFactory` to better reflect intent.
- Added consumer factory configuration and improved service collection integration patterns.
- Introduced default console logging across the bus and added Java logging builder support.
- Moved the Gradle build to the repository root and improved related documentation.

## 2025-09-08 to 2025-09-07

### Reliability, topology, formatting, and observability

- Strengthened RabbitMQ failure handling with fault queues, skipped queues, requeue behavior, delivery acknowledgement fixes, and health checks.
- Replaced naming conventions with formatter-based customization, including message entity name formatters.
- Added per-endpoint serializer configuration and anonymous message support in Java.
- Allowed multiple consumers per queue or per message type and tightened duplicate registration handling.
- Added OpenTelemetry instrumentation and expanded the logging abstractions and documentation.
- Added and refined architecture, pipeline, exception-handling, and portability documentation to support the larger design direction.

## 2025-09-06 to 2025-09-05

### Build, testing, documentation, and cross-language governance

- Migrated the Java build to Gradle and then improved Gradle usage, properties, and repository layout.
- Added CI workflows for .NET and Java, plus markdown-only workflow skipping and manual workflow dispatch support.
- Formalized project guidance around cross-language parity, testing expectations, API visibility, and error-handling strategy.
- Expanded the documentation set substantially with development guides, architecture notes, migration guidance, parity checklists, and testing guidance.
- Added OpenTelemetry instrumentation and made retries opt-in across C# and Java.
- Improved serializer, header, error transport, and envelope behavior to better match MassTransit semantics.

## 2025-09-04 to 2025-09-02

### Request/response, DI, transport abstraction, and test harnesses

- Added scoped request client factories in both C# and Java and expanded request/response handling, including fault responses and temporary reply endpoints.
- Added RabbitMQ bus configurators and refactored transport-specific configuration around a more transport-agnostic core.
- Built out dependency injection support, including scoped services, send endpoint providers, Guice integration, and host/container-based registration.
- Added in-memory mediator transports and test harnesses for both .NET and Java, with broader consumer and fault-handling coverage.
- Introduced pipeline filters, retry support, configurable serializers, and topology registry work in Java.
- Expanded quick-start and feature walkthrough material to keep the new abstractions usable.

## 2025-09-01

### First major parity push

- Established the initial cross-language structure for C# and Java under a shared MyServiceBus model.
- Added in-memory mediator transports, endpoint configuration, fault handling, retry filters, batch support, and consumer startup behavior.
- Documented shared messaging concepts, Java capabilities, exception-handling expectations, and repository contributor instructions.
- Added AGENTS guidance for the repository and for the Java subtree to reinforce parity and documentation discipline.

## 2025-07-24 to 2025-07-18

### Analyzer and dependency maintenance

- Updated the CheckedExceptions-related packages and settings during the period when checked-exception guidance was still part of the Java workflow.
- Added unit tests for dependency injection and reorganized supporting code.

## 2025-04-13 to 2025-04-04

### Project foundation and first usable clients

- Created the repository, initial .NET solution, and Java projects.
- Established the core messaging API shape, topology concepts, and host configuration direction.
- Built the first working C# and Java client prototypes.
- Added early Java dependency injection work, consumer handling, and scoped dependency fixes.
- Introduced request/response support in C#, including `GenericRequestClient`, cancellation, timeout handling, and request client tests.
- Added initial README and setup documentation to make the project runnable.

## Maintenance policy

Keep this file updated for significant changes. Prefer adding dated entries that summarize the main themes of a change set instead of listing every commit.
# Unreleased

- Added an optional cross-language runtime-monitoring MVP with general-purpose hooks, bounded exporters, a central in-memory collector, real-time metrics and flow queries, failure inspection, replica grouping, and a themed standalone Blazor dashboard.
- Added sanitized light and dark monitoring-dashboard screenshots to the runtime-monitoring documentation and website.
- Audited the public walkthrough and sample documentation, corrected stale Java and Aspire commands, fixed preview inspection routes and broken links, and aligned product and compatibility wording with the broker-backed MVP boundary.
- Fixed the Aspire interoperability sample by aligning Aspire package versions, supervising the Java Gradle task, using dynamic external endpoints, and injecting the orchestrated RabbitMQ endpoint into every client.
- Deferred C# bus construction until hosted post-build configuration is applied, allowing Aspire's dynamically assigned RabbitMQ endpoint to take effect; also made the Java HTTP target dynamic and selected explicit-bucket metrics where supported.
- Added the existing MassTransit sample as an Aspire resource on the shared broker, with health endpoints and OpenTelemetry, so local orchestration demonstrates live C#, Java, and MassTransit interoperability.
- Declared and CI-checked the MVP runtime and interoperability baseline, including exact .NET SDK, RabbitMQ, MassTransit, Gradle, and client-library versions plus the preview support window.
- Added clean C# and Java consumer smoke projects that restore and run exclusively from the staged NuGet and Maven publications.
- Added CI package verification for the four preview NuGet packages and seven Maven publications, validating exact artifact sets plus package identity, licensing, repository, symbols, sources, and Javadocs.
- Completed the mediator and in-memory stability matrix with matching directed-send and publish fan-out scenarios, added the missing Java local APIs, and fixed duplicate C# consumer delivery by sharing one receive transport per logical endpoint.
- Added deterministic C# and Java scheduling conformance for both publish and directed send using injectable manual job schedulers, including cancellation without wall-clock sleeps and an explicit absence of same-time ordering guarantees.
- Added matching eventual consumed-type observations to the C# and Java in-memory harnesses with explicit timeouts, successful-consumer-completion cardinality, and idiomatic cancellation behavior.
- Aligned C# and Java local multiple-consumer dispatch so every matched consumer is attempted independently, dispatch waits for all deliveries, failures propagate without suppressing sibling consumers, and no inter-consumer ordering is promised.
- Added sample-app dashboard endpoints in the .NET and Java `TestApp` projects under `/dashboard/v1/*`, exposing stable JSON snapshots for bus overview, messages, consumers, and topology without committing those contracts to the shared libraries yet.
- Split the programmatic inspection surface into first-party addon projects for .NET and Java, keeping the sample inspection endpoints working while removing the core bus packages' direct dependency on inspection registration.
- Documented the long-term architecture and phased roadmap, including explicit compatibility levels, capability-aware transport profiles, event-stream and SignalR integration boundaries, cross-language conformance, and the optional inspection, monitoring, and dashboard plane.
- Added shared versioned message, request, and fault fixtures with C# and Java validation, plus Testcontainers-backed RabbitMQ transport round-trip tests as the first executable compatibility baseline.
- Added bidirectional C#↔Java RabbitMQ interoperability tests, a dedicated CI job, and configurable AMQP ports so normal client configuration works with dynamically mapped Testcontainers endpoints.
- Extended the RabbitMQ conformance matrix with verified C#↔MassTransit and Java↔MassTransit envelope delivery in both directions.
- Added correlated C#↔MassTransit request/response conformance and aligned C# and Java request envelopes on explicit request identifiers.
- Completed the Java↔MassTransit request/response matrix, aligned temporary RabbitMQ endpoint addressing, and documented MyServiceBus as a focused interoperable alternative rather than an enterprise feature-parity competitor.
- Completed bidirectional C# and Java fault-response conformance with MassTransit, including canonical generic fault URNs, correlated routing, strict response-type discrimination, and MassTransit fault field names.
- Added live RabbitMQ conformance coverage for C# and Java retry exhaustion and MassTransit-readable `_error` and `_skipped` queue delivery.
- Introduced matching versioned transport capability descriptors for C# and Java, with RabbitMQ and in-memory profiles using `native`, `emulated`, and `unsupported` classifications.
- Added opt-in startup capability requirements in both clients, including the ability to require native support and clear failures before receive transports start.
- Moved publish and temporary response address production behind transport factories, removing hard-coded RabbitMQ addresses from the C# request client and configured-host assumptions from Java RabbitMQ envelopes.
- Routed bus-level and consume-context publication through transport-provided address producers in both clients, keeping broker URI structure out of portable publish behavior.
- Defined cross-language conceptual parity as recognizable counterpart abstractions with idiomatic platform APIs and code organization, explicitly rejecting mechanical namespace/package and source translation.
- Moved error and fault address production behind corresponding C# and Java transport-factory methods, eliminating portable-core and RabbitMQ receive-path assumptions about broker hostnames.
- Replaced Java convenience-context RabbitMQ path inference with transport-neutral logical addresses and added matching logical `exchange:`/`queue:` resolution to the Java RabbitMQ adapter.
- Marked the transport-capability foundation complete and revised the new-transport guide so terminal delivery, addressing, capabilities, and conformance are profile-driven rather than RabbitMQ-shaped.
- Added Testcontainers-backed C# and Java directed-send conformance to MassTransit RabbitMQ receive endpoints, separating queue-address evidence from publish interoperability.
- Completed the RabbitMQ directed-send matrix with MassTransit-to-C#, MassTransit-to-Java, and bidirectional C#↔Java queue-address delivery.
- Defined a normalized, queryable cross-language topology model as a stability gate before inspection, dashboards, sagas, outbox support, and additional transports.
- Added matching versioned topology snapshot APIs in C# and Java with deterministic message, endpoint, consumer, and binding identities, logical addresses, and immutable Java views.
- Added corresponding receive-endpoint definitions to both topology registries so snapshots query normalized endpoint intent instead of embedding durability defaults in snapshot builders.
