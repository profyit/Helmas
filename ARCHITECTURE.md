# Field Event Management System — architecture and design

**Version:** 2.6 — Completed implementation and optional hosted CI follow-up

**Date:** 28 November 2026
**Companion:** [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md)

## 1. Executive summary and scope

The system coordinates small field events originating in sensors, external systems and manual reports, from reception to closure. The supplied five-page home assignment requires three logical components (Agent, Backend, Angular frontend), SQL Server, authenticated sources and users, explicit lifecycle transitions/history, and two notification modes. The minimum working flow is external source → Agent → Backend → database → immediate dispatcher notification. Remaining functionality can be skeletons in the assignment; this project deliberately implements complete dispatcher and technician workflows, both REST and gRPC internal delivery, persistent inbox and Web Push. External MQTT/RabbitMQ listeners remain skeletons. Offline technician operation remains theoretical.

The central Backend is a single-instance modular monolith with Vertical Slice Architecture, implemented in its own executable .NET project. Agent is a separate executable .NET project and independently deployable ingestion gateway. Angular is a standalone SPA in repository-root `client/`, built and hosted independently of .NET. SQL Server is the authoritative business store; Agent SQLite is a durable store-and-forward queue. Asynchronous I/O, idempotency and transactional outbox are used where justified. No generic Core assembly, MediatR, general repository, custom migration engine, unnecessary service splitting or broker dependency on the working path.

**Status:** Phases 0–8 are implemented and their user-approved acceptance gates passed. Durable ACK-before-send scheduling, independent protected Web Push deliveries, session binding revocation and authenticated multi-tab presence are operational. Phase 6 automated and real-provider evidence is recorded in plan section 6.10; the user confirmed dispatcher and technician assignment/reassignment Windows notification receipt and physical-click routing, with old-owner denial and new-owner access verified; fully exited browser behavior is unverified. Phase 7 frontend quality/integration acceptance is recorded in plan section 6.11. Phase 8 completion/local handoff is recorded in plan section 6.12; ◇ hosted GitHub CI is optional later by explicit user decision, with no hosted run claimed. Diagrams describe the selected system; optional broker and offline paths remain design/skeleton.

## 2. System context and deployment

```mermaid
flowchart TB
  REST[External systems / manual reports]
  MQTT[Sensor MQTT clients — future]
  AMQP[Enterprise AMQP clients — future]
  subgraph Agent[Central Agent .NET 10]
    RA[REST adapter and source authentication]
    MA[MQTT adapter skeleton]
    BA[AMQP adapter skeleton]
    N[Normalize and validate]
    Q[(SQLite durable queue)]
    W[Delivery worker + bounded wakeup channel]
    G[Unary gRPC transport]
    H[REST transport]
    RA --> N
    MA -. future .-> N
    BA -. future .-> N
    N --> Q --> W
    W --> G
    W --> H
  end
  REST -->|HTTPS API key| RA
  MQTT -. optional Mosquitto .-> MA
  AMQP -. optional RabbitMQ .-> BA
  subgraph Backend[Central API .NET 10 — one process]
    I[gRPC / Carter ingestion adapters]
    V[Vertical slice handlers + Stateless domain]
    A[Identity + OAuth/OIDC JWT issuance]
    D[(SQL Server: events, history, inbox, outbox)]
    O[Outbox delivery worker]
    S[SignalR + presence]
    P[Web Push sender]
    I --> V --> D --> O
    O --> S
    O --> P
  end
  G -->|HTTP/2 TLS + JWT| I
  H -->|HTTPS + JWT| I
  W -->|OAuth client credentials| A
  UI[Independent client web server — Angular static assets]
  UI -->|HTTPS app shell| Browser
  subgraph Browser[Angular 22 SPA in browser]
    DIS[Dispatcher dashboard]
    TECH[Technician workspace]
    IN[Inbox and feature stores]
    SW[Angular Service Worker]
    DIS --> IN
    TECH --> IN
  end
  Browser <-->|Direct HTTPS REST Web API + JWT| V
  Browser <-->|Authorization code + PKCE| A
  S -->|SignalR TLS| IN
  IN -->|Authenticated ACK| V
  P -->|HTTPS VAPID| PS[Browser push service]
  PS --> SW
```

The two internal transport implementations are alternative routes selected by configuration, not simultaneous sends. Dashed edges are planned interfaces, not working integrations. Browser push service is external and depends on provider, device and OS behavior.

| Runtime | Responsibility | State |
|---|---|---|
| Agent | Receive, authenticate, normalize, durably accept, retry and forward external events; queue diagnostics and replay | SQLite persistent volume |
| API | Authoritative event workflow, user/agent authentication, authorization, persistence, live delivery and push scheduling | SQL Server, persisted keys; in-memory presence |
| Angular UI / separate static web server | Role views, authoritative reads, user actions, local UI state, live subscriptions and notification ACK | Browser memory, service-worker app shell; no offline event store in scope |
| SQL Server | Durable event, audit, identity and notification data | Persistent SQL volume |
| RabbitMQ and Mosquitto | Optional future external adapters | Disabled profile; not required for demo |

### Deployment proposal

Docker Compose runs SQL Server, API, Agent and a separate `client` static web server (Nginx). The Angular SPA is built with Node/npm and served by Nginx over HTTPS with SPA route fallback; no Angular files are hosted or published by the Backend. Browser requests go directly to the Backend origin using HTTPS REST Web API and JWT, SignalR for live updates, and standard OIDC endpoints for authentication. Example native demo origins: SPA `https://localhost:4200`, Backend `https://localhost:5001`, Agent REST `https://localhost:5002` (configurable). Use exact SPA-origin CORS for API, relevant OIDC endpoints and SignalR negotiation, and separately validate WebSocket Origin. Configure the public SPA API base URL, hub URL and OIDC authority without secrets. Exact redirect and post-logout URIs use the SPA origin; sign-in/sign-out views are Angular routes, with CSRF-protected credential submission to the API and top-level OIDC authorization navigation. Nginx is static hosting only, not an API reverse proxy. The Agent connects directly to the API over trusted TLS, with HTTP/2 ALPN for gRPC. OIDC issuer is the fixed public API HTTPS identifier. Browser requests use the public address; Agent uses the same Backend's configured internal HTTPS endpoint (decision 17), with hostname/SAN validation on its actual connection. Phase 2 must verify unchanged issuer identity across these routes. Provision development certificates using the standard OpenSSL/SDK/Windows commands documented in README, with explicit host/container trust. Native debugging launches each .NET executable independently and Angular using its own HTTPS dev server (`cd client && npm start`), with the same direct-origin contract. TLS remains enabled on all network paths, including SQL connection encryption; use trusted certs rather than accepting arbitrary certs. Optional brokers require TLS, authenticated users and topic/queue ACLs before real use. No secrets committed or baked into images. SQL/SQLite data and signing/VAPID/Data Protection keys survive restarts. Single API/Agent instances are the demo assumption; horizontal scaling is a later design extension.

### Repository and runtime boundaries

```text
Helmas/                         # repository root
  .git/                         # local Git metadata; stays at root
  .github/                      # guidance, changelog and CI; stays at root
  .codex/
  AGENTS.md
  ARCHITECTURE.md
  IMPLEMENTATION_PLAN.md
  FieldEventManagement.slnx     # two application projects plus .NET tests
  server/
    FieldEventManagement.Backend/
      FieldEventManagement.Backend.csproj
    FieldEventManagement.Agent/
      FieldEventManagement.Agent.csproj
    contracts/                  # shared wire source/proto; no .csproj
  client/                       # Angular workspace: field-event-management-client
    angular.json
    package.json
    src/
    e2e/
    Dockerfile
    nginx.conf
  tests/                        # host-specific .NET tests; not application projects
  # Standard SDK, npm, OpenSSL and Compose commands are documented in README.
  docs/                         # supplementary documentation
  compose.yaml
```

The two application projects under `server/` are `FieldEventManagement.Backend` (central Backend) and `FieldEventManagement.Agent` (central event-ingestion Agent). They have independent `.csproj`, entry points, configuration and Docker images; neither references the other. Shared integration DTO/canonicalizer source and protobuf definitions live once in `server/contracts/` and are explicitly linked/generated into each host; this source folder has no `.csproj`, domain entities or runtime service. Backend and Agent test projects stay under root `tests/`, each referencing its own host, avoiding ambiguous duplicate contract types in a combined test assembly. The root solution includes the two hosts and test projects only.

The Angular CLI project and npm package are both named `field-event-management-client`, with display title **Field Event Management**. The workspace lives directly in `client/` (`client/angular.json`, `client/package.json`, `client/src/app/`); do not add a redundant nested application folder. `client/` is outside all .NET projects and solution membership, with independent npm build, tests, release and runtime. No `.esproj`, `SpaProxy`, ASP.NET SPA middleware or frontend build triggered by MSBuild. CI builds .NET and Angular separately. The only SPA-to-Backend dependency is the versioned HTTP/OpenAPI, SignalR and OIDC network contracts. All user interface, including sign-in and sign-out confirmation, belongs to Angular. Backend exposes Identity/OpenIddict endpoints and CSRF-protected account APIs; no Razor views/pages or server-rendered authentication UI.

Git metadata, `.github/`, `.codex/`, agent guidance, existing planning documents and assignment remain at the repository root. Solution/build metadata, Compose orchestration, repository scripts and supplementary docs also remain at root; do not move them under `server/` or `client/`. Server Docker builds use repository-root context with an explicit host Dockerfile so linked contract source and root build metadata are available. Client builds use `client/` context.

## 3. Backend architecture

Feature folder = use case; endpoint transport binding/authorization, FluentValidation input validation, handler orchestration, domain rules and EF Core persistence. EF entities are not API DTOs. Handler is a concrete DI dependency; use an interface only where multiple implementations or external dependency warrant it. Simple reads project directly to response DTO with `AsNoTracking`; page and allowlist sorting/filtering. No global command bus or generic repositories. `server/contracts/` is integration DTO/protobuf source only, not a domain/Core layer. All mutation APIs use typed results and ProblemDetails; common errors map to consistent gRPC status. Authentication middleware and exception handling are host-level infrastructure.

```mermaid
flowchart LR
  Http[Carter HTTP slice] --> Handler[Feature handler]
  Grpc[gRPC adapter] --> Handler
  Handler --> Rules[Domain + Stateless]
  Handler --> EF[Scoped EF Core DbContext]
  EF --> SQL[(SQL Server)]
  SQL --> Worker[Outbox worker]
```

For transport-independent ingestion and mutation features, validate common request DTOs explicitly using `ValidateAsync`; do not rely on an MVC validation pipeline. FluentValidation handles shape, required fields, enum ranges and max length; entity methods handle business invariants. Access checks and data-dependent validation are in handler. A single SaveChanges transaction is sufficient where all tracked changes fit one call; use an explicit transaction when several writes/read locks must be coordinated. Apply concurrency and unique constraints at DB level. When enabling SQL retry execution strategy, execute explicit transaction as one retriable unit, with idempotency to handle ambiguous commit outcomes. Do not make network calls inside DB transactions.

Use CancellationToken, TimeProvider, async SQL/HTTP/gRPC I/O, BackgroundService, bounded parallelism and structured logs. Each worker operation creates DI scope/DbContext; DbContext is not thread-safe. Pure state transitions are synchronous. Microsoft.Data.Sqlite's async APIs execute synchronously; use short DB work and bounded concurrency, not Task.Run wrappers. No blanket parallelism or blocking async calls.

### API surface (v1; representative final contract)

| Method / route | Access | Purpose |
|---|---|---|
| `POST /api/v1/ingestion/events` or `Ingestion.SubmitEvent` | Agent scope + source grant | Persist normalized event, return durable receipt |
| `GET /api/v1/events` | Human | Role-filtered event listing (dispatcher all, technician own) |
| `GET /api/v1/events/summary` | Dispatcher | Server-computed totals for the authorized filtered event set, independent of paging |
| `GET /api/v1/events/{id}` and `/history`, `/comments` | Human + resource access | Details, audit history, comments |
| `POST /api/v1/events/{id}/commands` | Human + command/resource authorization | Assign/reassign, transition, priority, comment, request/create/approve/reject/withdraw; operation ID and expected versions required |
| `GET /api/v1/available-events` | Technician | Minimal unassigned summaries and request availability only |
| `GET /api/v1/assignment-requests` | Human | Dispatcher all or own requests; bounded status/event filters |
| `GET /api/v1/technicians` | Dispatcher | Enabled technicians, active workload and authenticated Online/Offline presence |
| `GET /api/v1/notifications` | Human | Own inbox |
| `POST /api/v1/notifications/{id}/ack`, `/read` | Owner | Device receipt (user-level) and user read state separately |
| `GET /api/v1/push/configuration`, `GET /api/v1/push/subscriptions` | Human | Enabled/public VAPID key and own protected-subscription metadata |
| `POST /api/v1/push/subscriptions`, `DELETE .../{id}` | Human + ownership/session | Enroll browser/current session; disable owned browser bindings |
| `/hubs/events` | Human | SignalR notifications and invalidations |
| OIDC discovery/authorize/token/logout | Registered clients | Standard identity flows; use library endpoints |

List responses have page items + total count and bounded page size (default 25/max 100). Mutating current event status/assignee/priority requests carry expected event version (base64 rowversion); mismatch returns 409 and current authorized version or asks client to refetch. Comment append requires current access and active event and checks event version in transaction (touch/update event revision or equivalent concurrency guard); authorization cannot race with reassignment. Request decisions validate claim and event versions together. Assignment endpoints set status with domain rules, not arbitrary direct status assignment. Validation 400; missing/invalid token 401; forbidden role 403; inaccessible resource 404; domain/identity/concurrency conflict 409; transient availability 503; source throttling 429. Avoid revealing resource existence to unauthorized technician. Create APIs return 201 or 202 as appropriate; idempotent backend ingestion returns 200 on duplicate, 201 on new. Error contract uses machine-readable codes and correlation ID, no stack traces.

### Implemented Phase 5 workflow contract

The generated OpenAPI contract is the executable route owner. A single typed
`SubmitEventCommand` HTTP operation replaces the earlier representative separate
mutation routes. Its enum selects focused event/request workflows; the common
coordinator owns authorization, version checks, transaction and durable replay.
This keeps the operation receipt policy in one place without a custom command bus
or dispatcher framework. `Text` holds an immutable comment or optional transition/
reassignment reason. Unused command fields are rejected. Result DTOs contain only
the event/result identifiers and completion code; clients refetch current data.

`CommandReceipts` are keyed by actor/operation ID. The hash covers event ID, kind,
all inputs and expected versions. Completed identical replays return the stored
safe result before checking stale versions, after checking current resource
access; different input returns 409. Each retry uses a fresh scoped context and
transaction. History, request/comment, inbox, live work and receipt commit together.
Identifiers are allocated before EF execution-strategy retries. SQL rowversions
fence event ownership and pending request decisions; approval records assignment
and decision, resolves other pending requests, and direct assignment/cancellation
also resolve them. The Phase 5 `ScopeWorkflowNotificationsToCommandReceipts`
migration adds an alternate receipt ID and nullable notification FK. Commands use
that receipt/recipient/kind uniqueness; ingestion and legacy rows retain a filtered
operation/recipient/kind unique index. This matches the actor scope of client
operation IDs and avoids cross-actor false conflicts. Original operation IDs
remain in receipts, notifications and outbox work for correlation. IDs are
allocated before retry; SQL `NEWID()` backfills existing receipt IDs during upgrade.
The composite actor/operation receipt primary key remains unchanged. No old rows
are deleted or reassigned. Down migration cannot restore the former global unique
constraint after conflicting cross-actor operation IDs have been recorded; inspect
compatibility and use a forward correction rather than deleting business data.
The mappings use EF's documented [foreign/principal key support](https://learn.microsoft.com/en-us/ef/core/modeling/relationships/foreign-and-principal-keys)
and standard [migration workflow](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/managing).

Read APIs use bounded no-tracking projections, including readable human authors in comments/history. Technician detail/history/comments
join current ownership; available responses expose only ID/title/type/priority/
version/allowed actions, with a bounded title search. Request lists reveal only the caller's own requests to
technicians. Old notification links are redacted after access loss, including at
live dispatch. Generic available invalidations contain no event ID. Dispatcher
summary and grid use the same allowlisted filters; `Active` excludes terminal
states. Summary ignores paging/sort and reports query-start `asOfUtc`. Separate
requests can observe concurrent changes and are not a shared database snapshot.

Angular lazy role workspaces use generated API contracts, backend allowed actions,
versioned commands, confirmation dialogs, paged named-technician selection for assignment/filtering, bounded lists/history/comments, immutable
comments, explicit read failures and retries, and conflict refresh. An unconfirmed
command blocks new commands and retries the original operation ID/input. No private
business data or pending command is persisted locally. Reassignment clears the old
technician's detail after the authoritative access check. Assignment to a disconnected technician is supported. Phase 6 now publishes
authenticated Online/Offline presence; its verification is separate in plan
section 6.10. Workflow verification is recorded in section 6.9.

### Implemented Phase 4 ingestion and dispatcher flow

- REST and gRPC are thin adapters around `EventIngestionService`; the service name
  follows SDK analyzer conventions. Shared FluentValidation/canonical v1 owns the
  normalized contract. JWT subject and enabled source grants authorize ingestion.
  REST/gRPC bodies are bounded by validated `Ingestion:MaxBodyBytes` (32 KiB).
- One SaveChanges transaction commits New event, machine history, active dispatcher
  inbox and separate notification/live-invalidation outbox kinds. SQL uniqueness
  and fresh-context resolution handle duplicate/racing/uncertain requests. No
  external send occurs inside the transaction. Original EventId and receive time
  survive retries; `acceptedMessageId` acknowledges the current validated envelope,
  allowing an identical external identity through a fresh Agent store without
  duplicating history or notification. gRPC receipt metadata uses round-trip time
  precision; business payload timestamps retain canonical v1 rules.
- The typed dispatcher hub checks JWT/session/role and browser Origin, closes on
  token expiry, and accepts no client-selected recipients. Its connection registry
  serves authorization selection only; it is not online presence. Recipients
  revalidate session eligibility before sends so cached connection principals do
  not bypass revocation/disabled-user checks. In-flight sends can still finish.
- Minimal SQL outbox delivery uses bounded claims, rowversion/owner/expiry fences,
  expired-lease recovery, send deadlines and finite retries with retained dead
  letters. Phase 4 completes a SignalR attempt and preserves inbox state; ACK
  eligibility/fallback/push stages are implemented in Phase 6, with verification
  recorded separately from SignalR sends.
- Dispatcher list/detail/history APIs use server authorization, stable order,
  no-tracking reads, bounded offset paging and opaque Base64 rowversion. Inbox
  reads select the authenticated human only. Rows and counts may observe concurrent
  commits; this page is not a global aggregate/snapshot contract. Phase 5 adds
  server filters/sorting/summary semantics and technician resource reads above.
- The Angular dispatcher feature is lazy, with named component folders and
  external templates/styles, AG Grid Community stable IDs, keyboard detail access,
  a signal store, Material snackbar and real SignalR. Listener setup precedes
  snapshot; invalidations cancel older reads and reconnect fetches list/inbox.
  Notice history is bounded and session end clears private state/cancels work.
  Phase 4 established authoritative detail/history reads; Phase 5 adds the guarded mutations described above.
- Native OpenAPI 3.0 with strict numeric JSON produces the committed contract for
  pinned Generator 7.27.0/Angular 22. Standard configuration/supporting-file filters
  and organize-imports formatting produce the SDK; no custom generator/templates.
  Tool-only Compose has no network/runtime secrets. Host-schema comparison and
  regeneration diff guard drift. Generated upstream annotations remain intact,
  while strict application compilation checks real client consumption.

### Mutation retries and uncertain commits

Human business commands (assign/reassign, status, priority, comment, request/create/approve/reject/withdraw) carry a client-generated UUID `OperationId`, reused with the identical command when the response is lost. A durable `CommandReceipts` row is unique by `(ActorUserId, OperationId)` and records command kind, target, canonical request hash, safe result/created IDs and completion time. It commits atomically with business changes, history, inbox and outbox. The request hash includes the expected version; changing the command or refreshing its version requires a new operation ID. Reuse with different input is 409. An identical completed retry returns the original result without rerunning the command or emitting side effects. Recheck current resource access before returning a stored result; a receipt never restores access after reassignment. Simple idempotent ACK/read/subscription operations use their natural identity and explicit upsert semantics instead.

Create IDs and the operation identity before an EF retry delegate; use a fresh context per attempt and verify the committed receipt after an uncertain commit. If verification is unavailable, return a retryable availability failure and have the client retry the same operation, rather than presenting success or generating a new operation ID. Check an existing receipt before applying stale-version validation to a completed retry. Concurrent identical commands serialize through the receipt uniqueness constraint and return one committed outcome. Retain command receipts for the demo lifetime; any future expiration requires a documented retry window. This supplements ingestion deduplication; rowversion alone is not a command-retry contract.

Dashboard summary returns counts by state/priority and active total for the same allowlisted filters and authorization scope as the event query, excluding page/pageSize/sort. Evaluate the aggregate in one database statement/snapshot and return `asOfUtc`. List and summary calls may represent different instants; refresh both on relevant invalidation and do not claim cross-request atomic consistency. Never calculate global counts from the loaded grid page.

## 4. Agent design and communication alternatives

### 4.1 External ingress

| Protocol | Source use case | Status and future authentication |
|---|---|---|
| REST/webhook | External service, manual reporting | Implemented scope; per-source high-entropy API key, hashed at rest, TLS, rate/body limits |
| MQTT | Sensor telemetry | Skeleton; MQTTnet candidate + Mosquitto, authenticated client, topic ACL, QoS/persistent session, manual delivery acknowledgement only after SQLite commit where client supports it |
| RabbitMQ/AMQP | Enterprise integration | Skeleton; RabbitMQ.Client candidate, dedicated user/vhost/queue ACL, manual consumer ACK after durable SQLite commit, reject/route poison messages |
| Polling / other | Legacy integration | Design extension; adapter owns checkpoint, mapping and authentication |

No need to force a REST endpoint and hosted broker listener into a common lifecycle interface. Each adapter maps input into a common normalized event and invokes durable ingestion. Source identity is derived from verified credential or broker-controlled routing identity, never trusted from message body. External source secrets reside in Agent configuration/secure store for demo; central `EventSources` table and Agent grants hold authorized source metadata, not source credentials. Provision consistent IDs via seed/config. Broker skeletons must not acknowledge live messages or report success. Optional broker services are included to document extension path, not required by default.

### 4.2 Wire contract and delivery semantics

`EventEnvelope` contains `MessageId` (UUIDv7 assigned by Agent), `SourceId`, stable `ExternalEventId`, event type, title, short description, optional location (label or coordinates), priority (Low/Normal/High/Critical), `OccurredAtUtc`, normalized schema version. Implemented shared limits: external ID 128, source ID 64, type 64, title 200, description 2000, location label 200 chars, bounded body 32 KiB by configuration. Validate coordinates and timestamp; receive timestamps recorded separately on Agent/backend. Use canonical fingerprint of business fields only; exclude transport metadata, message ID and reception time, use invariant serialization/normalization. Backend recalculates, not blindly trusting fingerprint. REST JSON contract and protobuf share equivalent schema; enum zero UNSPECIFIED rejected or explicitly mapped, timestamp semantics/optional values tested. Never reuse proto field numbers; additive evolution preferred.

Deduplication is by `(SourceId, ExternalEventId)` with payload fingerprint; MessageId also unique. Duplicate same key/payload returns original receipt, including persisted event ID; different payload or MessageId reused for other event is conflict. External producer must reuse its stable ID on retry. If upstream creates a new ID for the same real incident, dedupe cannot infer equivalence. Acknowledge only after local persistence for external source; backend ACK only after SQL business transaction commit. Both gRPC and REST have same semantic receipt: eventId, acceptedMessageId/original correlation, disposition Created/AlreadyAccepted, persisted timestamp. A duplicate arriving from another authorized Agent can carry a different MessageId but resolves to original persisted event; receipt verification uses identity/fingerprint and request correlation, not equality to original message ID alone.

#### Canonical payload contract v1

One `server/contracts/`-owned canonicalizer computes SHA-256 over UTF-8 JSON with a fixed property order and explicit nulls: schemaVersion, sourceId, externalEventId, type, title, description, locationLabel, latitude, longitude, priority, occurredAtUtc. It hashes the original normalized ingestion payload, never the subsequently edited event entity. MessageId, operation/correlation IDs, fingerprints and receive/delivery timestamps are excluded. Validate schema version before canonicalization; new canonicalization rules require a new version, not a silent change to v1.

Source/external identifiers are case-sensitive, nonempty and reject leading/trailing whitespace; configure equivalent SQL Server and SQLite uniqueness/comparison semantics. Other strings preserve exact whitespace and Unicode code points (no implicit trimming, case folding or Unicode normalization). Omitted optional fields and explicit null canonicalize to null; empty string remains distinct where permitted. Coordinates are decimal values with at most six fractional digits, validated without silent rounding and emitted as invariant JSON numbers without insignificant trailing zeroes or negative zero; require both coordinates or neither. Timestamp accepts UTC or explicit offset, normalizes to UTC, requires millisecond precision or coarser, and emits exactly `yyyy-MM-ddTHH:mm:ss.fffZ`; reject finer precision instead of truncating. Priority is the explicitly mapped numeric contract value. REST decimal parsing and protobuf coordinate representation must preserve this accepted domain without binary floating-point drift; choose decimal strings/scaled integers in protobuf rather than an unconstrained double.

Commit shared positive/negative test vectors covering REST/protobuf equivalence, null/omission, empty values, identifier case, Unicode, offsets, precision and schema-version rejection. Agent and Backend use the same canonicalizer and independently calculate the hash from validated fields.

### 4.3 Transport comparison and decision

| Alternative | Advantages | Costs / limitation | Decision |
|---|---|---|---|
| REST JSON | Ubiquitous, easy tooling, debuggable, OpenAPI | Verbose contract and no native durable buffering | Working alternate |
| Unary gRPC | Strong protobuf contract, efficient, deadlines and explicit status | HTTP/2/TLS deployment and proto evolution | Working default |
| Streaming gRPC | Long-lived stream, efficient high throughput | Reconnection/flow-control and per-message ACK/durability complexity | Rejected; small events, low traffic |
| RabbitMQ | Broker buffering, loose temporal coupling, backpressure | Infrastructure, at-least-once consumers, publisher confirms do not equal SQL commit | Alternative; not internal implementation |
| Azure Service Bus | Managed queue, retry/dead-letter facilities | Cloud dependency/cost, no need for assignment | Future alternative |
| Kafka | Durable log, replay/high throughput | Excessive operational and consumer complexity | Rejected |

`IEventTransport` is the single variable delivery boundary, with gRPC and REST implementations selected by startup config. Keyed DI or a simple registered implementation. Both call same backend handler. Transport decision does not depend on whether source was REST or future MQTT. Config default gRPC, REST alternative; switching/restart preserves queue IDs. No dual delivery and no automatic fallback to avoid unpredictable duplicate/retry behavior; explicit failover could be designed later.

Agent is an ASP.NET Core host plus hosted services, rather than pure Worker Service (would need an HTTP server anyway) or a separate Python process (extra ecosystem/contract maintenance). Alternative broker-only Agent architecture would simplify durable queue but make availability depend on remote broker; local SQLite keeps accepting through backend outages at low operational cost. Local disk/machine loss remains a limitation; disk encryption/backup/HA needed beyond demo.

### 4.4 Durable processing sequence

```mermaid
sequenceDiagram
  participant X as External source
  participant A as Agent REST
  participant Q as SQLite
  participant W as Delivery worker
  participant B as Backend
  participant D as SQL Server
  X->>A: POST event + API key + stable external ID
  A->>Q: Validate, insert or find duplicate
  Q-->>A: Durable commit
  A-->>X: 202 + original Agent receipt
  A-->>W: Coalesced wakeup
  W->>Q: Claim due row with lease
  W->>B: gRPC unary or REST + machine JWT
  B->>D: Insert event/history/inbox/outbox atomically
  D-->>B: Commit
  B-->>W: Created or AlreadyAccepted receipt
  W->>Q: Mark delivered with lease fence
```

Worker checks SQLite at startup and periodically; bounded channel carries a wakeup (not event payload). Atomic claim sets lease owner/expiry and increments attempt count; network call outside transaction. Default parallelism 4, deadline 5 seconds, lease comfortably longer (e.g. 30 seconds) with recovery and conditional update fencing. Schedule exponential backoff+jitter, max attempts 20 configurable; no deletion on exhaustion. Transient errors retry; permanent validation/conflict failures dead-letter; auth outage pauses or dead-letters with diagnostics. Manual replay restricted to operator, preserves message ID and audit, resets attempt budget. If payload is wrong, fix at source and create a distinct external ID rather than silently mutate historical dead letter. Retain pending/dead-letter records; cap ingress at configured capacity and return 503 rather than drop. Delivered payload cleanup follows the capacity and retention contract below and preserves deduplication receipts. Queue delivery is at-least-once, not exactly-once. No strict per-source ordering in parallel model (independent incidents); introduce partitioning if future events require ordering.

REST success 201/200 maps to gRPC OK with disposition; REST 400/409/401/403/429/503 map respectively to InvalidArgument/AlreadyExists/Unauthenticated/PermissionDenied/ResourceExhausted/Unavailable, with timeouts classified separately. Temporary backend SQL failure returns unavailable, not false success. Source-facing 202 is acceptance by Agent, not central processing confirmation. Source may inspect its receipt status via a future scoped status endpoint; no promise of immediate backend persistence.

#### Implemented Phase 3 decisions

- Canonical ownership is `server/contracts/CanonicalPayload.cs`, with
  FluentValidation, transport DTOs, protobuf mapping and shared fixed positive/
  negative vectors linked through normal MSBuild items into both hosts/tests.
  Utf8JsonWriter's default escaping is part of v1. REST uses a nested business
  payload plus MessageId/hash; protobuf preserves the equivalent decimal domain
  using optional signed integer microdegrees. Backend recalculation is Phase 4.
- Agent admission resolves immutable receipts, checks outstanding counts/bytes and
  physical watermarks, and inserts the receipt/payload in one standard EF SQLite
  non-deferred serializable transaction. Connection-string busy timeout bounds
  lock contention; WAL is enabled by the awaited initializer. SQLite async APIs
  still execute synchronous I/O. No network work runs inside the transaction.
- A capacity-one `Channel` coalesces wakeups. Four default worker lanes each
  claim at most one item, independently scan at startup/fallback and isolate their
  contexts. Attempts increment on claim. Completion requires the same unexpired
  lease owner; crashed claims recover after expiry. One durable retry budget
  uses configurable exponential backoff with 50–100% jitter and honors a longer
  Retry-After. Auth/config failures dead-letter with safe error codes.
- Standard DI selects REST or gRPC at startup, with no cross-transport fallback.
  Both share machine-token caching/invalidation. One unauthorized-token refresh
  is allowed inside the delivery deadline; automatic message retry is disabled.
  Delivered requires a valid matching Backend persistence receipt.
- `/api/v1/operations/queue` uses its own HTTPS `X-Operator-Key` authentication
  scheme and configured operator ID/SHA-256 digest. Absent digest disables access.
  Source/machine credentials do not authorize queue operations. Summary includes
  per-state counts/bytes and measured capacity; dead-letter pages omit private
  payload. Replay retains identity, canonical payload/hash and original receipt,
  resets scheduling/attempt budget, and appends the operator to `QueueAudits`.
- `QueueAudits` is append-only and references immutable receipts; claim/outcome/
  replay history survives payload cleanup. Cleanup deletes at most 1,000 eligible
  Delivered payloads per interval. Audit and receipts retain demo-lifetime identity
  and can fill storage; physical watermarks are admission controls, not hard quotas.
- MQTT/AMQP options and mapping are explicitly disabled skeletons. Their optional
  `future-brokers` Compose profile mounts standard broker TLS/ACL configuration
  and publishes no host ports. Client certificates, broker DNS SANs, dedicated
  principals and a verified manual-ACK client are prerequisites to future use;
  broker integration and listener acceptance are not claimed.

#### Capacity and retention contract

Required validated Agent options define `MaxOutstandingItems` (row count), `MaxOutstandingPayloadBytes` (sum of stored canonical UTF-8 payload bytes), `MaxStorageBytes` (SQLite main file plus WAL/SHM), `MinFreeDiskBytes`, `DeliveredPayloadRetention` (duration) and `CleanupInterval` (duration). Record chosen demo values during bootstrap; there are no hidden fallback limits. Pending, Processing and DeadLetter rows consume outstanding capacity; delivered payload and retained receipts still consume physical storage. Reject invalid/nonpositive settings and a payload-byte budget smaller than one permitted message. Keep storage and free-space headroom for WAL, commits and recovery; the storage watermark is admission control, not a guarantee of a byte-exact filesystem quota.

Authenticate and validate first, then resolve existing source/external identity before capacity rejection: an identical retry returns its original receipt even when admission is full; conflicting input remains 409. Serialize new-item count/byte checks and insert in the same short SQLite write transaction so concurrent requests cannot over-admit. Storage/space checks additionally reject new work with 503; write/commit failure never produces 202. Retries, lease recovery and operator replay move existing rows without admitting another payload. Cleanup may remove only delivered payload older than retention, never pending/processing/dead-letter data. Preserve a compact source/external ID, MessageId, hash and original receipt tombstone for the demo lifetime, so cleanup cannot re-admit a duplicate. Tombstones may eventually fill storage and halt new admissions; future tombstone expiration needs an explicit producer retry-window contract. Do not assume deleting rows immediately shrinks SQLite files.

## 5. Business workflow and state machine

```mermaid
stateDiagram-v2
  [*] --> New
  New --> Assigned: Assign
  Assigned --> InProgress: Start
  InProgress --> Waiting: Wait
  Waiting --> InProgress: Resume
  InProgress --> Closed: Close
  New --> Cancelled: Cancel
  Assigned --> Cancelled: Cancel
  InProgress --> Cancelled: Cancel
  Waiting --> Cancelled: Cancel
  Closed --> [*]
  Cancelled --> [*]
```

| State | Legal triggers | Roles and invariants |
|---|---|---|
| New | Assign, Cancel | Dispatcher assigns enabled technician; no assignee until assigned |
| Assigned | Start, Cancel | Assigned technician or dispatcher starts; only dispatcher cancels |
| InProgress | Wait, Close, Cancel | Assigned technician/dispatcher waits; dispatcher closes/cancels |
| Waiting | Resume, Cancel | Assigned technician/dispatcher resumes; dispatcher cancels |
| Closed | None | Terminal, read-only |
| Cancelled | None | Terminal, read-only |

Domain `FieldEvent` private setters; `Assign` sets assignee + fires trigger as one operation. `Reassign` only Assigned/InProgress/Waiting, different enabled technician, preserves status and updates history (not transition); explicit assumption to verify. Close only from InProgress (Waiting must Resume first), dispatcher-only, tech can communicate completion in a comment; no separate completion state. These are proposed business choices, not assignment text. Cancel active event by dispatcher, resolves pending requests. Terminal events immutable except related inbox read state. Priority editable by dispatcher on active events only; comments append-only on active events, dispatcher or currently assigned technician. Initial New audit row records machine actor and UTC time, all later changes record user and previous/next data. Use SQL rowversion to reject concurrent mutations; assignment/reassignment and request decisions atomic.

**Custom vs Stateless:** for six states a native switch over (state, trigger) is clear, dependency-free and valid. Stateless selected for explicit triggers, guards, permitted trigger discovery and generated Mermaid graph as workflow grows. Keep library local to domain and create state machine per entity/operation as needed; no shared mutable state machine singleton. Do not use async entry/exit callbacks for I/O. Authorization and resource ownership in handler, deterministic invariant checks in domain. Test every state × trigger, valid/invalid assignment/reassignment, terminal states and actor rules; generate graph from configuration to detect drift.

### Assignment requests and visibility

Assignment says technicians see only their own assigned events but can request a free event. To reconcile, permit a separate minimal unassigned-event summary (ID, title suitable for sharing, priority, category; no detailed description/location/history) for New events. If titles may be sensitive, expose safe category label instead. Technician submits a pending request, can withdraw. Dispatcher approves/rejects; approval atomically assigns only if still New and rejects other pending requests. Direct assignment/cancel also resolves pending requests. One pending request per technician/event, concurrency token and unique filtered index; simultaneous approvals yield one winner. No self-assignment bypass. Old assignee loses event detail/history access after reassignment; removal notice generic. Existing personal inbox record can persist but must not leak current private details.

### Authorization matrix

| Capability | Dispatcher | Technician |
|---|---|---|
| All active and historical events | Yes | No |
| Own assigned active/historical event | Yes | Yes, current assignment only |
| Minimal unassigned summaries | Yes | Yes, request purpose only |
| Assign/reassign, approve/reject request | Yes | No |
| Start/wait/resume | Yes | Own active assignment |
| Close/cancel, priority | Yes | No |
| Add comments | Active events | Own active assignment |
| Request/withdraw assignment | No | Own request for New event |
| Technician presence and workloads | Yes | Own view only |
| Notification inbox, ACK/read, subscription | Own | Own |

## 6. Data model, persistence and migrations

```mermaid
erDiagram
  USERS ||--o{ EVENTS : assigned_to
  EVENT_SOURCES ||--o{ EVENTS : originates
  EVENT_SOURCES ||--o{ AGENT_SOURCE_GRANTS : allowed
  EVENTS ||--o{ EVENT_HISTORY : audits
  EVENTS ||--o{ EVENT_COMMENTS : contains
  USERS ||--o{ EVENT_COMMENTS : authors
  EVENTS ||--o{ ASSIGNMENT_REQUESTS : requests
  USERS ||--o{ ASSIGNMENT_REQUESTS : requests
  USERS ||--o{ USER_NOTIFICATIONS : receives
  EVENTS ||--o{ USER_NOTIFICATIONS : concerns
  USER_NOTIFICATIONS o|--|| OUTBOX_MESSAGES : may_schedule
  USERS ||--o{ PUSH_SUBSCRIPTIONS : owns
  USER_NOTIFICATIONS ||--o{ NOTIFICATION_DELIVERIES : attempts
  PUSH_SUBSCRIPTIONS ||--o{ NOTIFICATION_DELIVERIES : targets
  USERS ||--o{ COMMAND_RECEIPTS : performs
  COMMAND_RECEIPTS o|--o{ USER_NOTIFICATIONS : deduplicates
  USERS ||--o{ PUSH_SESSION_BINDINGS : authenticates
  PUSH_SUBSCRIPTIONS ||--o{ PUSH_SESSION_BINDINGS : eligible_via
```

Identity/OpenIddict tables omitted from simplified ERD. Assignee nullable; audit actor may be machine rather than a User FK; inbox may reference event but cannot grant access to it. Outbox may be archived after processing; a notification-delivery work item references one inbox row, whereas live-invalidation work has no inbox row. Each push delivery targets one subscription; SignalR/user ACK tracked on notification/outbox.

| SQL Server table | Core fields / constraints |
|---|---|
| Identity users/roles + OpenIddict tables | Framework-owned password hashes, roles, clients, authorizations, tokens; user enabled status; no custom password or refresh-token tables |
| EventSources, AgentSourceGrants | SourceId PK, display name, enabled; AgentClientId+SourceId unique, authorization boundary |
| Events | Id UUIDv7 PK, MessageId unique, SourceId FK, ExternalEventId, PayloadHash, type/title/description/location, priority/status, nullable AssignedTechnicianId FK, OccurredAt/ReceivedAt/UpdatedAt UTC, RowVersion; unique (SourceId, ExternalEventId), indexes (Status, UpdatedAt), (AssignedTechnicianId, Status, UpdatedAt) |
| EventHistory | Id, EventId FK, action, old/new state, old/new assignment/priority where relevant, actor type/id, timestamp, reason optional; index (EventId, timestamp, Id); append-only |
| EventComments | Id, EventId, AuthorUserId, Text (bounded), CreatedAt; append-only, index (EventId, CreatedAt) |
| AssignmentRequests | Id, EventId, TechnicianId, Status, RequestedAt, DecidedAt/By, RowVersion; filtered unique pending (EventId, TechnicianId), index (Status, RequestedAt) |
| UserNotifications | Id, recipient UserId, EventId nullable, Kind, safe title/message, business operation ID, nullable CommandReceiptId, CreatedAt, AcknowledgedAt, ReadAt; unique (CommandReceiptId, UserId, Kind) for commands and (OperationId, UserId, Kind) for ingestion/legacy rows using complementary filtered indexes; inbox index (UserId, CreatedAt) |
| OutboxMessages | Id, WorkKind (NotificationDelivery or LiveInvalidation), nullable NotificationId FK (unique when non-null), OperationId, safe invalidation payload/audience for live work, stage, AcknowledgementEligibleAtUtc, AcknowledgementDeadlineUtc, Attempts, NextAttemptAt, lease owner/expiry, last error, processed timestamp, concurrency token; due work index |
| PushSubscriptions | Id, UserId, device ID, Data Protection encrypted endpoint URI and p256dh/auth, endpoint hash unique, enabled, created/updated timestamp; protect capability URL and keys, index UserId |
| NotificationDeliveries | Id, NotificationId, SubscriptionId, stage, attempt count, next attempt, last error, provider acceptance timestamp, lease; unique (NotificationId, SubscriptionId) |
| CommandReceipts | ActorUserId + OperationId primary key, Id alternate key for notification FKs, command kind/target, canonical request hash, safe result/created IDs, CompletedAt; committed with the command and retained for demo lifetime |
| PushSessionBindings | SubscriptionId + server-validated SessionId unique, UserId, active/revoked timestamps; FK to subscription and indexed by session; session identity derived from authentication, never an arbitrary device ID |

SQL uses `datetimeoffset(7)` UTC, FK restrictions to retain audit history, max lengths and no broad domain cascade deletion. Framework-owned Identity/OpenIddict relationships retain their normal conventions. Use deterministic order for pagination and audit (timestamp + ID). Event rowversion is opaque bytes, not a numeric sequence; don't parse as a JS number or compare Base64 lexically. UI re-fetches authoritative state and fences stale responses.

The independent SQLite schema has `QueuedEvents` (payload, UTF-8 byte count, status, attempts, due time, lease, error and timestamps) and immutable `IngestionReceipts` (MessageId, source/external identity, fingerprint, accepted time). A composite FK binds each payload to its receipt identity; deleting delivered payloads preserves deduplication receipts. SQL identifiers use `Latin1_General_100_BIN2`; SQLite uses `BINARY`. Domain/ingress validation rejects edge whitespace without Unicode normalization. SQLite timestamps use a normal EF value converter to UTC ticks, allowing due-time ordering in SQL; queue updates advance an application-managed GUID concurrency token. SQLite has no native rowversion or sortable DateTimeOffset support. WAL and a persistent volume support later durable admission; Phase 3 now implements atomic admission, fenced delivery/recovery and cleanup. There is no cross-database distributed transaction.

### Demo migrations (decision superseding separate executable)

Use normal EF Core `dotnet ef migrations add`, commit generated migration files + model snapshot. The migrations are not generated dynamically at runtime. Demo config explicitly enables a startup initializer that awaits SQL availability, calls `Database.MigrateAsync()` in a scope, seeds roles/demo users/source grants/OIDC clients idempotently, then starts accepting requests/workers. For Agent, apply its own SQLite migrations first. Log applied migrations and errors; fail if schema not usable. EF maintains `__EFMigrationsHistory`; EF Core 9+ includes migration lock, but do not treat that as eliminating all production deployment risks. Do not use EnsureCreated together with migrations or auto-drop databases. A fresh SQL volume starts from initial migration; later starts only apply pending changes, preserving data. For native debug manual `dotnet ef database update` is an option. See plan Phase 1 for exact example commands.

**Why not a separate executable now?** Additional project, build/deployment orchestration and dependency direction for a single demo instance offer little return. Runtime migration requires DDL privileges and may cause startup contention, so keep disabled by default outside demo, use migration bundle or reviewed idempotent SQL in controlled deployment with a separate privileged identity. In production consider backups, rollback/forward-fix, expand/contract changes and multiple replicas. The migration bundle is already a standalone executable produced by EF tooling; no need to develop one. Local SQLite schema migration is a separate deployment concern, with backup/upgrade policy.

Phase 1 startup uses an awaited hosted initializer before serving. Backend initialization uses a one-minute cancellation budget and three provider-managed transient retries; permanent schema errors fail startup. System databases are rejected. Both hosts default `Database:ApplyMigrationsOnStartup=false`; Compose explicitly enables it and uses `FieldEvents` rather than `master`. Initialization checks migration history and probes owned tables. Demo seeding is separately opt-in and reads credentials from external configuration. It creates missing records, preserves stored passwords/disabled users/client credentials, and rejects an existing Agent secret mismatch. It does not reset databases or rotate credentials. Phase 1 introduced core stores; Phase 2 now registers the real identity server and validation middleware.

## 7. Identity and security

Three distinct identity classes: human dispatcher/technician, Agent service client, external source. No shared super-token.

### Implemented Phase 2 decisions

- All account UI is Angular, with separate TS/HTML/SCSS files and no Razor UI.
  The account antiforgery endpoint supplies the standard request token/HttpOnly
  cookie; login validates it before Identity password and lockout checks.
  Native end-session form submission returns through OpenIddict after CSRF
  validation. Exact-origin credentialed CORS supports same-site HTTPS origins;
  the cookie authorizes server SSO, while operational APIs require bearer tokens.
- Access tokens are signed, unencrypted JWTs for the API audience. Codes and
  refresh tokens stay encrypted/library-managed. Local validation checks issuer,
  signature, audience, expiry, token entry and authorization entry. Human
  policies also check enabled users and absolute session eligibility. Role and
  ownership probes verify these policies before business endpoints exist.
- Each fresh login creates a permanent OpenIddict authorization. Its creation
  date anchors the absolute deadline; its ID is stored in the protected cookie
  and attached using `SetAuthorizationId`. The public `sid` derives from that
  record. Eligibility uses validated authorization identity, subject, status,
  creation date and enabled user, never a client-provided session/device ID.
  Refresh/SSO retain this identity and cannot extend its deadline. `prompt=login`
  and `max_age` can require fresh credentials. Logout revokes this authorization
  and its push bindings, preserving other device sessions. Subsequent human API
  access is denied immediately; in-flight work may finish. Role changes require
  renewed claims or explicit session revocation.
- Rolling refresh has zero reuse leeway. Consumed-token replay rejects and
  revokes the authorization chain. A real SQL test exposed overlapping validation
  before redemption. The standard ASP.NET Core concurrency limiter now covers
  the whole token request before authentication: one permit, bounded queue
  (32), standard request timeout (30 seconds), body limit (16 KiB). There is no
  custom token minting/rotation. This boundary assumes one identity-server
  instance; multiple replicas require verified shared coordination.
- Angular uses the pinned OIDC library's `OAuthStorage` extension point. Only
  namespaced nonce/PKCE correlation uses session storage, including navigation
  through Angular sign-in; callback processing clears it. Tokens/claims stay
  in memory. Renewal has one promise in flight; failure/logout clears state.
  Bearer attachment accepts only the configured API HTTPS origin/API path.
  Code flow validates state/nonce through the protected token endpoint; API JWT
  authorization remains server-side. Standard lazy routes keep authentication
  dependencies out of the initial bundle. Bootstrap grid already supplies the
  spacing utilities, so its duplicate full utilities import was removed without
  weakening budgets.
- Development uses the framework's persisted user certificate store, retained
  in Compose's `backend-identity-keys`; Data Protection has its own volume.
  Production requires separate explicit signing/encryption certificates. New
  native host-instance tests verify existing cookies/access/refresh tokens with
  the same stores. Development directories belong to the app user; production
  at-rest key protection and rotation remain operating responsibilities.
- Agent uses the official OpenIddict noninteractive client, one token cache,
  a redirect-disabled REST handler and gRPC call credentials. Issuer identity
  stays public while the token endpoint uses the configured internal Backend
  route. Source authentication stores only SHA-256 digests, compares them in
  constant time and derives SourceId from the key. The raw demo key belongs to
  the operator/source caller; Agent receives only the digest. Authentication
  probes enforce rate/body limits, including chunked bodies, without acknowledging
  durable admission. Phase 3 now implements Agent ingress and transport consumers;
  Phase 4 now implements Backend ingestion and the dispatcher hub; workflow/push consumers and their checks are implemented in Phases 5–6.

**Human JWT:** ASP.NET Core Identity for users, roles, password hashing, lockout; embedded OpenIddict server issues real JWT access tokens using standards-based OIDC. SPA authorization code + PKCE, state/nonce, registered redirect URIs and refresh scope; Angular sign-in/sign-out UI with CSRF-protected Identity account APIs, not server-rendered pages. Prefer library rolling refresh rotation, token storage and reuse handling over implementing custom issuance/rotation. Demo defaults access 10 min and refresh session absolute 7 days; enforce/verify with library settings and tests (if not supported directly, document the supported mechanism before implementation). Access tokens contain subject/role/scope and intended audience, not private event data; issuer/signature/expiry/audience validated. Use signed JWT (configure encryption appropriately for validator; do not mistake ASP.NET Identity's proprietary bearer tokens for JWT). Browser tokens in memory, temporary redirect correlation only in session storage; reload can reauthorize via secure hosted session. CSRF protection on cookie-based Angular login/logout requests, secure HttpOnly cookies, SameSite, exact SPA-origin CORS for direct cross-origin requests; no wildcard credentials; validate WebSocket Origin separately. Rate-limit login, disable public registration. Logout clears stores/hub/subscription, revokes refresh/auth session; existing access token can remain valid until short expiry unless token-entry validation/revocation is configured.

**Agent JWT:** confidential OAuth client credentials, short-lived token for `events.ingest`, cached/refreshed without human credentials, no refresh token. Source grants checked server-side; gRPC authorization metadata and REST bearer header. A different identity authorizes local dead-letter replay. External source REST key is high entropy per source, hash comparison constant-time, HTTPS, rate limiting, revocation/rotation configuration. Never accept SourceId from body as authentication. MQTT/AMQP future credentials and ACLs tied to source identity. No hardcoded passwords, certs, VAPID secrets, keys in Git or logs.

**Alternatives:** custom JWT issuance would be smaller initially but increases auth correctness burden; Identity default opaque/proprietary bearer token doesn't satisfy selected JWT requirement. Keycloak/Entra are valid alternatives, but embedded standards library avoids another running identity container/cloud dependency. Cookie-only/BFF can better protect SPA tokens, but user selected JWT API authentication; document browser XSS residual risks and use CSP, dependency review, Angular sanitization and no untrusted HTML. SignalR access token factory uses current valid JWT; browser WebSocket/SSE may require query token, restrict extraction to hub path and redact from logs, close on expiration, reconnect with fresh token. Server groups/recipient identity derived from validated principal. All API and hub authorization enforced server-side; Angular guards only UX. Push subscription endpoints are untrusted URLs, prevent SSRF by trusted provider allowlist and outbound restrictions (no private/internal destinations or redirects); do not send secrets to arbitrary endpoints.

## 8. Notification architecture

### 8.1 Persistent inbox, outbox and audiences

Every relevant business mutation creates event/history, per-recipient inbox row and outbox work in a single transaction. Also persist a separate live-invalidation work item per relevant operation, including when no personal inbox recipient exists (for example, priority changes to an unassigned event). The worker broadcasts safe invalidation hints to authorized groups/users; invalidation does not require ACK or push. This avoids tying UI synchronization to the existence of personal notifications. For the small demo user count this bounded fan-out is simple. Larger systems could atomically persist one domain outbox event and fan out idempotently later. SQL worker claims due work with atomic conditional update or locking strategy, leases/fences, network outside transaction. Outbox at-least-once; notification ID dedupes client and inbox. Retrying after crash may send duplicate; no exactly-once claims. Work stages Pending → SignalR attempted / AwaitingAck → PushDue or Completed, with per-subscription retries and dead letters/terminal failure state. ACK is an authenticated application-level acknowledgement, not delivery success from SignalR itself.

| Business event | Inbox/notification recipients | Live invalidation |
|---|---|---|
| New external event | All enabled dispatchers | Dispatcher grid; available summary refresh for technicians |
| Assigned | Assigned technician | Dispatcher grid and workload, new technician assignments |
| Reassigned | Old technician (generic removal), new technician | Dispatcher + both technician lists |
| Status changed by technician | Dispatchers | Dispatcher + assigned tech |
| Status/priority changed by dispatcher | Assigned technician if any | Dispatcher + assigned tech |
| Technician comment | Dispatchers | Relevant event details |
| Dispatcher comment | Assigned technician if any | Relevant event details |
| Claim request | Dispatchers | Request lists |
| Claim decision | Requesting technician; other rejected claimants | Relevant request lists; assignment notice when approved |
| Closed/cancelled | Assigned technician if any, pending claimants as appropriate | Dispatcher + authorized technician |

Available-event queries also receive a generic, data-free invalidation whenever an event enters or leaves the New/unassigned set, or its shareable summary changes. Assignment (including approved requests) and cancellation of New events therefore refresh all authorized technician available lists, not only the assigned technician. This invalidation does not grant event detail access or create personal inbox/push notifications.

Server validates recipients at dispatch time where sensitive access could have changed. Notification payload is generic, safe even if permission changed; no description/location or untrusted deep link. Live messages contain notification ID, kind, event ID as appropriate and invalidation hints, not private entity snapshots to broad groups. Available-list invalidation generic; old technician receives removal without detail. Business actor can receive UI synchronization without redundant personal notification. Avoid multiple equivalent notifications per operation/recipient/kind. Read history is separate from delivery receipt.

### 8.2 Online vs browser closed

```mermaid
flowchart TD
  X[Committed inbox and outbox] --> P{Any active connection?}
  P -->|Yes| E[Persist ACK eligibility and deadline]
  P -->|No| W[Schedule Web Push]
  E --> S[SignalR notification outside transaction]
  S --> A{Authenticated ACK by deadline?}
  A -->|Yes| C[Complete planned delivery]
  A -->|No| W
  W --> R{ACK received before send?}
  R -->|Yes| C
  R -->|No| U[Send to active subscriptions independently]
  U --> D[Record provider acceptance or retry / disable / terminal]
  D --> C
  C --> I[Inbox remains until retention policy]
```

Presence registry is concurrent mapping userId→connectionIds; online iff one live connection. Handle multiple tabs, eventual disconnect detection, server restart resets presence, reconnect fetches snapshots. Presence is a routing hint only. When connected, send SignalR, await durable user-level ACK with default 5s deadline. To avoid racing ACK, create ACK-eligible durable state before sending; process ACK regardless of send record stage, never overwrite existing ACK on worker completion. If disconnected or deadline expires, push active subscriptions unless ACK already committed. Race between check/send may still create duplicate; notification ID/tag and client dedupe. Any one tab ACK satisfies user-level notification in this demo (not per-device guaranteed delivery). Client acknowledges after merging inbox/renderable state, not upon socket arrival; read marker only on explicit view/read. No subscription or denied permission means inbox still works; no guarantee of OS banner. SignalR changes and inbox reload on connect/reconnect prevent lost UI state; use initial retry + automatic reconnect, refresh authoritative API after buffered live invalidations, dedupe IDs.

### 8.3 Web Push

Angular Service Worker `SwPush` requests permission from explicit user gesture; VAPID public key client, private key server; persistent endpoint/p256dh/auth and device ID mapped to authenticated user. Reconcile on subscription change, logout and new login; no shared browser subscription reassigned without authenticated ownership/revocation. Push endpoint 404/410 disables; 429/5xx transient backoff; per-subscription independent retry and final state. Provider acceptance not proof of visible notification. Notification content generic, `tag` from notification ID, default click action in `notification.data.onActionClick` opens/focuses same-origin route (inbox or event detail). When closed, service worker receives provider push and handles click, unlike SignalR; browser/OS may suppress closed-process push depending on settings. On click, authorize and login if needed, fall back to inbox if event access removed. Service worker caches app shell only, never private API responses/identity/token pages. No custom cryptography or push protocol implementation. Manual real push test uses a supported secure browser with network permission, reports browser/OS/actual closed-tab vs fully exited conditions; deterministic automated tests use fake push transport and verify fallback scheduling/deep link. No universal fully-terminated browser guarantee.

### Implemented Phase 6 delivery and security boundaries

`OutboxStore` commits ACK eligibility and the configured five-second deadline
before SignalR. Disconnected recipients enter PushPending immediately. ACK is
own-user/idempotent, completes planned notification work and never marks read;
read is a separate endpoint. Rowversion/lease-owner/lease-expiry conditions fence
worker updates. Recovery after either send crash window preserves the deadline.
`PushFallback` atomically completes its fenced outbox work and creates unique
per-notification/subscription rows; no network runs in these transactions.
`PushDeliveryWorker` leases independent rows and rechecks ACK and real session
eligibility before the bounded external send. Accepted means provider acceptance;
404/410 disable, 429/5xx retry, Retry-After is a lower bound. In-flight sends may
race later ACK/logout and cannot be recalled; generic payloads and UUID tags limit
impact. No exactly-once or visible-toast guarantee is claimed.

`Lib.Net.Http.WebPush` 3.3.1 (MIT, pinned centrally) owns standard VAPID/AES128GCM encoding. Persist VAPID
secrets externally and retain the existing Data Protection key volume. Typed
HttpClient disables redirects, proxies and endpoint-bearing HTTP loggers. Enrolled
URLs require trusted provider DNS names, HTTPS/443 and valid subscription keys.
DNS is revalidated at actual socket connection and pinned to a public address;
private, loopback, mapped-private and transition/documentation ranges are denied.
Normal TLS validation remains enabled. The public configuration endpoint exposes
only enabled/public-key fields; own-subscription lists expose hashes and binding
status, never endpoint capabilities or encrypted keys.

`PresenceMonitor` rechecks valid sessions, enabled users and token expiry every
five seconds; normal SignalR disconnect/heartbeat handling covers physical loss.
Dispatchers receive presence invalidations and refetch technician reads. Multiple
connections count once per user; the last eligible disconnect reports Offline.
This is a single-instance registry, not a distributed presence service.

The generated SDK owns push configuration/enrollment/delete, notification ACK and
read calls. `SwPush` prompts only on explicit enable. Session changes cancel stale
reads/enrollment completions; provider subscription changes retire the obsolete
binding and ask for explicit enable. DELETE disables this browser's bindings;
logout revokes only its actual authorization/session and preserves others.
Logout returns `X-Push-Unsubscribe-Allowed` so native cleanup cannot cancel another
eligible session. Offline logout clears local credentials and explicitly reports
unconfirmed remote revocation. Endpoint conflicts never transfer ownership by a
caller-supplied device label; explicit enable replaces the browser subscription.

Notifications contain only generic title/body, UUID tag and a fixed same-origin
`/notifications` target. Validated OIDC additional state returns this one allowed
route to the role workspace/inbox; event links always reauthorize. Service-worker
asset caching remains app-shell-only with empty private API dataGroups. The EF
migration `20261127210711_AddNotificationAcknowledgementAndProtectedPushStorage`
adds nullable deadline fields and widens protected-secret columns without deleting
rows. Its Down migration narrows columns and can reject larger protected values;
prefer reviewed forward correction rather than deleting enrollment data.

### Push subscription session lifecycle

Separate browser endpoint ownership from authenticated-session bindings. A subscription has one owning user; one browser endpoint may have multiple active bindings only for that same user. The Backend derives the binding's session identifier from validated authentication and framework authorization/session records; client device IDs are labels, not proof of session ownership. Persist only binding identity/state, not raw tokens. Resolve and verify the OpenIddict claim/session mapping in Phase 2; do not invent an unvalidated `sid` claim.

Single-session logout revokes its binding server-side as part of local logout, independently of whether browser unsubscribe succeeds; other active sessions/devices remain eligible. Push senders recheck current ownership and active session bindings immediately before sending. Session expiration/revocation also removes eligibility, with bounded cleanup as housekeeping rather than the security check. An endpoint with no eligible bindings is retained disabled until cleanup or an authenticated re-registration. Local in-memory tokens lost on reload can reauthorize and register a new validated binding.

If another user signs into the same browser, do not transfer an existing endpoint using device ID or possession of its URL. The client unsubscribes the old browser subscription, clears local registration state and requests a fresh subscription through a user gesture when required. Register only a newly issued unowned endpoint for the new user; if the browser returns an endpoint still owned by another user, reject safely and present re-enrollment instructions. If logout cannot reach the server, clear local state and attempt browser unsubscribe, but explicitly report that remote revocation is unconfirmed until the session expires or is revoked. A push already handed to the provider may still arrive; generic payloads and access checks on click remain mandatory.

## 9. Frontend architecture and design

Angular 22 standalone, English UI, role-based lazy loading. Root `client/` owns its package manifest, Angular CLI configuration, assets, generated API SDK and tests. The SDK uses a configured absolute Backend API URL; SignalR and OIDC use their configured Backend URLs. Service worker and notification deep links belong to the SPA origin, not the API origin. Feature stores use private writable signals, readonly signals and computed derivations; RxJS for cancellable requests and SignalR streams. Use functional interceptors/guards, inject(), signal inputs, output(), built-in template flow, zoneless change detection. Use stable Signal Forms for supported Material controls; typed Reactive Forms fallback for control compatibility; do not mix form paradigms in one form without explicit adapter. Generated Angular HttpClient SDK from versioned OpenAPI spec, pin generator and verify reproducibility; feature-facing services/stores wrap generated calls, no edits to generated files. Use consistent errors, refresh/version conflict handling, debounced filters and stable IDs. No global NgRx or excessive abstractions. Browser JWT handled by OAuth client, not global persisted tokens.

### Implemented Phase 7 frontend integration

The existing generated SDK/absolute API origin and current-JWT SignalR wiring
remain authoritative. Standard endpoint error metadata and host tests extend the
contract drift gate; generator/version/configuration and CI are retained. Material
color-scheme tokens and AG Grid theme modes share one readonly theme-preference
owner; only a non-sensitive light/dark preference is stored. Feature colors use
Material tokens. Native Signal Forms own available-title search; existing typed
Reactive Forms remain for command/authentication/selection workflows.

The workspace owns routed-content focus and window-focus refresh; native RxJS
lifetime cleanup removes listeners. Snapshot cancellation reconciles in-flight
invalidations instead of applying untrusted private entity hints. Mobile cards,
table/grid bounds, keyboard navigation, dialog focus restoration and explicit
loading/error/retry states are verified against production output in plan section
6.11. Native skip targets and current-page semantics support keyboard use without
new routing or accessibility frameworks. See [Material theming](https://material.angular.dev/guide/theming)
and [AG Grid theme modes](https://www.ag-grid.com/javascript-data-grid/theming-colors/).

### Application version updates and cache boundaries

Public client configuration is selected at build time from
`client/src/environments/environment.ts` or `environment.development.ts`; the
development build uses an Angular file replacement; the default file targets
production. Changing endpoint values
requires rebuilding the client, and these files contain no secrets. Each .NET
host uses `appsettings.json` plus Development/Production JSON overrides and
higher-priority environment/user-secret providers. Required production values
remain unset until deployment supplies them. Roslyn checks are inherited through
root project properties and run during ordinary builds; executable tests live in
the .NET test projects, Angular unit suites or Playwright, not in probe scripts.

`assetGroups` prefetches the hashed app shell and uses lazy installation/update for optional media. The injected `AppUpdateService` observes `SwUpdate` with injector-bound subscription cleanup. `VERSION_READY` shows an accessible save-work/reload prompt; only an explicit user action performs a full page reload. Do not call `activateUpdate()` beneath an active page or force a reload during an operational workflow. Failed downloads leave the current session running; unrecoverable versions offer a separately worded recovery prompt. A real two-version service-worker browser test proves the old document remains active until confirmation and the new version loads afterward.

Nginx sends `Cache-Control: no-cache, no-store, must-revalidate` for `ngsw.json`, `ngsw-worker.js` and `index.html`. The shared security-header include is applied at server level and in cache-specific locations so CSP/nosniff are preserved. `dataGroups` remains explicitly empty: event, inbox and identity/token responses are not cached. Public Angular settings are compiled from typed environment files and contain no secrets. Dynamic API data uses the authoritative reads/live reconciliation design below; network-first caching is not a substitute for real-time correctness or authorization. Any future public reference-data cache needs an explicit privacy/staleness contract.

### Screen inventory

| Route | UI / interaction |
|---|---|
| `/dispatcher` | Metrics, active AG Grid Community table, status/priority, technician workload and online/offline indicator |
| `/dispatcher/events/:id` | Event details, history timeline, comments, assignment/reassignment dialog, status/priority actions |
| `/dispatcher/technicians` | Searchable technician list, presence, current assignments |
| `/dispatcher/requests` | Pending and historical assignment requests, approve/reject |
| `/technician` | Mobile-first cards of assigned events, status indicators, inbox badge |
| `/technician/events/:id` | Details/history/comments, start/wait/resume, permission-filtered actions |
| `/technician/available` | Safe unassigned summaries, request button, own requests and withdraw |
| `/notifications` | Own persistent inbox, unread count, mark read, safe deep links, push permission settings |
| `/auth/callback` | OIDC flow completion, safe return route |

Material toolbar/sidenav/dialog/snackbar/chips/forms/cards/list, CDK accessibility, AG Grid Community on dispatcher table only, Bootstrap grid/spacing utilities (avoid Bootstrap JS and conflicting component CSS), Material and AG Grid themes light/dark. Technician layout adapts to phone width. AG Grid uses stable `getRowId`, Community client-side grid for loaded data plus server-side pagination via external pager where needed (no Enterprise server-side row model); server filters/sort allowlist. Show empty/loading/error/reconnecting states, keyboard focus, labels, responsive sizing and color-independent state indicators. Store light/dark preference locally; no sensitive cached event data.

Live flow: register handlers and connect, buffer invalidations while fetching initial snapshot, reconcile/refetch by IDs and event versions; dedupe notifications, prevent older HTTP responses overwriting newer state (request generation/cancellation), refresh after reconnect/focus and own mutation. Event rowversion treated as opaque. Presence snapshots refreshed with live changes. Reassignment invalidation removes old technician row immediately and server reauthorizes future reads. Full-page refresh not required; targeted data reload is valid real-time UX.

## 10. Failure modes and operational design

| Failure | Behavior and limit |
|---|---|
| Backend or SQL offline | Agent accepts only after durable local commit, retries or retains dead letters; capacity limit returns 503 |
| Agent crash before/after SQLite commit | Before commit no 202; source retries same external ID; after commit recovery scan delivers |
| Backend commits but ACK lost | Retry same identity; SQL unique constraints + fingerprint return existing receipt |
| Agent disk lost/corrupt | Local queue not protected against physical loss; backup/HA future, fail ingestion safely |
| Backend transaction fails | No partial business/history/inbox/outbox; retry with same ID |
| Outbox process crashes | Lease recovery; duplicate notification possible, dedupe by ID and durable ACK |
| Browser connection lost | Presence eventually changes; push fallback, inbox and authoritative reconnect snapshot |
| Push provider outage or user denies | Independent retry or terminal failure, inbox still accessible |
| Concurrent assignment/status change | Rowversion conflict 409, refresh; no lost update |
| Bad credential or revoked source | Reject/diagnose; no infinite blind auth retries |
| Migration failure | Fail startup/readiness, preserve volumes, review migration; never auto-reset |
| Broker unavailable | No effect on default REST/gRPC flow; future skeleton disabled |

Structured `ILogger` fields: correlation/MessageId, EventId, source ID (non-secret), transport, attempt, outcome, elapsed, worker state. Never log payload/private fields, bearer tokens, API keys or push endpoints. `/health/live` process and `/health/ready` persistence/schema; Agent exposes backlog and backend reachability separately so local ingestion remains available when backend offline. No Prometheus/Grafana/Aspire required now. Production would require distributed presence/SignalR scale-out, lease concurrency verification, high availability, real alerting, key rotation, backup, retention and privacy review. Single-instance scope explicit.

## 11. Offline technician bonus — design only

Future PWA persists authorized assigned-event snapshot and pending commands in IndexedDB, partitioned by user/device with expiration and cleanup on logout; protect sensitive cached data and avoid storing tokens. Offline actions have operationId, eventId, expected version, action payload, timestamp; queue while offline, render pending state distinctly. On reconnect authenticate, synchronize authoritative snapshot and submit queued operations in dependency order with idempotency key and optimistic concurrency. Backend validates current assignment and state, returns accepted/conflict/forbidden; never blindly last-write-wins. If event reassigned while technician offline, reject local mutations, purge obsolete detail and show conflict; safe comments may be merged only if still authorized and explicit policy permits. UI distinguishes accepted, rejected and manual review. Handle reauthentication, retries, duplicates, device storage limits; service worker app shell alone does not implement offline domain sync. No code for this bonus in selected scope.

## 12. Architecture decision register and trade-offs

| ADR | Selected | Alternatives considered / why not |
|---|---|---|
| 01 Runtime | .NET 10 LTS / C# 14 | .NET 11 newer, less established ecosystem; use supported stable LTS |
| 02 API | Carter thin layer on Minimal APIs | FastEndpoints stronger conventions and pipeline, but more abstraction; plain Minimal API also valid, Carter adds modular discovery |
| 03 Structure | Vertical slices + single backend | Clean Architecture multi-project/MediatR increase indirection; microservices unwarranted by load/domain |
| 04 Data | SQL Server + EF Core direct | Dapper manual mapping/SQL useful for complex reads but not needed; repository wrappers duplicate DbContext |
| 05 Validation | FluentValidation + domain | Native .NET 10 validation valid; FluentValidation richer explicit reusable input rules across transports |
| 06 Migrations | Demo startup migrations, production bundle/script | Separate migrator project overhead; manual CLI valid but less convenient demo |
| 07 Agent | .NET web host + durable queue | Python alternative adds ecosystem, Worker-only host still needs REST server; remote broker dependency avoided |
| 08 Transports | REST external, gRPC/REST internal; MQTT/AMQP stubs | Streaming/broker/Kafka alternatives in section 4, no throughput requirement |
| 09 Reliability | SQLite + bounded wakeups + leases, idempotent receipts | In-memory channel loses events; broker improves central durability but adds infrastructure |
| 10 State machine | Stateless | Native transition map simpler but less future workflow tooling; no side-effect callbacks |
| 11 Auth | Identity + embedded OpenIddict JWT (proposed) | Custom token server high security risk; Keycloak/Entra extra service/provider; Identity proprietary bearer not JWT |
| 12 Notifications | Outbox + inbox + SignalR + push ACK fallback | Direct post-commit send has crash window; SSE simpler unidirectional but SignalR user groups/reconnect fit; no polling-only |
| 13 Angular | 22 + native signals/RxJS | NgRx overhead; stable modern APIs, fallback forms for compatibility |
| 14 UI | Material/CDK + Bootstrap utilities + AG Grid Community | Custom UI redundant; Enterprise grid licensing unnecessary; avoid overlapping component frameworks |
| 15 Deployment | Compose, independent API/Agent executables and root SPA with separate static server and direct HTTPS API | Integrated ASP.NET SPA hosting or same-origin gateway simplifies CORS but couples hosting or adds proxy routing; independent SPA allows separate releases and debugging. Aspire/Kubernetes unnecessary; brokers optional. |
| 16 Tests | Real provider integration + Playwright | Unit-only insufficient to prove concurrency/reliability; mocks for external delivery failure only |
| 17 Public issuer and internal routing | One fixed public issuer; explicit HTTPS endpoints per network profile | Container localhost identifies the Agent itself. Use Backend's internal TLS name for machine endpoint calls while preserving the canonical public issuer in issued tokens and validation. Avoid a second issuer, custom DNS/hosts edits or TLS bypass. Phase 0 verifies alias behavior with real OpenIddict middleware and internal HTTPS connectivity; Phase 2 must verify it on the real identity endpoints. |

Decision 17 distinguishes issuer identity from endpoint location, as modeled in
[OAuth authorization-server metadata](https://www.rfc-editor.org/rfc/rfc8414.html#section-2).
The Agent's machine client uses explicitly configured trusted internal endpoints;
issuer validation stays fixed to the public identifier. Browser discovery remains
public. Phase 2 must enforce this on actual issuance/validation, not infer an
issuer from whichever Host header reached the Backend.

## 13. Requirements coverage and acceptance

| Assignment section | Planned coverage |
|---|---|
| 2a Agent: multiple sources, two alternatives, auth/outage/extension | REST implementation, MQTT/AMQP skeleton, comparison and durable retry |
| 2b Backend: real-time events, state, roles, assignment/reassignment, presence/history | Full implementation phases 1–6 |
| 3 Dispatcher/technician views, comments, priority, claim requests | Complete role workflows phase 5 |
| 4 Online/offline notifications and subscriptions/deep link | SignalR, ACK fallback, persistent inbox, Web Push, actual supported-browser test |
| 5 Lifecycle, valid transitions, timestamps/user history | Stateless and tests, audit UI |
| 6 Security and encrypted channels | Identity/OIDC, source/agent authentication, authorization, TLS |
| 7a Architecture, diagrams, ERD, failures, rationale | This document, implementation-aligned diagrams, generated state graph verification and explicit operational limitations |
| 7b Mandatory working flow | Phase 4 hard gate, tested both transports |
| 7c Skeleton, Git, README, compilation, tests | MQTT/AMQP skeleton plus implemented extended features; native CI workflow, README, builds/tests and scoped evidence supplied |
| Bonus offline | Section 11, high-level only |

Demonstration and acceptance test IDs A01–A38 and verification gates V00–V06 are defined in the companion plan's [verification gates and test suites](IMPLEMENTATION_PLAN.md#61-verification-gates-and-test-suites). Phase 0 must prove released-package integration, trusted native/container TLS and validated configuration; Phase 2 must prove real OIDC/PKCE, rotation/reuse, absolute session lifetime, validated session identity and persistent key behavior. Later phases verify those contracts on real business, SignalR and push paths rather than treating foundation probes as final acceptance. Each gate requires recorded commands, expected/observed outcomes and environment/version evidence; failed or skipped required tests do not count as passed. Current scoped results and remaining work are recorded in plan section 6.2; bootstrap success does not establish business-flow acceptance. Final submission must include actual test output and implementation evidence; diagrams describe planned final topology rather than proof of all runtime behavior.

### Final implementation boundaries and handoff

The application remains a single Backend instance, one Agent and a separate Angular
static origin. SQL/SQLite, persisted signing/Data Protection keys and VAPID remain
operational state; no verification requires resetting those volumes. The optional
Compose broker profile starts real broker infrastructure only: Agent MQTT/AMQP
adapters deliberately remain unsupported skeletons and enabling them fails startup.
Offline technician sync is design-only. No distributed presence, exactly-once
external delivery or universally exited-browser push guarantee is claimed.

The existing GitHub workflow now defines fast build/unit checks plus isolated
Grpc/Rest full-stack jobs using generated runner-only credentials/certificates,
real SQL/SQLite/TLS and sequential .NET/browser failure suites. External provider
and physical Windows clicks stay separately recorded. Local reproduction and
fresh-checkout evidence are in plan section 6.12; workflow validation is distinct
from a hosted run. Hosted execution is an optional later follow-up, not a
Phase 8 completion requirement, by user decision on 28 November 2026. The review/AI-assistance record and executable demo procedure
are in README. Independent candidate understanding/review remains a submission
responsibility rather than a certification supplied by automation.

## 14. References and AI assistance disclosure

Primary source: user-supplied “מטלת בית מפתח תוכנה רמה ד” (Field Event Management System), five pages; sections 1–7 and offline bonus. User's discussion selects frameworks, two internal transports, durable agent, JWT lifecycle, notification inbox and full role workflows; this design distinguishes additional proposed choices.

Official documentation consulted during planning (26 November 2026; verify pinned versions at implementation):

- EF Core [applying migrations](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/applying) and [migration overview](https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/).
- [Carter](https://github.com/CarterCommunity/Carter), [FluentValidation ASP.NET integration](https://github.com/FluentValidation/FluentValidation/blob/main/docs/aspnet.md), [Stateless](https://github.com/dotnet-state-machine/stateless).
- [Microsoft.Data.Sqlite async limitations](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/async).
- ASP.NET Core [JWT bearer authentication](https://learn.microsoft.com/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0) and [SignalR authentication](https://learn.microsoft.com/aspnet/core/signalr/authn-and-authz?view=aspnetcore-10.0).
- OpenIddict [ASP.NET Core integration](https://documentation.openiddict.com/integrations/aspnet-core), [token storage](https://documentation.openiddict.com/configuration/token-storage.html), [signing and encryption](https://documentation.openiddict.com/configuration/encryption-and-signing-credentials).
- Angular [v22 release](https://angular.dev/events/v22), [Signal Forms](https://angular.dev/guide/forms/signals/overview), [SwPush](https://angular.dev/api/service-worker/SwPush), [service worker configuration](https://angular.dev/ecosystem/service-workers/config); [AG Grid compatibility](https://www.ag-grid.com/angular-data-grid/compatibility/).
- [Angular OAuth2/OIDC library](https://github.com/manfredsteyer/angular-oauth2-oidc), [OpenAPI Generator Angular client](https://openapi-generator.tech/docs/generators/typescript-angular/).

**AI assistance (implementation record, not final candidate certification):** ChatGPT assisted with design review and Phases 0–7 implementation. Adopted framework tooling, standard configuration, real package/TLS tests and explicit readiness limits; removed custom setup/lint runners and environment wrappers, rejected an incompatible alternate SDK generator and corrected non-root volume permissions. Local Windows/Linux builds, tests and browser checks are recorded in IMPLEMENTATION_PLAN.md; remote CI, fully exited browser delivery and independent human review are not claimed. Dispatcher and technician assignment/reassignment Windows receipt/physical-click routing were manually confirmed by the user; real authenticated access checks verified reassignment boundaries. The candidate must review and understand all code and decisions before submission.
