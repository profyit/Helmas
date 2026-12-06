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
11. [Implemented scope and limits](#11-implemented-scope-and-limits)
12. [Architecture decisions](#12-architecture-decisions)

**Agent topology:** [independent store and forward](#independent-agent-and-durable-queue).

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
forwards accepted events. MQTT/AMQP options have no runtime listeners; offline business synchronization is not implemented.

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
├── plans/                             Ignored private implementation plans/designs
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
technician selection only for the expanded active-work list on the Technicians page; main role grids
load all authorized states and use local column filters. Separate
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

### Independent Agent and durable queue

The Agent owns authenticated source intake, its separate durable database and a hosted forwarding
worker. It returns `202` after committing the source receipt and payload, then forwards outside the
admission transaction. Backend owns business state, source grants, workflow and notifications.

[![Agent store and forward](diagrams/ingestion/agent-store-and-forward.svg)](diagrams/ingestion/agent-store-and-forward.svg)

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

**Failure behavior.** If Backend or its business database is unavailable while the Agent database remains available,
the Agent continues accepting within capacity and retries delivery. An Agent restart recovers committed work from Agent database. A lost
Backend response can cause redelivery, so stable identities and Backend duplicate checks remain
necessary. Permanent or exhausted failures remain inspectable dead letters; finite retries do not
promise unbounded automatic delivery. Loss of the Agent database storage can lose undelivered data.

**Why selected.** This meets independent outage intake without requiring a broker service. The cost
is managing local storage, write contention, capacity, leases and recovery. Intake and delivery
share an Agent deployment and cannot be scaled independently in the current design. It fits this
bounded demo; it does not provide replicated queue storage or Agent high availability.

### Transport and durability rationale

External HTTPS REST lets a source submit a small JSON report and receive an explicit durable
acceptance receipt without adopting a broker or protobuf client. The cost is a source retry
contract: callers retain a stable external event ID and retry uncertain outcomes. A new REST source
needs credentials and a Backend source grant. `EventAdmission` is the source acceptance owner;
the broker mapping helper has no hosted listener.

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

The diagram shows selected model properties; the [database guide](DATABASE.md) owns the full physical column dictionary.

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
        string PayloadHash
        datetime AcceptedAtUtc
    }
    QUEUED_EVENTS {
        guid MessageId
        string PayloadJson
        long PayloadBytes
        int Status
        int Attempts
        datetime NextAttemptAtUtc
        string LeaseOwner
        datetime LeaseExpiresAtUtc
        guid Version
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
links open dispatcher detail, which rechecks access. The main dispatcher grid includes terminal
states; local column filtering does not change the server query.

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

| Failure/race                                   | Response                                                                 | Remaining boundary                           |
| ---------------------------------------------- | ------------------------------------------------------------------------ | -------------------------------------------- |
| Backend/business DB outage, Agent DB available | Retain/retry delivery; accept within Agent capacity                      | Backend receipt is still required            |
| Agent DB unavailable or capacity exhausted     | Reject new intake/readiness with `503`; retain previously committed work | Shared SQL Server outage affects both stores |
| Agent crash around admission                   | No commit means no `202`; scan committed work                            | Physical disk loss needs backup/HA           |
| Lost Backend receipt                           | Replay identity; read persisted receipt                                  | Source retains external identity             |
| Uncertain command result                       | Replay actor/operation receipt                                           | Changed input needs deliberate new action    |
| Concurrent ownership/decision                  | Rowversion conflict                                                      | User refresh/review                          |
| Worker crash                                   | Lease recovery/fenced completion                                         | External send may duplicate                  |
| Browser misses live update                     | Inbox/push and reconnect/focus refresh                                   | Presence proves no receipt                   |
| Push denied/provider outage                    | Independent retry/disable; inbox remains                                 | OS/browser controls display                  |
| Revoked session                                | Recheck authorization/binding                                            | In-flight work may finish                    |
| Invalid migration/configuration                | Fail startup/readiness; preserve data                                    | Operator corrects cause                      |
| Optional broker down                           | No effect on REST/gRPC                                                   | Skeleton cannot consume messages             |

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
policy. There is no HA or protection against physical queue database storage loss, nor a universal push
guarantee when all browser processes are exited.

---

## 11. Implemented scope and limits

External source intake uses HTTPS REST. Agent-to-Backend delivery selects gRPC or REST; neither
requires a message broker. The checked-in MQTT/AMQP options and mapping helper have no listener;
enabling an adapter is rejected at startup. Optional Compose broker containers are not in the
normal running stack.

The service worker caches application assets only: `dataGroups` is empty. Private event reads and
workflow commands need Backend connectivity. An uncertain command is retained in memory with its
original operation ID/version for retry; there is no persistent browser action queue, offline vault
or Windows synchronization companion.

The standalone POC uses separate SQLite files and local processes; regular native/Docker setups
use separate SQL Server databases. Neither deployment supplies replicated Agent storage or high
availability. Sharing a SQL Server process means a server outage can affect both databases.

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
| 07 Intake         | Independent .NET Agent                         | [Implemented topology and ownership](#independent-agent-and-durable-queue)                     |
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

The [quality review](QUALITY_REVIEW.md) owns durable execution/acceptance records.
[Repository standards](REPOSITORY_GUIDANCE.md#guidance-and-ownership-index) own coding conventions and official
framework references. Operating procedures remain in the [setup guide](APPLICATION_SETUP.md).
