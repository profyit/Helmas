# Field Event Management — system architecture

Find related guides and engineering rules in the [documentation index](DOCUMENTATION_INDEX.md).

Field Event Management turns external reports into auditable field work. Dispatchers assign and
coordinate events; technicians perform the work. Live updates, a persistent inbox and browser push
keep both roles informed.

This document describes responsibilities, contracts, data ownership and runtime flows. Durable
verification belongs to the [quality review](QUALITY_REVIEW.md) and changelog; optional execution
plans remain local. Setup and operating commands belong to the [application setup guide](APPLICATION_SETUP.md).

## Architecture at a glance

| Component                 | Responsibility                                                  | Durable state                                          |
| ------------------------- | --------------------------------------------------------------- | ------------------------------------------------------ |
| **Agent — .NET 10**       | Authenticate sources; accept and deliver reports reliably       | Agent database queue and acceptance receipts           |
| **Backend — .NET 10**     | Identity, authorization, workflows and notifications            | SQL Server business, identity and delivery records     |
| **Angular 22 client**     | Role workspaces, account screens, inbox and browser integration | Non-sensitive theme preference and versioned app shell |
| **Nginx static host**     | Serve the independent Angular build over HTTPS                  | Static build artifacts                                 |
| **Browser push provider** | Carry encrypted Web Push messages                               | Provider-managed infrastructure                        |

The Backend is a single-instance modular monolith organized by vertical slices. The independently
deployable Agent continues durable intake during Backend process outages while its SQL database is
available. SQL Server is business truth; a separate Agent database is the intake/delivery ledger.
Angular holds authorized snapshots without a local
authoritative business store.

The Windows standalone presentation package is an isolated POC alternative: Backend uses
`SqliteAppDbContext` and separate SQLite migrations, and serves the compiled Angular client.
Agent also selects its own SQLite queue in this POC. Files live in the extracted package's `data` directory;
SQL Server remains the default for native development and Docker. The diagrams below describe
that default deployment. See [standalone instructions](../scripts/windows-standalone/WINDOWS_START.md).

Diagrams below use [standalone SVG illustrations](diagrams/DIAGRAM_LIBRARY.md) with titles
and reading guides. Open an illustration for its full-size view; expand **View editable Mermaid
source** to inspect or edit the underlying diagram.

### Contents

1. [System context](#1-system-context)
2. [Deployment and repository boundaries](#2-deployment-and-repository-boundaries)
3. [Backend architecture and API](#3-backend-architecture-and-api)
4. [Agent intake and delivery](#4-agent-intake-and-delivery)
5. [Business workflow](#5-business-workflow)
6. [Data model and persistence](#6-data-model-and-persistence)
7. [Identity and security](#7-identity-and-security)
8. [Notification architecture](#8-notification-architecture)
9. [Angular application](#9-angular-application)
10. [Failure and recovery](#10-failure-and-recovery)
11. [Extension boundaries](#11-extension-boundaries)
12. [Architecture decisions](#12-architecture-decisions)

**Agent architecture comparison:**
[Store and forward](#alternative-a-independent-agent-with-local-durable-queue) ·
[Synchronous relay](#alternative-b-synchronous-agent-without-local-storage) ·
[Broker and consumers](#alternative-c-stateless-ingress-with-durable-broker-and-consumers)

---

## 1. System context

[![System context](diagrams/system/system-context.svg)](diagrams/system/system-context.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Source[External system or report]
    Agent[Agent: authenticated intake]
    Queue[(Agent database queue)]
    Backend[Backend: business and identity API]
    SQL[(SQL Server)]
    Browser[Angular in browser]
    Static[Nginx static host]
    Push[Browser push provider]
    Source -->|HTTPS and source API key| Agent
    Agent <--> Queue
    Agent -->|REST or HTTP/2 gRPC; machine JWT| Backend
    Backend <--> SQL
    Static -->|HTTPS app shell| Browser
    Browser -->|OIDC and authorized REST| Backend
    Backend -->|SignalR notices and invalidations| Browser
    Backend -->|Encrypted Web Push| Push
    Push -->|Service worker| Browser
    classDef app fill:#dbeafe,stroke:#2563eb,color:#172554
    classDef store fill:#fef3c7,stroke:#b45309,color:#451a03
    classDef external fill:#ede9fe,stroke:#7c3aed,color:#2e1065
    classDef central fill:#dcfce7,stroke:#16a34a,color:#14532d
    class Agent,Static,Browser app
    class Queue,SQL store
    class Source,Push external
    class Backend central
```

</details>

REST is the working source ingress. Exactly one configured internal transport, REST or gRPC,
forwards accepted events. MQTT/AMQP adapters are skeletons; offline technician synchronization is a
future design.

### When requests use the Agent or call Backend directly

External sources report new events through the Agent. Angular calls Backend directly for user
authentication, business queries, workflow commands and live updates.

| Case                                                               | Communication path                             |
| ------------------------------------------------------------------ | ---------------------------------------------- |
| Sensor or external system submits a new event                      | Source → **Agent** → Backend → SQL Server      |
| User signs in                                                      | Angular → **Backend Identity/OpenIddict APIs** |
| Load events, history, technician status or inbox                   | Angular → **Backend**                          |
| Assign/reassign, change status, add comments or request assignment | Angular → **Backend**                          |
| Receive live updates                                               | **Backend** → Angular through SignalR          |

The Agent owns source authentication, durable intake and reliable forwarding. Its Agent database queue
allows external reporting to continue during a Backend outage, within local storage and capacity
limits. Source acceptance confirms that local commit; subsequent delivery to Backend is separate.

Backend owns user authorization, business rules, event state, history and notifications. Angular
therefore uses its authenticated APIs for those operations. User workflow commands require Backend
availability and are not buffered in the Agent queue. Browser push uses the separate Backend → push
provider → browser/service-worker path described in the notification architecture.

Direct browser access to Backend does not grant ingestion access: the Backend ingestion endpoints
require machine authentication and an enabled Agent/source grant. Human tokens authorize only the
appropriate user operations. The Agent is the external-event ingestion gateway; routing every
Angular request through it would add an API-gateway responsibility that the current implementation
does not have.

### Three different acknowledgements

| Acknowledgement           | Guarantee                                                | Boundary                                  |
| ------------------------- | -------------------------------------------------------- | ----------------------------------------- |
| Agent `202 Accepted`      | Payload and receipt committed to Agent database          | Does not mean Backend ingestion           |
| Backend ingestion receipt | Event, audit, inbox and outbox committed to SQL Server   | Does not mean browser receipt             |
| Notification ACK          | An authenticated client merged the notice into its inbox | Does not mean human reading or OS display |

Network delivery is at least once. Stable identities and durable receipts make business effects
idempotent; they do not make external delivery exactly once.

---

## 2. Deployment and repository boundaries

### Network topology and trust

[![Network topology and trust](diagrams/system/network-topology.svg)](diagrams/system/network-topology.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Browser[Browser]
    Client[Client HTTPS localhost:4200]
    PublicAPI[Backend HTTPS localhost:5001]
    PublicAgent[Agent HTTPS localhost:5002]
    subgraph Services[Compose service network]
        API[Backend service: backend:5001]
        Gateway[Agent service]
        DB[(SQL Server)]
        Local[(Persistent Agent database)]
    end
    Client -->|Static assets| Browser
    Browser -->|Direct REST, OIDC and SignalR| PublicAPI
    PublicAPI --> API
    PublicAgent --> Gateway
    Gateway -->|Trusted internal HTTPS| API
    Gateway <--> Local
    API -->|Encrypted SQL connection| DB
```

</details>

The client port is configurable, including local use of 4300. Nginx serves static assets and SPA
fallback; browser API calls go directly to the Backend origin. Native debugging preserves these
boundaries with Angular's HTTPS development server.

The fixed issuer is `https://localhost:5001/`. The Agent in Compose reaches that same authority at
`https://backend:5001`. Endpoint location does not change issuer identity. Certificates cover actual
hostnames with trusted CA stores and HTTP/2 ALPN for gRPC. SQL requires encrypted,
certificate-validated connections.

CORS uses exact configured SPA origins. WebSocket Origin is checked separately. OIDC
redirect/post-logout URIs are explicit. Certificate bypasses and wildcard credential origins are
outside the design.

ASP.NET middleware owns request security boundaries. `HubOriginMiddleware` checks hub origins
after CORS and before authentication. `BackendRequestLimitsMiddleware` selects ingestion/event
body limits separately from identity/account/push limits; the Agent uses
`SourceRequestLimitsMiddleware` for its source routes. Each body-limit middleware rejects an
oversized declared length and sets a writable `IHttpMaxRequestBodySizeFeature` so requests without
a declared length remain bounded by the server. Authentication and rate-limit ordering stays in
each host's composition root.

### Repository map

```text
Helmas/
├── .git/                              Git metadata
├── .github/                           Guidance, workflow and changelog
├── AGENTS.md                          Agent entry point
├── IMPLEMENTATION_PLAN.md              Optional local execution plan (ignored)
├── OFFLINE_IMPLEMENTATION_PLAN.md      Optional local offline plan (ignored)
├── FieldEventManagement.slnx           .NET hosts and tests
├── server/
│   ├── FieldEventManagement.Backend/   Business and identity host
│   ├── FieldEventManagement.Agent/     Durable source intake host
│   └── contracts/                     Wire source, protobuf and OpenAPI
├── client/                            field-event-management-client workspace
│   ├── src/app/                       Angular features and account screens
│   ├── e2e/                           Browser integration tests
│   ├── angular.json
│   ├── nginx.conf
│   └── Dockerfile
├── docs/                              Guides, architecture and diagrams
│   ├── ARCHITECTURE.md                 System design
│   ├── APPLICATION_SETUP.md            Setup and operation
│   ├── REPOSITORY_GUIDANCE.md          Agent working rules and guidance index
│   └── diagrams/                      SVG illustrations grouped by functionality
├── tests/                             Host-specific .NET test projects
└── compose.yaml                       Service orchestration
```

The two application projects have independent entry points, options and images; neither references
the other. `server/contracts/` owns linked/generated integration definitions, without becoming a
third application or shared domain entity model.

The Angular project/package is `field-event-management-client`. Its workspace lives directly in
`client/`, outside MSBuild and the .NET solution. The Backend neither builds nor hosts Angular.
Account UI is Angular without Razor or SPA middleware.

### Configuration and persistent resources

Hosts use standard appsettings, environment variants, environment variables and validated options.
Angular CLI environments contain public URLs, identity settings and client timing budgets. Secrets remain outside source/images. Exact
versions belong to package metadata, lock files and the
[dependency inventory](dependency-inventory.json).

| Resource               | Purpose                                               | Persistence requirement                  |
| ---------------------- | ----------------------------------------------------- | ---------------------------------------- |
| SQL Server data        | Business, identity, receipts, inbox and delivery work | Preserve authoritative state             |
| Agent SQL database     | Accepted work and replay protection                   | Preserve payloads and receipt tombstones |
| OpenIddict credentials | Token signing and protocol encryption                 | Preserve identity continuity             |
| Data Protection keys   | Cookie and stored push-capability protection          | Keep protected values readable           |
| VAPID key pair         | Application identity for push                         | Preserve subscription compatibility      |
| TLS keys/certificates  | Authenticate network endpoints                        | Rotate/restore with explicit trust       |

Keys serve different purposes. Named volumes preserve state. A one-shot permissions service
initializes ownership; application processes run as non-root.

---

## 3. Backend architecture and API

### Internal responsibilities

[![Backend responsibilities](diagrams/system/backend-responsibilities.svg)](diagrams/system/backend-responsibilities.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    HTTP[Carter REST endpoints]
    RPC[gRPC ingestion endpoint]
    Auth[Authentication and resource authorization]
    Ingest[Common ingestion service]
    Commands[Workflow coordinator and focused handlers]
    Queries[Authorized query projections]
    Domain[Pure Stateless lifecycle]
    EF[Scoped EF Core DbContext]
    DB[(SQL Server)]
    Workers[Outbox and push workers]
    HTTP --> Auth
    RPC --> Auth
    Auth --> Ingest
    Auth --> Commands
    Auth --> Queries
    Commands --> Domain
    Ingest --> EF
    Commands --> EF
    Queries --> EF
    EF --> DB
    Workers <--> DB
```

</details>

Adapters translate contracts. FluentValidation checks shape; application services enforce
authorization and data-dependent rules. Stateless owns synchronous transitions without
database/network callbacks. EF supplies transactions; generic repositories, a custom unit of work or
command bus would duplicate existing capabilities.

Each operation owns a scoped DbContext, never shared across parallel work. Cancellation flows
through SQL, HTTP and gRPC; external calls occur outside business transactions.

### API surface

The [OpenAPI contract](../server/contracts/backend-openapi.json) owns concrete REST schemas and
generated client operations.

| Surface                                                       | Access                       | Purpose                                                     |
| ------------------------------------------------------------- | ---------------------------- | ----------------------------------------------------------- |
| `POST /api/v1/ingestion/events`; gRPC `Ingestion.SubmitEvent` | Agent scope/source grant     | Durable normalized ingestion                                |
| `GET /api/v1/events`                                          | Role-filtered human          | Bounded list                                                |
| `GET /api/v1/events/summary`                                  | Role-filtered human          | Full filtered-set totals                                    |
| `GET /api/v1/events/{id}`, `/history`, `/comments`            | Current resource access      | Detail, audit and comments                                  |
| `POST /api/v1/events/{id}/commands`                           | Role/resource/command policy | Typed versioned mutation                                    |
| `GET /api/v1/available-events`                                | Technician                   | Minimal unassigned summaries                                |
| `GET /api/v1/assignment-requests`                             | Dispatcher or own requests   | Request tracking                                            |
| `GET /api/v1/technicians`                                     | Dispatcher                   | Enabled technicians, workload and presence                  |
| `GET /api/v1/notifications`                                   | Recipient                    | Own inbox                                                   |
| `POST /api/v1/notifications/{id}/ack`, `/read`                | Recipient                    | Separate receipt/read markers                               |
| `GET /api/v1/push/configuration`                              | Human                        | Public VAPID key and availability                           |
| `GET`, `POST /api/v1/push/subscriptions`; `DELETE .../{id}`   | Owner/current session        | Subscription management                                     |
| `/hubs/events`                                                | Human                        | SignalR notices and invalidations                           |
| OIDC/account endpoints                                        | Protocol/account policy      | Authorization, tokens and CSRF-protected account operations |

Lists default to 25 items, maximum 100, using no-tracking projections and stable sorting. The list
and summary APIs share an allowlisted server-filter contract; summary ignores paging/sorting,
reports `asOfUtc`, and excludes terminal events from active counts. The current client sends the
technician selection to these APIs; AG Grid column filters remain local to the loaded page. Separate
requests can observe concurrent changes rather than one shared snapshot.

Problem Details expose stable codes and trace correlation: `400` invalid input; `401` invalid
authentication; `403` forbidden role; `404` missing/inaccessible resource; `409`
version/lifecycle/identity conflict; `429` rate limit; `503` temporary capacity/ availability
failure. Errors exclude private payloads and stack traces.

### Workflow command contract

`SubmitEventCommand` selects a typed kind and carries `OperationId`, inputs and relevant
event/request versions. Unused fields are rejected. Safe result IDs and completion code identify
what committed; clients refresh authoritative current state.

[![Workflow command and replay](diagrams/events/workflow-command.svg)](diagrams/events/workflow-command.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    actor User
    participant UI as Angular
    participant API as Workflow API
    participant DB as SQL Server
    User->>UI: Confirm action
    UI->>API: Command, OperationId and expected versions
    API->>DB: Check current access and actor-scoped receipt
    alt Identical completed operation
        DB-->>API: Stored safe result
    else New operation
        API->>DB: Transaction, check versions and domain rules
        API->>DB: Event, audit, request/comment, receipt, inbox and outbox
        API->>DB: Commit
    end
    API-->>UI: Durable result
    UI->>API: Refresh authorized snapshots
```

</details>

Receipts use `(ActorUserId, OperationId)` and hash target, kind, inputs and expected versions.
Identical replay returns its result before rejecting its now-stale version, but only after current
access is checked. Changed input under the same ID conflicts. SQL rowversions fence
ownership/decisions, including comment-authorization races.

Stable IDs precede EF execution-strategy retries; fresh contexts and receipt reads resolve ambiguous
commits. An uncertain browser command retains its ID/input in memory, blocks new commands and
retries the same operation. Conflict refresh does not silently resubmit.

---

## 4. Agent intake and delivery

### Agent implementation alternatives and decision

The architectural decision is **where reports become durable, who retries them, and which components
can fail independently**. Changing the programming language does not change these boundaries. The
alternatives below compare three different arrangements against continuous intake, small messages,
Backend outages and a reproducible deployment. Only alternative A is implemented; B and C are
conceptual comparisons, without prototype or benchmark claims.

| Architecture                                                                                           | Durable acceptance boundary      | Retry owner                       | Decision                                                 |
| ------------------------------------------------------------------------------------------------------ | -------------------------------- | --------------------------------- | -------------------------------------------------------- |
| [A. Store and forward](#alternative-a-independent-agent-with-local-durable-queue)                      | Agent database commit            | Agent worker                      | Selected and implemented                                 |
| [B. Synchronous relay](#alternative-b-synchronous-agent-without-local-storage)                         | Backend SQL commit               | External source during outages    | Rejected for outage intake                               |
| [C. Broker and separate consumers](#alternative-c-stateless-ingress-with-durable-broker-and-consumers) | Confirmed durable broker publish | Broker/consumer delivery pipeline | Deferred until broker or scaling requirements justify it |

**Diagram key:** blue nodes are application responsibilities, amber cylinders are durable stores,
purple nodes are external sources, and green nodes are Backend responsibilities. Solid arrows carry
work; dashed arrows carry receipts or ACKs. Subgraphs show deployment boundaries. Every network hop
shown uses authenticated, encrypted communication; a local queue arrow is an in-process storage
operation.

---

#### Alternative A Independent Agent with local durable queue

**Selected architecture — implemented.** One independent Agent deployment owns HTTP intake, its
SQL Server queue and the hosted forwarding worker. The source's request completes after local commit;
delivery to the Backend happens separately.

[![Agent A / Store and forward](diagrams/ingestion/agent-store-and-forward.svg)](diagrams/ingestion/agent-store-and-forward.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Source["External source"]
    subgraph Agent["Agent deployment · independent of Backend"]
        direction LR
        Intake["HTTPS intake<br/>Authenticate and validate"]
        Queue[("Agent database<br/>Payload and receipt")]
        Worker["Hosted worker<br/>Lease, retry and recover"]
        Intake -->|Atomic local commit| Queue
        Queue -->|Claim due work| Worker
    end
    subgraph Central["Backend deployment"]
        direction LR
        Backend["Ingestion<br/>Grant and duplicate checks"]
        SQL[("SQL Server<br/>Event, audit and notification intent")]
        Backend -->|Business commit| SQL
    end
    Source -->|HTTPS and source key| Intake
    Intake -.->|202 after Agent database commit| Source
    Worker -->|HTTPS REST or gRPC and machine token| Backend
    Backend -.->|Receipt after SQL commit| Worker
    classDef app fill:#dbeafe,stroke:#2563eb,color:#172554
    classDef store fill:#fef3c7,stroke:#b45309,color:#451a03
    classDef external fill:#ede9fe,stroke:#7c3aed,color:#2e1065
    classDef central fill:#dcfce7,stroke:#16a34a,color:#14532d
    class Intake,Worker app
    class Queue,SQL store
    class Source external
    class Backend central
```

</details>

**Flow and responsibility.** Intake commits the canonical payload and receipt together before
returning `202`. A bounded Channel wakes the worker; database scans recover missed signals. The
worker sends outside the admission transaction and marks delivery complete only after validating the
Backend's durable receipt. The Backend owns business state, source grants, authorization and
notifications; the Agent never writes directly to the business SQL database.

**Failure behavior.** If Backend or SQL is unavailable, the Agent continues accepting within its
local capacity and retries delivery. An Agent restart recovers committed work from Agent database. A lost
Backend response can cause redelivery, so stable identities and Backend duplicate checks remain
necessary. Permanent or exhausted failures remain inspectable dead letters; finite retries do not
promise unbounded automatic delivery. Loss of the Agent's disk can lose undelivered data.

**Why selected.** This meets independent outage intake without requiring a broker service. The cost
is managing local storage, write contention, capacity, leases and recovery. Intake and delivery
share an Agent deployment and cannot be scaled independently in the current design. It fits this
bounded demo; it does not provide replicated queue storage or Agent high availability.

---

#### Alternative B Synchronous Agent without local storage

**Rejected architecture — conceptual only.** The Agent authenticates and forwards each request
immediately, holding the source request open until the Backend has committed. It owns no durable
backlog.

[![Agent B / Synchronous relay](diagrams/ingestion/agent-synchronous-relay.svg)](diagrams/ingestion/agent-synchronous-relay.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Source["External source<br/>Retains report until success"]
    subgraph Agent["Agent deployment · stateless relay"]
        Relay["HTTPS intake<br/>Authenticate, validate and forward"]
    end
    subgraph Central["Backend deployment"]
        direction LR
        Backend["Ingestion<br/>Grant and duplicate checks"]
        SQL[("SQL Server<br/>First durable copy")]
        Backend -->|Business commit| SQL
    end
    Source -->|HTTPS and source key| Relay
    Relay -->|HTTPS REST or gRPC and machine token| Backend
    Backend -.->|Receipt after SQL commit| Relay
    Relay -.->|Success only after Backend receipt| Source
    classDef app fill:#dbeafe,stroke:#2563eb,color:#172554
    classDef store fill:#fef3c7,stroke:#b45309,color:#451a03
    classDef external fill:#ede9fe,stroke:#7c3aed,color:#2e1065
    classDef central fill:#dcfce7,stroke:#16a34a,color:#14532d
    class Relay app
    class SQL store
    class Source external
    class Backend central
```

</details>

**Flow and responsibility.** The Agent owns protocol adaptation and authentication, but the source
must retain and retry every report until the Backend acknowledges it. A timeout has an uncertain
outcome: SQL may already contain the report, so the source must reuse its external identity and the
Backend must deduplicate.

**Failure behavior.** Backend or SQL unavailability prevents successful source acceptance. Agent
failure interrupts in-flight requests. Data survives these failures only if every source has its own
durable retry mechanism; acknowledging an in-memory report early would instead create a loss window.

**Why rejected.** This has fewer moving parts and no Agent storage maintenance, but transfers
durability to every external integration and couples intake availability to the Backend. It does not
meet the chosen requirement that the Agent accept durably during Backend outages. It would fit a
different contract where all sources already guarantee durable retry and can tolerate synchronous
Backend availability.

---

#### Alternative C Stateless ingress with durable broker and consumers

**Deferred architecture — conceptual only.** Split the Agent into a stateless intake gateway and
independently deployed consumers, with a durable broker between them. This comparison assumes
RabbitMQ with persistent messages, durable queues,
[publisher confirms and manual consumer ACKs](https://www.rabbitmq.com/docs/confirms). The
[queue durability and message persistence requirements](https://www.rabbitmq.com/docs/queues#durability)
are separate. This design does not assume that every MQTT configuration provides equivalent
persistence or acknowledgement semantics.

[![Agent C / Broker and consumers](diagrams/ingestion/agent-broker-consumers.svg)](diagrams/ingestion/agent-broker-consumers.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Source["External source"]
    subgraph IntakeDeployment["Ingress deployment · scales separately"]
        Gateway["HTTPS gateway<br/>Authenticate, validate and publish"]
    end
    subgraph BrokerDeployment["Broker deployment · separate availability boundary"]
        Broker[("Durable broker queue<br/>Persistent messages and confirms")]
    end
    subgraph DeliveryDeployment["Consumer deployment · scales separately"]
        Consumer["Forwarding consumers<br/>Retry and poison-message policy"]
    end
    subgraph Central["Backend deployment"]
        direction LR
        Backend["Ingestion<br/>Grant and duplicate checks"]
        SQL[("SQL Server<br/>Business commit")]
        Backend --> SQL
    end
    Source -->|HTTPS and source key| Gateway
    Gateway -->|Authenticated AMQP over TLS| Broker
    Broker -.->|Publisher confirmation| Gateway
    Gateway -.->|202 after durable confirmation| Source
    Broker -->|Delivery over authenticated TLS| Consumer
    Consumer -->|HTTPS and machine token| Backend
    Backend -.->|Receipt after SQL commit| Consumer
    Consumer -.->|ACK after Backend receipt| Broker
    classDef app fill:#dbeafe,stroke:#2563eb,color:#172554
    classDef store fill:#fef3c7,stroke:#b45309,color:#451a03
    classDef external fill:#ede9fe,stroke:#7c3aed,color:#2e1065
    classDef central fill:#dcfce7,stroke:#16a34a,color:#14532d
    class Gateway,Consumer app
    class Broker,SQL store
    class Source external
    class Backend central
```

</details>

**Flow and responsibility.** The gateway acknowledges the source only after a durable publish
confirmation. Consumers forward messages and ACK the broker only after the Backend's commit receipt.
The broker owns buffering and redelivery; the application still owns canonical identities, source
grants, bounded retries, poison-message handling and Backend idempotency. Broker routing must
prevent sources from supplying another source's trusted identity.

**Failure behavior.** Backend downtime accumulates work in the broker, subject to capacity. A
consumer crash before ACK permits redelivery even if SQL already committed. Broker unavailability
blocks new durable acceptance. Replicated storage could address a single broker node failure only
with an explicitly designed and verified queue/cluster policy; adding a broker alone does not
establish HA.

**Why deferred.** Independent scaling and a shared durable queue would be useful for multiple
ingress instances or existing broker-producing sources. For this scope they add a required service,
credentials, TLS/ACL management, monitoring and recovery procedures without an established need. The
repository's optional broker infrastructure and mapping skeletons do not implement this
gateway/consumer flow.

---

#### Decision summary and runtime choice

Choose **A** for independent durable intake with the smallest required deployment. Reject **B**
because source acceptance must continue during Backend outages. Revisit **C** when measured load,
multiple ingress deployments or a shared availability requirement justify a separately operated
broker and consumer tier.

The implementation language is a separate decision within A. ASP.NET Core HTTPS endpoints and a
hosted `BackgroundService` reuse the Backend's .NET runtime, C# contract source, validation and
configuration tooling while preserving separate processes. A Python implementation could use the
same architecture, but would add a runtime/package toolchain and a separate implementation of
canonical validation and hashing. No current source integration requires that ecosystem. This is a
maintenance rationale, without a claim that language choice changes durability.

---

### Transport and durability rationale

External HTTPS REST lets a source submit a small JSON report and receive an explicit durable
acceptance receipt without adopting a broker or protobuf client. The cost is a source retry
contract: callers retain a stable external event ID and retry uncertain outcomes. A new REST source
needs credentials and a Backend source grant; a future protocol adapter must map authenticated input
into the same `EventAdmission` owner rather than duplicate persistence or business logic.

Internal gRPC is the default for the two controlled .NET services because its protobuf contract
makes the delivery envelope explicit. HTTPS REST is implemented as a selectable alternative for
HTTP/JSON interoperability and inspection. Both use the same Backend ingestion policy and receipt
semantics. gRPC adds HTTP/2 and protobuf tooling requirements; REST adds JSON serialization and
contract mapping. Neither is selected on a measured performance advantage: these are small reports,
and correctness/recovery matter more than wire-size optimization. One transport is configured at a
time so failures follow one retry policy instead of triggering an implicit second delivery path.

The Agent uses a separate SQL Server database for durable receipts and work, rather than an
in-memory queue or a mandatory message broker. Intake depends on Agent SQL availability, while
Backend downtime leaves Agent intake available. The standalone presentation POC uses a local SQLite
file instead. Both require capacity planning, retained storage and backups. The bounded in-memory Channel is only a wakeup signal; Agent database receipts, leases and scans own
recovery. Delivery is at least once: if Backend commit succeeds but its response is lost, the Agent
retries the same identity and the Backend resolves the duplicate. Exhausted or permanent failures
remain available for operator inspection/replay.

Revisit the runtime choice when a concrete source integration requires a different ecosystem, and
the queue/topology choice when shared high availability or measured load exceeds a single Agent's
local storage model. Such changes need a new recovery and capacity design; they are not properties
supplied by the current skeletons.

### Durable admission

`POST /api/v1/source/events` authenticates `X-Api-Key`. Credential configuration selects SourceId;
payloads cannot impersonate another source. Digests, constant-time comparison and body/rate limits
protect admission. `POST /api/v1/source/auth` probes authentication without accepting work.

[![Durable admission](diagrams/ingestion/durable-admission.svg)](diagrams/ingestion/durable-admission.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant Source
    participant Agent
    participant Queue as Agent database
    participant Worker as Delivery worker
    participant Backend
    participant SQL as SQL Server
    Source->>Agent: Event with stable ExternalEventId
    Agent->>Agent: Authenticate, validate and canonicalize
    Agent->>Queue: Atomically insert receipt and payload
    Queue-->>Agent: Commit
    Agent-->>Source: 202 and acceptance receipt
    Agent-->>Worker: Best-effort bounded wakeup
    Worker->>Queue: Lease due payload
    Worker->>Backend: Stable MessageId and normalized contract
    Backend->>SQL: Commit event, audit, inbox and outbox
    Backend-->>Worker: Durable receipt
    Worker->>Queue: Mark delivered with lease fence
```

</details>

Only committed admission returns `202`. Matching duplicates return the original receipt even at full
capacity. Changed content under the same identity returns `409`; storage/capacity failure returns
`503` without acknowledging uncommitted work.

### Canonical identity and Backend ingestion

The REST v1 receipt preserves its published `created` and `alreadyAccepted` disposition tokens in
the shared `BackendReceipt` transport adapter. Application code uses the numeric
`IngestionReceiptDisposition` enum, and the protobuf adapter maps that classification explicitly to
gRPC's enum. Unknown REST tokens are rejected as invalid receipts. This compatibility boundary does
not turn domain classifications into strings or require a change to the existing REST schema.

| Identity                      | Purpose                                           |
| ----------------------------- | ------------------------------------------------- |
| `(SourceId, ExternalEventId)` | Source identity across retries                    |
| `MessageId`                   | Agent-to-Backend delivery identity                |
| SHA-256 canonical fingerprint | Detect changed content under an existing identity |

Shared v1 normalization and [canonical vectors](../server/contracts/canonical-v1-vectors.json) define
representation/validation. Timestamps require explicit offsets and at most millisecond precision.
Coordinates form a bounded pair with at most six decimals; priorities are the four defined values.
Edge whitespace is rejected without implicit Unicode normalization of source identifiers.

[![Canonical identity and ingestion](diagrams/ingestion/ingestion-identity.svg)](diagrams/ingestion/ingestion-identity.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TD
    Input[Normalized authenticated event] --> Grant{Agent has source grant?}
    Grant -->|No| Deny[Reject source access]
    Grant -->|Yes| Existing{Existing identity or MessageId?}
    Existing -->|Matching identity and fingerprint| Receipt[Return persisted receipt]
    Existing -->|Conflicting identity or content| Conflict[409 conflict]
    Existing -->|New| Tx[Transaction: New event, audit, inbox and outbox]
    Tx --> Commit[Commit before acknowledging]
    Commit --> Receipt
```

</details>

REST/gRPC call the same ingestion owner. SQL unique constraints settle concurrent duplicates; fresh
contexts read committed receipts after conflicts. New ingestion returns `201`, identical replay
`200`. The Agent validates the receipt instead of accepting any successful transport status as proof
of persistence.

### Queue recovery and policy

[![Queue recovery and delivery](diagrams/ingestion/queue-recovery.svg)](diagrams/ingestion/queue-recovery.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
stateDiagram-v2
    [*] --> Pending
    Pending --> Processing: Lease due work
    Processing --> Delivered: Valid receipt
    Processing --> Pending: Transient failure and retry delay
    Processing --> Pending: Expired lease recovery
    Processing --> DeadLetter: Permanent or exhausted failure
    DeadLetter --> Pending: Authorized replay
    Delivered --> [*]: Payload retention cleanup
```

</details>

Agent database is authoritative; a bounded Channel only wakes workers. Scanning recovers missed
wakeups/expired leases. Owner, expiry and concurrency fences reject stale completion. Short database
work is serialized with a transaction-owned SQL application lock; the SQLite POC uses immediate
transactions and WAL. Network delivery runs outside those transactions.

One selected transport sends outside transactions, without dual send/implicit fallback. The
single-flight machine-token cache renews before expiry and permits one renewal attempt after `401`.
Timeout, `408`, `429`, server/unavailable failures retry with bounded exponential backoff/jitter,
respecting `Retry-After`. Permanent/exhausted failures remain dead letters.

| Validated default                 | Value                      |
| --------------------------------- | -------------------------- |
| Concurrency / timeout             | 4 / 5 seconds              |
| Lease / scan                      | 30 seconds / 1 second      |
| Attempts / base delay / cap       | 20 / 1 second / 60 seconds |
| Outstanding rows / payload bytes  | 10,000 / 64 MiB            |
| Storage ceiling / free disk floor | 512 MiB / 128 MiB          |
| Intake body                       | 32 KiB                     |
| Delivered retention / cleanup     | 7 days / 5 minutes         |

[Agent settings](../server/FieldEventManagement.Agent/appsettings.json) own these values. Capacity
checks share admission's transaction. Cleanup preserves receipt tombstones for the demo lifetime.
Operator endpoints under `/api/v1/operations/queue` expose `/summary`, `/dead-letters` and
`/{id}/replay`, retaining original IDs and validation. Agent database and SQL Server do not share a
distributed transaction.

---

## 5. Business workflow

### Event lifecycle

[![Event lifecycle](diagrams/events/event-lifecycle.svg)](diagrams/events/event-lifecycle.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
stateDiagram-v2
    [*] --> New
    New --> Assigned : Assign
    New --> Cancelled : Cancel
    Assigned --> InProgress : Start
    Assigned --> Cancelled : Cancel
    InProgress --> Waiting : Wait
    InProgress --> Closed : Close
    InProgress --> Cancelled : Cancel
    Waiting --> InProgress : Resume
    Waiting --> Cancelled : Cancel
    Closed --> [*]
    Cancelled --> [*]
```

</details>

Dispatchers can perform the valid lifecycle transitions, including start, wait and resume;
technicians can start, wait and resume only their own assignment. Dispatchers alone assign,
reassign, close and cancel. Reassignment in Assigned/InProgress/Waiting preserves lifecycle state
while immediately transferring ownership. Closed/Cancelled are immutable. Priority and comments are
separate commands, not lifecycle transitions.

Priority values are Low, Normal, High and Critical. History records actor, UTC time, action and
relevant old/new state, assignee and priority. Comments are immutable; readable author names make
history understandable.

### Role boundaries

| Capability              | Dispatcher                                | Technician                  |
| ----------------------- | ----------------------------------------- | --------------------------- |
| Event list / totals     | All authorized events and full-set totals | Own assignments             |
| Detail/history/comments | All authorized events                     | Current assignment only     |
| Assign/reassign         | Enabled technician, including offline     | No self-assignment          |
| Start/wait/resume       | Valid lifecycle transitions               | Current assigned technician |
| Close/cancel/priority   | Dispatcher policy                         | Unavailable                 |
| Comment                 | Authorized active event                   | Own active assignment       |
| Unassigned work         | Full management                           | Minimal available summaries |
| Requests                | Review/approve/reject                     | Create/withdraw own request |
| Inbox/subscriptions     | Own records                               | Own records                 |

Server policy is authoritative; UI `allowedActions` is presentation guidance. Reassignment removes
old-owner access. Notification links are reauthorized/redacted and cannot grant event access.

### Assignment requests

[![Assignment requests](diagrams/events/assignment-requests.svg)](diagrams/events/assignment-requests.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    actor Technician
    actor Dispatcher
    participant API as Workflow API
    participant DB as SQL Server
    Technician->>API: Request New unassigned event
    API->>DB: Unique pending request and notification work
    Dispatcher->>API: Approve with event and request versions
    API->>DB: Transaction: check pending decision and ownership
    API->>DB: Assign, approve winner, reject competitors
    API->>DB: Audit, receipt, inbox and outbox, commit
    API-->>Dispatcher: Result and refresh
```

</details>

Requests are Pending/Approved/Rejected/Withdrawn. New unassigned events accept one pending request
per technician. Approval checks request/event versions. Direct assignment and cancellation also
resolve pending requests. Concurrent decisions have one winner; stale decisions conflict rather than
overwrite ownership.

---

## 6. Data model and persistence

The [database guide](DATABASE.md) explains each SQL Server/Agent database table's role, keys,
relationships, constraints, retention and physical columns. This section keeps the logical
relationship overview; the guide includes the Identity/OpenIddict and classification tables.

### Business relationship map

[![Business data relationships](diagrams/database/business-data-model.svg)](diagrams/database/business-data-model.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
erDiagram
    USERS o|--o{ EVENTS : assigned_to
    EVENT_SOURCES ||--o{ EVENTS : originates
    EVENT_SOURCES ||--o{ AGENT_SOURCE_GRANTS : authorizes
    EVENTS ||--o{ EVENT_HISTORY : audits
    EVENTS ||--o{ EVENT_COMMENTS : contains
    USERS ||--o{ EVENT_COMMENTS : authors
    EVENTS ||--o{ ASSIGNMENT_REQUESTS : receives
    USERS ||--o{ ASSIGNMENT_REQUESTS : requests
    USERS ||--o{ COMMAND_RECEIPTS : performs
    USERS ||--o{ USER_NOTIFICATIONS : receives
    EVENTS o|--o{ USER_NOTIFICATIONS : concerns
    COMMAND_RECEIPTS o|--o{ USER_NOTIFICATIONS : deduplicates
    USER_NOTIFICATIONS o|--o| OUTBOX_MESSAGES : schedules
    USERS ||--o{ PUSH_SUBSCRIPTIONS : owns
    PUSH_SUBSCRIPTIONS ||--o{ PUSH_SESSION_BINDINGS : eligible_via
    USERS ||--o{ PUSH_SESSION_BINDINGS : authenticates
    USER_NOTIFICATIONS ||--o{ NOTIFICATION_DELIVERIES : delivers
    PUSH_SUBSCRIPTIONS ||--o{ NOTIFICATION_DELIVERIES : targets
```

</details>

Identity/OpenIddict framework tables are omitted. Events can be unassigned; inbox items can omit
EventId. Live-invalidation outbox work needs no inbox item, whereas notification work references
one.

| Records                          | Core constraints                                                                     |
| -------------------------------- | ------------------------------------------------------------------------------------ |
| Events                           | UUID; unique MessageId and source/external pair; hash; nullable assignee; rowversion |
| EventHistory / EventComments     | Append-only, bounded text, stable timestamp/ID order                                 |
| AssignmentRequests               | Event/technician FKs; unique pending pair; decision metadata/version                 |
| CommandReceipts                  | Actor/operation key; alternate receipt ID; hash and safe result                      |
| EventSources / AgentSourceGrants | Enabled source; grant bound to OpenIddict application identity                       |
| UserNotifications                | Recipient; independent ACK/read; command/ingestion deduplication                     |
| OutboxMessages                   | Kind/stage, attempts/due time, ACK window, lease and concurrency token               |
| PushSubscriptions                | Single owner; unique endpoint hash; encrypted endpoint/keys                          |
| PushSessionBindings              | Subscription and validated session; revocation                                       |
| NotificationDeliveries           | Unique notice/subscription; independent lease/retry/outcome                          |

Finite classifications (status, priority, action, actor type, command kind, result code, request
status, notification kind, outbox work kind/stage and delivery stage) are seeded type tables keyed
by the numeric value. Fact rows reference them with restricted foreign keys, so SQL and reports join
`Code`/`DisplayName` for text while API responses carry only the number; the wording a user sees
stays in the client's label mapping.

Command notices deduplicate by receipt/recipient/kind, matching actor-scoped operation IDs.
Ingestion/legacy notices use a separate filtered operation/recipient/kind index. Different actors
choosing the same UUID must not create a false conflict.

SQL uses UTC `datetimeoffset` and ID tie-breakers. Rowversion is opaque bytes/Base64, not a
JavaScript number or lexically sortable version. Binary identifier collation matches canonical
identity. Domain FK deletion restrictions preserve audit history.

### Independent Agent schema

[![Agent queue and receipt schema](diagrams/database/agent-data-model.svg)](diagrams/database/agent-data-model.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
erDiagram
    INGESTION_RECEIPTS ||--o| QUEUED_EVENTS : preserves_identity_for
    INGESTION_RECEIPTS {
        string SourceId
        string ExternalEventId
        guid MessageId
        string Fingerprint
        datetime AcceptedAt
    }
    QUEUED_EVENTS {
        guid MessageId
        string Payload
        long PayloadBytes
        int Status
        int Attempts
        datetime NextAttemptAt
        string LeaseOwner
        datetime LeaseExpiresAt
        guid ConcurrencyToken
    }
```

</details>

A composite FK binds payload and receipt identity. Queue status and audit action are seeded type
tables referenced by restricted foreign keys, so operational queries join `Code`/`DisplayName` for
text while queue rows keep the numeric value. The SQL Agent uses binary identity comparison, UTC
ticks in bigint columns and an application-managed GUID concurrency token. The SQLite POC retains
its WAL store and independent migration history. Delivered payload cleanup leaves
receipts intact.

### Migrations and initialization

Each host owns standard EF migrations, snapshots and migration history. There is no custom migration
engine, runtime schema generation or `EnsureCreated`/migration mix. Startup migration defaults off;
Compose explicitly enables it for the demo. An awaited initializer applies migrations before serving
work and fails on an unusable schema. Backend initialization has a bounded budget/provider transient
retries and rejects system databases.

Separately opt-in seeding creates missing records while preserving passwords, disabled users and
client credentials. Existing Agent secret mismatch is an error; initialization never resets storage.
Production should deploy reviewed EF bundles or idempotent SQL with separate DDL credentials,
backups, expand/contract compatibility and forward correction. Migration locking does not eliminate
deployment risk.

---

## 7. Identity and security

### Human authentication

ASP.NET Identity owns users/roles; embedded OpenIddict supplies OAuth/OIDC and JWT validation.
Angular owns account views. Backend account APIs protect cookie-based credential submission and
logout with CSRF checks.

[![Human authentication](diagrams/authentication/human-authentication.svg)](diagrams/authentication/human-authentication.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    actor User
    participant SPA as Angular
    participant Identity as Backend Identity and OpenIddict
    participant API as Business API
    User->>SPA: Sign in
    SPA->>Identity: Authorization with state, nonce and S256 PKCE
    Identity-->>SPA: Angular sign-in route if needed
    User->>SPA: Credentials
    SPA->>Identity: CSRF-protected account sign-in
    Identity-->>SPA: Secure HttpOnly SSO cookie
    SPA->>Identity: Continue authorization
    Identity-->>SPA: Registered callback and single-use code
    SPA->>Identity: Code and PKCE verifier
    Identity-->>SPA: Access and rotating refresh tokens
    SPA->>API: Bearer token
    API->>API: Check user, authorization session and resource policy
    API-->>SPA: Authorized data
```

</details>

Access tokens last ten minutes; authorization sessions have a seven-day absolute limit. Serialized
refresh follows rotation/reuse policy. Tokens and private claims remain in memory. The OIDC library
uses sessionStorage only for redirect correlation, nonce and PKCE state, clearing it on
completion/cancellation. Reload reauthorizes through SSO. Its cookie is Secure, HttpOnly and
SameSite Lax.

The session identifier comes from a real OpenIddict authorization. APIs, live delivery and push
eligibility recheck authorization, enabled user and expiry; client-supplied `sid`/device labels are
not authority. Revocation blocks later refresh/access; in-flight work may complete. Hub token expiry
closes connections; reconnect uses current authentication and refreshed snapshots.

### Principal boundaries

| Principal      | Credential                   | Permission boundary                         |
| -------------- | ---------------------------- | ------------------------------------------- |
| Source         | API key digest               | Configured source identity and quota        |
| Agent          | Client credentials           | `events.ingest` and explicit source grants  |
| Queue operator | Separate operator credential | Queue inspection/replay                     |
| Human          | OIDC session and JWT         | Role, current session, resource and command |

The Agent never uses human credentials or refresh tokens. Trusted endpoint routing preserves the
fixed issuer and disables redirects. Frontend settings contain public values only. Credentials,
private bodies, token query strings and push endpoints are excluded from logs.

---

## 8. Notification architecture

The [fully exited Edge acceptance procedure](APPLICATION_SETUP.md#fully-exited-edge-acceptance-on-windows) uses
a retained isolated profile, real browser permission, native Windows process inventory and two
explicit human observation gates. Playwright cannot inspect a Windows toast after its browser has
exited; the test therefore separates automated process/inbox assertions from human receipt and
physical-click evidence. Native process inspection is scoped to test preconditions; it introduces no
application endpoint, custom runner or OS-policy modification. Closing Edge does not revoke a valid
push binding; explicit logout, expiry, disablement and other eligibility rules still apply.

### Durable intent and audiences

Business transactions create personal inbox items and separate live invalidations. The inbox
survives missed connections/provider failures. Generic hints request an authorized refresh without
granting access or necessarily creating personal push work.

| Change                                | Personal audience                           | Synchronization                           |
| ------------------------------------- | ------------------------------------------- | ----------------------------------------- |
| External event                        | Enabled dispatchers                         | Dispatch and available-work lists         |
| Assignment                            | Assigned technician                         | Dispatch/unassigned lists                 |
| Reassignment                          | New owner; generic removal to old owner     | Reauthorize old detail and affected lists |
| Technician transition/comment/request | Dispatchers                                 | Event/request views                       |
| Dispatcher change/comment             | Assignee as policy requires                 | Affected snapshots                        |
| Request decision                      | Requester/competing claimants as applicable | Request/availability lists                |
| Close/cancel                          | Relevant assignee/claimants                 | Totals, lists and detail                  |

Actor synchronization is distinct from personal notices. Available-work hints carry no event ID;
old-owner notices can omit EventId to avoid stale private links.

### Live delivery and ACK fallback

[![Live delivery and push fallback](diagrams/notifications/notification-fallback.svg)](diagrams/notifications/notification-fallback.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant Business as Business transaction
    participant DB as SQL Server
    participant Outbox as Outbox worker
    participant API as Notification API
    participant UI as Angular tabs
    participant Push as Push worker
    Business->>DB: Commit business, inbox and outbox
    Outbox->>DB: Claim with lease and concurrency fence
    alt Eligible authenticated connection
        Outbox->>DB: Persist ACK eligibility and deadline before send
        Outbox-->>UI: SignalR notice
        UI->>API: Refresh own inbox
        API-->>UI: Authoritative notice
        UI->>API: ACK after merge
        API->>DB: Record ACK
    else No eligible connection
        Outbox->>DB: Push pending immediately
    end
    Outbox->>DB: Check ACK or elapsed durable deadline
    alt Acknowledged
        Outbox->>DB: Complete without fallback
    else Unacknowledged
        Outbox->>DB: Atomically create unique per-subscription work
        Push->>DB: Lease delivery and recheck eligibility
        Push->>Push: Bounded external provider send
        Push->>DB: Record result with lease fence
    end
```

</details>

The default five-second ACK deadline commits before send. Early ACK is valid; send completion cannot
regress it; crash recovery uses the original deadline. One tab can ACK for the user. `ReadAt`
remains a separate explicit state.

SQL leases/rowversion fence completion. Fallback creates unique notice/subscription deliveries
atomically. External sends run outside transactions with independent per-device retries. `404`/`410`
disables expired endpoints; `429`/server failures retry under bounded policy and `Retry-After`;
permanent/exhausted errors terminate delivery.

Provider acceptance does not prove OS display or human reading. ACK/logout can race an in-flight
send; stable tags/IDs and idempotent merge reduce duplicate effects.

### Presence and subscription security

Presence tracks multiple connection IDs/user. Eligibility requires a current user, session and
token; five-second monitoring complements disconnect/expiry. The last eligible connection leaving
means offline. In-memory presence resets on restart and is neither distributed nor receipt proof.

[![Push subscription lifecycle](diagrams/notifications/push-subscription.svg)](diagrams/notifications/push-subscription.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TD
    Gesture[User chooses Enable] --> Permission{Browser grants permission?}
    Permission -->|No| Inbox[Inbox and live updates remain]
    Permission -->|Yes| Native[SwPush obtains native subscription]
    Native --> Enroll[Validate endpoint, owner and authorization session]
    Enroll --> Bound[Single-user endpoint with session bindings]
    Bound --> Eligible{Any valid binding remains?}
    Eligible -->|Yes| Send[Eligible for fallback]
    Eligible -->|No| Dormant[Exclude from delivery]
    Bound --> Logout[Logout revokes current binding and authorization]
    Logout --> Eligible
    Bound --> Disable[Explicit browser disable]
    Disable --> Cleanup[Remove owned bindings and allowed native subscription]
```

</details>

Enrollment requires a gesture. One endpoint has one owner and can bind multiple eligible sessions;
device IDs are labels. The default limit is ten active/user, validated to a ceiling of 100. Endpoint
and p256dh/auth secrets use persistent Data Protection; own-list metadata never exposes decrypted
capabilities.

Endpoints require HTTPS/443 and allowlisted provider DNS, without IP literals, userinfo or
fragments. Enrollment and actual socket connection reject private/special IPv4/IPv6 including
transition forms. Connections pin validated public addresses while preserving TLS hostname
verification; redirects/proxies are disabled. This blocks subscription-based SSRF and DNS rebinding.

Lib.Net.Http.WebPush provides VAPID/AES128GCM. Default timeout is five seconds and TTL 300 seconds.
Payloads contain generic text, a stable notice tag and Angular's supported
`navigateLastFocusedOrOpen` action targeting `/events/{eventId}`. The durable recipient notification
owns that event ID; titles, descriptions and other private event content are not sent in the payload.
Notifications with no event ID target `/notifications` as an inbox fallback. The service worker
opens/focuses the app; login preserves only an exact local `/events/{UUID}` or `/notifications`
destination through validated OIDC state. After authentication, the landing route selects the
dispatcher's or technician's event-detail URL. The Backend still checks current event access;
removed events or lost access show the existing unavailable message without exposing event content.

Logout revokes the real server session/binding before optional native cleanup, preserving other
eligible sessions/devices. `X-Push-Unsubscribe-Allowed` protects shared endpoints. Explicit disable
removes this browser's owned bindings, not other devices. Account switching requires explicit
enrollment, with fresh native subscription on ownership conflict. Expiry/change retires old
subscriptions and requests another gesture. Offline logout clears local credentials and reports
remote revocation as unconfirmed.

---

## 9. Angular application

### Feature ownership

| Area        | Experience                                               | Data boundary                          |
| ----------- | -------------------------------------------------------- | -------------------------------------- |
| Dispatcher  | Grid, totals, filters, assignment, requests and presence | Dispatcher queries/commands            |
| Technician  | Own grid/totals, available summaries and requests        | Assignment plus minimal available data |
| Detail      | History, comments and allowed actions                    | Rechecked event access                 |
| Inbox       | Notices, read markers and safe links                     | Current recipient                      |
| Preferences | Browser enable/disable and metadata                      | Current owner/session                  |
| Account     | Sign-in, callback and sign-out                           | OIDC and protected account APIs        |

Standalone OnPush components use Angular's default zoneless behavior. Each named component folder
contains external TS/HTML/SCSS; aliases are `@app`/`@environments`. Private writable signals expose
readonly state; RxJS owns cancellable asynchronous work and lifecycle cleanup. No private
feature/command cache persists locally.

Material/CDK owns controls/dialogs/accessibility; AG Grid Community owns the dispatcher grid;
Bootstrap is limited to grid layout. Native Material/AG Grid theme APIs share light/dark mode. Only
`field-events-theme` persists, with system preference fallback and safe operation when browser
storage is unavailable.

### Snapshot reconciliation

[![Snapshot reconciliation](diagrams/client/snapshot-reconciliation.svg)](diagrams/client/snapshot-reconciliation.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Route[Route or filter change] --> Fetch[Generated API query]
    Live[SignalR invalidation] --> Fetch
    Focus[Focus or reconnect] --> Fetch
    Command[Command result or conflict] --> Fetch
    Inbox[Inbox reconciliation] --> Fetch
    Fetch --> Cancel[Cancel superseded reads]
    Cancel --> Snapshot[Authorized server snapshot]
    Snapshot --> State[Readonly feature state]
    State --> View[Workspace or detail]
```

</details>

Listeners register before initial snapshots. Initial retry/native reconnect restore transport;
snapshots restore business truth. Generic hints do not inject private event records. `switchMap`
cancels stale reads; ID-based inbox merge deduplicates. Access loss clears old detail; logout clears
private owners and pending commands.

Typed Signal Forms serve command/account, selection and available-title search flows. Models and
schemas own validation; DOM select strings are converted to generated numeric enums at command/query
boundaries. Loading/empty/error/retry/conflict states are visible. Skip links, routed focus, grid
Enter and native dialog focus support keyboard navigation. Assignment preparation releases its
trigger via Material `beforeClosed` before restoration. Mobile views use bounded cards/layouts.

Event lists fetch bounded server pages with all states included by default. AG Grid column
filtering/sorting operates only on the loaded page; there is no server-side filter form, so local
grid filters do not change the twelve summary cards. Both role pages render those cards over their
own authorized scope. Separate list/summary reads can observe concurrent changes. Technician
presence/workload counts have their own page. Each row can
expand into a bounded active-event list using the existing `EventStore` and authorized event APIs
with `technicianId` and `EventStatusFilter.Active`. One row is expanded at a time; its store is
destroyed on collapse, technician switch or parent pagination. Live invalidations reconcile both
workload counts and the expanded assignments. Separate reads can observe concurrent changes. Event
links open dispatcher detail, which rechecks access. The dispatcher event filter also supports
inspection across terminal states.

OAuth setup and session initialization are memoized per injected OAuth client across the shell and guards, preserving
discovery endpoints for renewal. The authenticated session owns the live connection even outside
workspace routes. Confirmations retain the reviewed target/version and stop on component destruction;
successful comments preserve newer unsent drafts. Notification enrollment/revocation uses serializable
SQL transactions, and hosted storage loops handle exhausted EF retries while retaining durable work.

Backend OpenAPI 3.0 and strict numeric JSON feed a pinned standard OpenAPI Generator image.
`client/openapi-generator-config.json` owns Angular/enum/parameter generation settings. Generated
services/models are neither hand-edited nor duplicated as DTOs.

### Concurrency and recovery flows

Hosted storage workers classify SQL failures at their polling boundaries. EF Core owns database
retries; handled storage failures retain durable work and resume polling after the configured
interval. Shutdown cancellation stops the loop, while unrelated exceptions remain visible to the
host. Push revocation and enrollment coordinate using serializable SQL transactions. A returned
unsubscribe decision is a committed snapshot, not a reservation against later enrollment.

The client captures the event target/version before asynchronous confirmation. Pending dialog
subscriptions follow the component lifetime, and Backend checks the submitted version and current
access. Comment completion clears an unchanged submitted draft while preserving later edits.

#### Hosted storage recovery

EF Core owns database retries. Each worker handles SQL, update and retry-exhaustion exceptions at its storage boundary, logs the failure and waits before polling again. Unrelated exceptions propagate; shutdown cancellation exits the loop. Durable work remains in SQL.

[![Hosted storage recovery](diagrams/background-jobs/sql-retry-exhaustion.svg)](diagrams/background-jobs/sql-retry-exhaustion.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Poll[Hosted worker polls SQL] --> SQL[EF Core execution strategy]
    SQL -->|Successful iteration| Cadence[Continue worker polling cadence]
    Cadence --> Poll
    Wait[Wait configured interval] --> Poll
    SQL -->|Classified storage failure| Handle[Log storage failure and retain durable work]
    Handle --> Wait
    SQL -->|Unrelated exception| Fault[Propagate to host policy]
    Poll -->|Shutdown cancellation| Stop[Exit worker loop]
```

</details>

#### Push binding coordination

RevokeAsync runs inside the EF execution strategy, clears tracking on each attempt and holds binding/range locks through eligibility and disabling. EnrollAsync uses the same isolation. The unsubscribe response describes the committed decision; it cannot reserve the endpoint against future enrollment.

[![Push binding coordination](diagrams/notifications/push-enrollment-race.svg)](diagrams/notifications/push-enrollment-race.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Start[EF execution strategy] --> Reset[Clear tracking for this attempt]
    Reset --> Tx[Begin serializable transaction]
    Tx --> Revoke[Revoke matching session bindings]
    Revoke --> Eligible{Eligible binding remains?}
    Eligible -->|Yes| Keep[Keep subscription enabled; disallow unsubscribe]
    Eligible -->|No| Disable[Disable affected subscription]
    Keep --> Commit[Commit transaction and return decision]
    Disable --> Commit
    Enroll[Concurrent enrollment uses serializable isolation] -.->|Coordinates through SQL locks| Tx
```

</details>

#### Reviewed command targets

EventActions captures the target before opening Material dialogs. takeUntilDestroyed releases pending dialog subscriptions. A cancelled dialog or destroyed owner sends no command. Confirmed actions submit the captured ID and expectedVersion; Backend remains responsible for authorization and stale-version rejection.

[![Reviewed command targets](diagrams/client/dialog-version-race.svg)](diagrams/client/dialog-version-race.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Click[User opens an event action] --> Capture[Capture event ID and version]
    Capture --> Dialog[Open Material dialog]
    Dialog --> Wait[Await dialog result within owner lifetime]
    Live[Live detail refresh] -.->|Updates view; captured target stays unchanged| Wait
    Wait --> Check{Confirmed and owner alive?}
    Check -->|No| End[Send no command]
    Check -->|Yes| Submit[Send captured ID and version]
    Submit --> Backend[Backend checks access and version]
```

</details>

#### Pending comment drafts

Signal Forms keeps the editable draft. EventActions captures its submitted text, then awaits EventCommands. On success, commentModel.update compares the current text with that submitted value. Later edits survive; rejected or uncertain results retain the draft.

[![Pending comment drafts](diagrams/client/comment-draft-race.svg)](diagrams/client/comment-draft-race.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Edit[Edit Signal Forms comment draft] --> Capture[Capture submitted text]
    Capture --> Send[Await command result]
    New[User may edit the draft while waiting] -.-> Send
    Send --> Result{Command succeeded?}
    Result -->|No| Retain[Keep current draft]
    Result -->|Yes| Match{Current text equals submitted text?}
    Match -->|No| Retain
    Match -->|Yes| Clear[Clear unchanged draft]
```

</details>

### App-shell versions and caching

[![App-shell updates and caching](diagrams/client/app-shell-updates.svg)](diagrams/client/app-shell-updates.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant User
    participant Tab as Angular tab
    participant SW as Angular service worker
    participant Host as Static host
    Tab->>SW: Open or navigate app
    SW->>Host: Check ngsw.json
    Host-->>SW: Build manifest
    alt New build
        SW->>Host: Prefetch changed app-shell assets
        SW-->>Tab: VERSION_READY
        Tab-->>User: Offer reload
        User->>Tab: Choose reload
        Tab->>SW: Load complete new build
    else Same build
        SW-->>Tab: Continue current build
    end
```

</details>

App-shell assets prefetch; larger media can be lazy. Tabs retain a coherent build until reload,
avoiding mixed lazy chunks. Startup/unrecoverable handling offers recovery. `dataGroups` is empty:
private API, identity and token responses are not service-worker cached. An offline shell is not
offline domain sync. Nginx no-store policies protect `ngsw.json`, `ngsw-worker.js` and entry HTML
from staleness, alongside CSP/nosniff headers. API freshness uses authenticated snapshots.

---

## 10. Failure and recovery

| Failure/race                    | Response                                        | Remaining boundary                        |
| ------------------------------- | ----------------------------------------------- | ----------------------------------------- |
| Backend/SQL outage              | Retain/retry locally; full intake returns `503` | Finite Agent disk                         |
| Agent crash around admission    | No commit means no `202`; scan committed work   | Physical disk loss needs backup/HA        |
| Lost Backend receipt            | Replay identity; read persisted receipt         | Source retains external identity          |
| Uncertain command result        | Replay actor/operation receipt                  | Changed input needs deliberate new action |
| Concurrent ownership/decision   | Rowversion conflict                             | User refresh/review                       |
| Worker crash                    | Lease recovery/fenced completion                | External send may duplicate               |
| Browser misses live update      | Inbox/push and reconnect/focus refresh          | Presence proves no receipt                |
| Push denied/provider outage     | Independent retry/disable; inbox remains        | OS/browser controls display               |
| Revoked session                 | Recheck authorization/binding                   | In-flight work may finish                 |
| Invalid migration/configuration | Fail startup/readiness; preserve data           | Operator corrects cause                   |
| Optional broker down            | No effect on REST/gRPC                          | Skeleton cannot consume messages          |

Structured JSON logs carry W3C trace/correlation, source, MessageId/EventId, transport, attempt,
elapsed time and outcome without secrets/private bodies. Health checks separate liveness from
persistence/schema readiness. Agent backlog and Backend reachability are separate diagnostics so
upstream outage does not disable local intake.

Both server hosts use OpenTelemetry 1.21.0 for inbound HTTP and outbound HttpClient spans,
HTTP/runtime metrics and domain spans/meters. Backend instruments workflow commands, outbox
dispatch and push delivery; Agent instruments queue forwarding. Host-owned backlog gauges report
unfinished rows and stop reading before host disposal. Development exports spans/metrics to the
console. Setting `OTEL_EXPORTER_OTLP_ENDPOINT` enables OTLP traces, metrics and scoped logs;
otherwise no OTLP exporter is registered. Existing JSON console logging remains. Standard OTEL
resource variables override host service identity. Health requests retain metrics but omit spans.
Worker traces are independent of the original request because trace context is not stored in the
durable rows. Angular instrumentation, collector hosting and dashboards are outside this POC.
See [telemetry setup](APPLICATION_SETUP.md#opentelemetry-basic-poc).

Horizontal scaling requires shared presence/SignalR fan-out and reviewed concurrency/ capacity
policy. Production also needs backups/restoration, key rotation, alerting and retention/privacy
policy. There is no HA or protection against physical Agent disk loss, nor a universal push
guarantee when all browser processes are exited.

---

## 11. Extension boundaries

### Communication alternatives

| Approach      | Fit                             | Trade-off                                     |
| ------------- | ------------------------------- | --------------------------------------------- |
| External REST | Bounded authenticated admission | Explicit source retries                       |
| Internal gRPC | Typed HTTP/2 contract           | Trusted HTTP/2 TLS required                   |
| Internal REST | HTTP/OpenAPI interoperability   | JSON wire/serialization overhead              |
| MQTT          | Future sensor topic adapter     | ACLs, identity mapping and delivery semantics |
| AMQP/RabbitMQ | Future enterprise queue adapter | Broker operations, ACK and poison policy      |

MQTT/AMQP skeletons fail startup if enabled. The optional broker Compose profile supplies
infrastructure only. Future adapters must reuse canonical durable admission rather than create
another business pathway.

### Offline technician synchronization — future design

**Theoretical bonus only; not implemented.** The current worker caches application assets, while
`client/ngsw-config.json` keeps `dataGroups` empty. Event reads and commands currently require the
Backend. The existing command owner retains one uncertain request in memory; it is not a durable
offline queue. The following design proposes a future technician capability without changing that
implementation status.

[![Offline technician synchronization](diagrams/offline/offline-technician-design.svg)](diagrams/offline/offline-technician-design.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TD
    Download[Online authorized download] --> Cache[Partitioned event detail, history and comments]
    Cache --> Action[Offline technician action; show pending overlay]
    Action --> Pending[Atomic IndexedDB queue with stable operation ID]
    Pending --> Auth[Reconnect and authenticate the same user]
    Auth --> Sync[Refresh access and authoritative event state]
    Sync --> Submit[Replay uncertain requests unchanged; submit ready dependencies]
    Submit --> Result{Server decision}
    Result --> Accepted[Accepted: refresh snapshot, then release next action]
    Result --> Conflict[Conflict: pause this event for user review]
    Result --> Denied[Access lost: purge event data and stop its queue]
    Result --> Uncertain[No confirmed result: retain exact request for retry]
    Uncertain --> Auth
```

</details>

#### Offline scope and exact local data

The technician explicitly downloads their own assigned work while online. The cache is an
application-owned IndexedDB database, separate from the worker's asset cache; authenticated HTTP
responses must not be added to a general service-worker cache. Each partition is keyed by Backend
origin/issuer, authenticated user ID, installation/device ID and local schema version. A device ID
identifies a browser installation, not a person or a trusted authorization credential.

| Local data               | Exact proposed content                                                                                                                                                                               | Role and completeness boundary                                                                                                                                                                                                        |
| ------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Assigned-event summaries | `id`, `title`, `type`, numeric `priority`/`status`, `occurredAtUtc`, `receivedAtUtc`, `updatedAtUtc`, opaque Base64 `version`, `assignedTechnicianId`, last downloaded `allowedActions`              | Render the downloaded assigned-work list. Cached action permissions are hints, never authority. Store the server's total and downloaded page ranges; do not imply that missing pages are empty.                                       |
| Event details            | The summary plus `sourceId`, `externalEventId`, `description`, `locationLabel`, `latitude` and `longitude` from `EventDetail`                                                                        | Let the assigned technician read the work description and location. Coordinates are data only; map tiles, attachments and external resources are outside this design.                                                                 |
| Event history            | Downloaded `HistoryEntry` rows: `id`, numeric action/actor type, old/new status, old/new technician and priority, `actorId`, `actorName`, `createdAtUtc` and `reason`                                | Read-only server audit trail. Retain page ranges, total and download time; label a partial history explicitly. Local actions never become fabricated server history rows.                                                             |
| Event comments           | Downloaded `CommentSummary` rows: `id`, `authorUserId`, `authorName`, `text`, `createdAtUtc`                                                                                                         | Read-only downloaded discussion. Unsent comments appear separately as pending local drafts until the server confirms them; preserve page-completeness metadata.                                                                       |
| Reference data           | Numeric status, priority, action and trigger vocabularies with the existing client label mappings; the event's downloaded `type`; the current technician's display identity                          | The app bundle already owns enum labels; version those labels with the bundle/schema rather than downloading SQL classification tables. No full technician roster, other users' assignments or global event-type catalogue is needed. |
| Synchronization metadata | Partition/schema identity, `downloadedAtUtc`, `expiresAtUtc`, page coverage, last successful refresh, event version and last known assignment                                                        | Show freshness, detect incompatible caches and gate replay. A last-online timestamp is not proof that access is still valid.                                                                                                          |
| Pending action records   | Stable `operationId`, event ID, command kind and action/text, expected version when ready, predecessor ID, enqueue time, local sequence, queue state, retry count/due time and safe last result code | Durable user intent, separate from downloaded server truth. Never store passwords, access/refresh tokens, cookies or VAPID material in this database.                                                                                 |

Field names were checked against the generated
[EventSummary](../client/src/app/api/generated/model/eventSummary.ts),
[EventDetail](../client/src/app/api/generated/model/eventDetail.ts),
[HistoryEntry](../client/src/app/api/generated/model/historyEntry.ts),
[CommentSummary](../client/src/app/api/generated/model/commentSummary.ts) and
[EventCommand](../client/src/app/api/generated/model/eventCommand.ts) contracts. They are a
proposed selection for IndexedDB, not new API responses or a copy of the server database. Inbox
ACK/read markers, available-event discovery, assignment requests/decisions, dispatcher dashboards
and other technicians' presence/workloads remain online-only in the initial design.

Downloads are bounded and explicit: fetch authorized event pages, then selected event details and
bounded history/comment pages. Read the event header/version again after related pages finish; if
it changed, mark the combined download stale and refresh rather than claim a transactionally
consistent snapshot. Write a complete local snapshot generation in one IndexedDB transaction, so
an interrupted refresh cannot replace a usable generation with partial data.

#### Offline interaction and local queue

The initial offline action set follows current technician permissions: **Start, Wait, Resume and
Add comment** on assigned work, subject to the last downloaded lifecycle rules. Close, Cancel,
assignment/reassignment, priority changes and request workflows stay online-only. The Backend remains
the final authority even when the local rule check passed.

The UI shows **Offline**, the last download time, partial/expired coverage and a pending-action
count. Event data is labelled as a snapshot. Pending state transitions form a separate tentative
overlay; queued comments have a pending label. Neither is displayed as a committed status, audit
entry or receipt. No personal notification is ACKed merely because a cached screen was opened.

Persist the queue entry and its local overlay atomically before reporting **Saved on this device**.
That wording means local durability only. If IndexedDB is unavailable, out of quota or cannot commit,
show the save failure and keep the editable draft; do not show queued/synchronized success. A browser
may evict local storage, and device loss is not covered by server recovery before upload.

Commands for the same event form a dependency chain; independent events may progress separately.
The first ready command uses the downloaded opaque `expectedVersion`. A later offline action can be
stored as an intent with a predecessor, but cannot yet be sent because its future server version is
unknown. After the predecessor is confirmed, refresh the event and validate the next intent against
the resulting state before materializing its request. Pause the chain if an external change makes
that intent stale. Once first sent, freeze the operation ID, payload and expected version for every
retry; editing that request requires a new operation ID after resolving the old outcome.

For example, an offline **Start → Wait** sequence creates two operation IDs. Start carries the
downloaded version; Wait remains blocked on Start. After Start succeeds, the new authorized snapshot
supplies Wait's version. If Start's response is lost, replay the original Start request unchanged
to recover its actor-scoped receipt before preparing Wait. Do not substitute a newer version into
that uncertain request or create a second Start operation.

#### Reconnect protocol and explicit outcomes

1. Treat online/focus/reconnect signals as reasons to attempt synchronization, not proof of Backend
   reachability. Elect one active synchronizer per partition across tabs, with recoverable ownership
   after a crash. Server operation receipts remain the duplicate-effect protection.
2. Establish a current authenticated session for the **same user and issuer**. Tokens remain in
   memory under the current authentication design. If login is required, pause replay; never submit
   another user's partition through the newly signed-in account.
3. Refresh assignment, event state/version and currently permitted actions through authorized reads.
   Purge event content after a confirmed access loss. For an already-sent request whose outcome is
   uncertain, resolve it by replaying its frozen request through current authorization; a newer
   snapshot alone cannot establish whether that operation committed.
4. Submit ready actions in event dependency order using the existing command endpoint. Persist
   **Sending / outcome unknown** before network dispatch. A crash after server commit but before
   local bookkeeping therefore recovers by replaying the same request, rather than inventing a new
   operation. Do not automatically rebase a first request onto a changed server version.
5. Persist the result, refresh the authoritative event/history/comments, and replace the tentative
   overlay only after reconciliation. If the command succeeded but refresh fails, show
   **Accepted; refresh pending**, keep its successors blocked, and retry the read.

| Result                                                      | Local behavior                                                                               | User-visible meaning                                                                                                                                            |
| ----------------------------------------------------------- | -------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Accepted or identical replay                                | Record the confirmed outcome, reconcile server data, then release the next dependency        | The server confirmed this operation; the refreshed audit/comment rows own the final wording and time.                                                           |
| `409` version/state or changed-input conflict               | Pause that event's queue and show downloaded base, local intent and current authorized state | Review and discard or create a fresh action explicitly. No last-write-wins, silent overwrite or automatic new UUID. Other independent events may continue.      |
| `401` or session renewal failure                            | Stop sends and require authentication; keep the partition locked to its owner                | Pending work is not yet synchronized; offline storage does not extend a server session.                                                                         |
| Confirmed `403`/`404` access loss or removal                | Stop the event chain, remove its cached detail/history/comments and queued private payloads  | Access was lost or the event is unavailable. Retain only minimal non-content outcome metadata; never label an earlier uncertain send as definitely rolled back. |
| Validation failure                                          | Pause the offending action and its dependents for explicit correction/discard                | The server rejected the action; correction uses a new operation ID once the previous outcome is known.                                                          |
| Connection loss, timeout, `429` or temporary server failure | Keep the frozen request as uncertain; retry with bounded backoff and honor `Retry-After`     | No confirmed result yet. Retrying the same operation must not create duplicate transitions, comments or history.                                                |

The server receipt/concurrency mechanisms are already implemented; durable browser storage, tab
coordination, replay orchestration and all offline-specific UI above are future work. No separate
receipt lookup endpoint or background synchronization service is assumed. Synchronization runs when
the app is open; browser/OS background execution is not a delivery guarantee.

#### Privacy, limits and acceptance boundary

Partitioning prevents accidental cross-account mixing; it is not encryption or protection against
same-origin script compromise. Make offline download an explicit choice for a trusted device.
The conservative initial design unlocks cached private views only during the previously validated
in-memory session and until its known expiry. An offline reload/restart cannot silently restore that
session from IndexedDB: the queue may survive, but viewing/replay waits for online reauthentication.
Supporting a separate offline-unlock credential would be an additional security decision.

Logout/account switching clears the old user's private snapshots, drafts and queue after warning
about unsynchronized work; no subsequent user can inherit it. Snapshot expiry hides stale private
views and requires refresh. Evict old read-only snapshots before pending actions; never silently
discard an unsent action to make room. Confirmed reassignment/access loss takes priority over local
retention. While disconnected, remote revocation cannot be learned immediately; disclose that limit
rather than claim instantaneous offline access revocation.

Before implementation, one client-owned policy must set snapshot lifetime, maximum downloaded
events/history/comment pages, byte quota, queue count/age, retry budget and outcome-retention limits.
Show capacity/expiry warnings before accepting more drafts; full/expired queues pause new writes or
replay for explicit review. Store numeric enums and schema versions, validate migrations and keep
unsupported data locked rather than reset it to conceal an upgrade failure.

Future acceptance must cover offline read/partial coverage, queued Start/Wait/comments, reload with
pending work, a lost success response, crashes at local/server commit boundaries, concurrent tabs,
same-user reauthentication, account switching/logout, quota/expiry, reassignment/removal, version
conflicts, terminal states and interrupted reconciliation. These are proposed checks, not recorded
test results. Only the theoretical bonus is addressed here; offline business synchronization remains
unimplemented.

#### Technical stack and code integration

The technical illustrations distinguish existing code from proposed offline additions. Version
labels come from [client/package.json](../client/package.json),
[Directory.Packages.props](../Directory.Packages.props), [global.json](../global.json) and the checked-in
Dockerfiles/Compose configuration; they are repository pins, not a claim about the newest releases.

[![Offline integration stack and package owners](diagrams/offline/offline-technical-stack.svg)](diagrams/offline/offline-technical-stack.svg)

<details>
<summary>View editable Mermaid source: stack and ownership</summary>

```mermaid
flowchart TD
    subgraph Browser[Browser: existing Angular client]
        View[Angular 22.3.0 / Material / Router]
        State[EventStore: signals and RxJS 7.8.2]
        Commands[EventCommands: in-memory uncertain request]
        SDK[Generated EventsService / WorkflowService / HttpClient]
        Auth[AuthService / angular-oauth2-oidc 22.0.2]
        Worker[Angular service worker: app assets only]
    end
    subgraph Future[Proposed offline browser additions: not implemented]
        Cache[Native IndexedDB: partitioned snapshots]
        Queue[Native IndexedDB: durable intents and frozen requests]
        Coordinator[One synchronizer per partition; recovery and dependencies]
    end
    View --> State
    View --> Commands
    State --> SDK
    Commands --> SDK
    State -. future persistence .-> Cache
    Commands -. future enqueue .-> Queue
    Queue -. future replay .-> Coordinator
    Coordinator -. existing API contract .-> SDK
    Auth --> SDK
    SDK -->|HTTPS + bearer token| API[ASP.NET Core 10 / Carter / WorkflowEndpoints]
    API --> Rules[FluentValidation / EventCommandService / Stateless]
    Rules --> EF[AppDbContext / EF Core SQL Server 10.0.15]
    EF --> SQL[SQL Server: events, history, comments, receipts and outbox]
    SQL --> Live[Outbox / SignalR: invalidate authorized views]
    Live --> State
```

</details>

| Layer                         | Existing technology and code owner                                                                                                                                                                                                                                                                                                                                                           | Proposed offline integration                                                                                                                                                                                              |
| ----------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Views and local state         | Angular/Material/Router **22.3.0**, TypeScript **6.0.3**, RxJS **7.8.2**; [EventDetail](../client/src/app/events/event-detail/event-detail.ts), [EventStore](../client/src/app/events/event-store.ts), [EventCommands](../client/src/app/events/event-commands.ts)                                                                                                                           | Add downloaded-snapshot and pending-overlay state without treating a local transition as confirmed. Current `EventCommands` is not an offline queue.                                                                      |
| HTTP contracts                | Angular `HttpClient` and generated [EventsService](../client/src/app/api/generated/api/events.service.ts)/[WorkflowService](../client/src/app/api/generated/api/workflow.service.ts)                                                                                                                                                                                                         | Reuse the existing authenticated read and command contracts; do not hand-edit generated SDK files or send technician commands through the Agent.                                                                          |
| Local persistence             | Native browser IndexedDB is **not currently used**; neither Dexie nor `idb` is installed                                                                                                                                                                                                                                                                                                     | Candidate implementation uses native IndexedDB transactions for snapshots, queue and recovery metadata. Cross-tab ownership/fallback must be chosen and tested before implementation; no coordination package is assumed. |
| Authentication                | `angular-oauth2-oidc` **22.0.2**, OpenIddict **7.9.0**, ASP.NET Core Identity **10.0.15**; [AuthService](../client/src/app/authentication/auth.service.ts), [RedirectStorage](../client/src/app/authentication/redirect-storage.ts)                                                                                                                                                          | Same-user online reauthentication before replay. Keep tokens in memory; only existing nonce/PKCE redirect correlation uses sessionStorage. No token persistence in IndexedDB.                                             |
| API and domain                | ASP.NET Core **10.0.15**, Carter **10.0.0**, FluentValidation **12.2.0**, Stateless **5.21.0**; [WorkflowEndpoints](../server/FieldEventManagement.Backend/Features/Workflow/WorkflowEndpoints.cs), [EventCommandService](../server/FieldEventManagement.Backend/Features/Workflow/EventCommandService.cs), [FieldEvent](../server/FieldEventManagement.Backend/Domain/Events/FieldEvent.cs) | Existing validation, resource access, lifecycle rules and opaque version fencing decide whether a replay is accepted. An offline overlay cannot bypass them.                                                              |
| Persistence and replay safety | EF Core SQL Server **10.0.15**, SQL Server **2022 CU28**; [AppDbContext](../server/FieldEventManagement.Backend/Persistence/AppDbContext.cs), `CommandReceipts`, event rowversion and transactional audit/outbox writes                                                                                                                                                                      | Recover an uncertain command by resubmitting the same actor/operation/payload/version; a matching stored receipt prevents a second business effect.                                                                       |
| Live refresh                  | `@microsoft/signalr` **10.0.11**; [EventConnection](../client/src/app/events/event-connection.ts) and Backend outbox/hub                                                                                                                                                                                                                                                                     | Live hints trigger authorized snapshot refresh after synchronization; they do not replace replay receipts or prove command success.                                                                                       |
| Worker and hosting            | `@angular/service-worker` **22.3.0**, Node build image **24.21.0**, Nginx **1.28.0**; [worker configuration](../client/ngsw-config.json), [client Dockerfile](../client/Dockerfile)                                                                                                                                                                                                          | Keep app-shell updates separate from IndexedDB schema/data migration. `dataGroups` remains empty today; no private response cache or background replay is implemented.                                                    |
| Verification                  | Vitest **5.1.2**, Playwright **1.65.1**, xUnit **2.9.3**                                                                                                                                                                                                                                                                                                                                     | Future tests must cover durable browser transactions and crashes in addition to existing server command replay tests. Installed test tools do not establish offline acceptance.                                           |

The .NET ingestion Agent remains the independent **external-report ingestion** process. Its existing
EF Core Agent queue is not browser storage and cannot retain actions on a disconnected technician's
device. Human reads, workflow commands and replay use Backend directly over the existing HTTPS API.

[![Offline command replay through existing code](diagrams/offline/offline-command-replay.svg)](diagrams/offline/offline-command-replay.svg)

<details>
<summary>View editable Mermaid source: technical command and recovery flow</summary>

```mermaid
sequenceDiagram
    participant UI as Angular technician view
    participant Local as Proposed IndexedDB queue
    participant Sync as Proposed synchronizer
    participant Auth as AuthService / OIDC
    participant SDK as Generated WorkflowService
    participant API as WorkflowEndpoints / EventCommandService
    participant SQL as EF Core / SQL Server
    UI->>Local: Atomically save operation ID, intent, dependency and overlay
    Local-->>UI: Saved on device, not server acceptance
    Sync->>Auth: Reauthenticate same user online
    Sync->>API: Existing authorized event reads through EventsService
    API-->>Sync: Current assignment, state and opaque version
    Sync->>Local: Persist Sending and frozen request before dispatch
    Sync->>SDK: Submit ready command or exact uncertain replay
    SDK->>API: POST /api/v1/events/{id}/commands + bearer token
    API->>SQL: Check resource access and actor-scoped matching receipt
    alt Receipt already exists
        SQL-->>API: Original recorded result without a second business mutation
    else New valid command
        API->>SQL: Version-fenced business, audit, receipt and outbox commit
        SQL-->>API: Committed result
    end
    API-->>Sync: Confirmed result, conflict or denied access
    alt Result received and accepted
        Sync->>Local: Record acceptance and refresh through existing read APIs
        Local-->>UI: Reconciled snapshot with next dependency ready
    else Timeout, crash or lost response
        Sync->>Local: Keep frozen ID, payload and version for retry
    else Conflict or access loss
        Sync->>Local: Pause for review or purge event private data
    end
```

</details>

The UI, auth, SDK, API and SQL participants above already exist; IndexedDB storage, the durable
synchronizer and their connecting calls are proposed. The single SQL commit and subsequent browser
transaction are independent: neither HTTP nor a local snapshot provides a cross-device transaction.

---

## 12. Architecture decisions

| Decision          | Choice                                         | Rationale and cost                                                                             |
| ----------------- | ---------------------------------------------- | ---------------------------------------------------------------------------------------------- |
| 01 Runtime        | .NET 10 / C# 14                                | Shared runtime/native tooling                                                                  |
| 02 API            | Carter on Minimal APIs                         | Thin modular endpoints                                                                         |
| 03 Structure      | Vertical slices, single Backend                | Cohesion without service/project proliferation                                                 |
| 04 Data           | EF Core/SQL Server                             | Transactions/concurrency without repository duplication                                        |
| 05 Validation     | FluentValidation and domain                    | Shared input rules; server-owned policy                                                        |
| 06 Migrations     | EF; opt-in demo startup                        | Simple demo; separate production DDL deployment                                                |
| 07 Intake         | Independent .NET Agent                         | [Runtime/topology alternatives and ownership](#agent-implementation-alternatives-and-decision) |
| 08 Transport      | External REST, selected internal REST/gRPC     | [Contract, interoperability and deployment trade-offs](#transport-and-durability-rationale)    |
| 09 Durability     | Agent database, leases and receipts            | [Local durability, duplicate delivery and scaling limits](#transport-and-durability-rationale) |
| 10 Lifecycle      | Pure Stateless model                           | Explicit graph without I/O callbacks                                                           |
| 11 Identity       | Identity and OpenIddict                        | Standard OIDC/JWT rather than custom tokens                                                    |
| 12 Notifications  | Inbox/outbox, SignalR and ACK fallback         | Durable intent; at-least-once external delivery                                                |
| 13 State          | Native signals/RxJS                            | Local ownership/cancellation                                                                   |
| 14 UI             | Material/CDK, Community grid, Bootstrap grid   | Established controls without overlapping suites                                                |
| 15 Hosting        | Compose and independent static origin          | Separate builds; explicit CORS/TLS                                                             |
| 16 Assurance      | Domain, integration and browser tests          | Different proof per layer; OS behavior separate                                                |
| 17 Issuer/routing | Fixed public issuer, trusted internal endpoint | Network location does not change token authority                                               |

The [quality review](QUALITY_REVIEW.md) owns durable execution/acceptance records; optional local
plans may contain additional task notes.
[Repository standards](REPOSITORY_GUIDANCE.md#guidance-and-ownership-index) own coding conventions and official
framework references. Operating procedures remain in the [setup guide](APPLICATION_SETUP.md).
