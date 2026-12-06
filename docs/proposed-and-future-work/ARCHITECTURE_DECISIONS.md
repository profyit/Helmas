# Architecture decisions and alternatives

These decisions support the assignment's small-message, reliable-intake and real-time flow.
Implemented choices describe the checked-in solution; alternatives below are design comparisons,
not implemented prototypes or benchmarks. See [current architecture](../ARCHITECTURE.md) for
component responsibilities, lifecycle, data model, security and failure handling.

## Decisions made

| ID  | Choice                                                         | Why this choice                                                                                                           | Alternative and trade-off                                                                                                                                 |
| --- | -------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 01  | .NET 10 / C# 14                                                | Backend and Agent reuse contracts, validation, async hosting and one toolchain.                                           | Python is viable; it adds another runtime and a separate implementation of canonical validation/hashing. No language-performance claim is made.           |
| 02  | Carter on Minimal APIs                                         | Feature modules own thin endpoints while services own policy.                                                             | Controllers also work; Carter keeps this API small, at the cost of one package.                                                                           |
| 03  | One Backend with vertical slices                               | Keeps workflow, identity and transactional ownership understandable.                                                      | Microservices add deployment and consistency boundaries without a demonstrated need at this message volume.                                               |
| 04  | SQL Server and EF Core                                         | SQL Server meets the assignment; relational constraints, transactions and concurrency protect business and queue records. | SQLite is used only for the standalone POC. A different store would require revalidating constraints, locking and migrations.                             |
| 05  | FluentValidation plus domain rules                             | Shared boundary validation complements server-owned workflow invariants.                                                  | Client-only validation is bypassable; duplicated handwritten validators can drift.                                                                        |
| 06  | Reviewed EF migrations                                         | Versioned schema changes preserve data and expose upgrades for review.                                                    | Ad-hoc schema scripts or EnsureCreated do not provide the same managed migration history. Demo startup migration trades simplicity for DDL privileges.    |
| 07  | Independent Agent with a durable database queue                | A source receives acceptance after Agent commit; Backend downtime need not lose accepted reports.                         | A synchronous relay transfers durability to every source. A broker tier adds operations and consumers; comparison below.                                  |
| 08  | External HTTPS REST; internal gRPC by default, selectable REST | Sources send small JSON messages easily; controlled .NET peers share a typed protobuf contract.                           | gRPC needs trusted HTTP/2; REST is more broadly interoperable. MQTT/AMQP require different delivery/identity machinery and have no implemented listeners. |
| 09  | Leases, receipts and stable operation identities               | Restart recovery and duplicate detection resolve retries and lost responses.                                              | An in-memory queue loses accepted work on restart. The selected store has capacity limits; shared SQL failure prevents new intake.                        |
| 10  | Stateless lifecycle                                            | One explicit, tested transition graph governs event states.                                                               | Scattered if/switch mutations are harder to review consistently; the library adds a dependency and still requires authorization outside the graph.        |
| 11  | ASP.NET Identity and OpenIddict; OIDC code flow with PKCE      | Reuses standard user, token and session mechanisms, with server-enforced human/machine and role boundaries.               | Handwritten token/session infrastructure creates more security ownership. Standard tooling still requires managed keys, credentials and configuration.    |
| 12  | Durable inbox/outbox, SignalR and ACK-based Web Push fallback  | Live hints refresh authorized views; committed notification intent survives disconnects and worker restarts.              | WebSockets alone cannot notify a closed browser. Push needs permission and valid subscriptions; provider acceptance never guarantees OS display.          |
| 13  | Signals for local state; RxJS for cancellable reads            | Keeps UI ownership explicit and prevents superseded reads replacing newer state.                                          | A larger global store adds another abstraction; current in-memory state deliberately provides no durable offline queue.                                   |
| 14  | Material/CDK, AG Grid Community and Bootstrap grid             | Uses established accessible controls and grid behavior, with each library assigned a limited role.                        | Fully custom controls increase maintenance; overlapping component suites or Enterprise-only features add avoidable complexity/licensing.                  |
| 15  | TLS Compose services and independent static client hosting     | Preserves separate application lifecycles and explicit network boundaries.                                                | Separate origins require CORS/certificate configuration. The standalone presentation POC instead serves compiled Angular from Backend.                    |
| 16  | xUnit/provider tests, Angular tests and Playwright             | Each layer verifies its actual rules, state or transport boundary.                                                        | Mocks alone cannot prove relational constraints, browser integration or physical push delivery; real-boundary checks cost setup time.                     |
| 17  | Stable public issuer with a distinct internal Backend URL      | Network routing can change without changing token identity or registered browser redirects.                               | Treating an internal hostname as a second issuer creates incompatible identity configuration. Both paths need correct trust and hostnames.                |

## Agent alternatives and selection

Two runtime options were considered: **.NET** and **Python**. .NET was selected for shared C#
contracts and existing Backend tooling; Python does not change the durability requirements and
would duplicate part of that integration work.

| Topology                                                 | First durable acceptance                          | Decision                                                                                                                                                                    |
| -------------------------------------------------------- | ------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Independent Agent and database queue                     | Agent transaction, before the source receives 202 | **Implemented.** Bounded intake can continue during a Backend process/business-DB outage while Agent DB remains available. Queue storage, leases and recovery are the cost. |
| Synchronous Agent without storage                        | Backend commit, before replying to the source     | **Rejected for this flow.** Simpler hosting, but every source must durably retain/retry reports and Backend outages block acceptance.                                       |
| Stateless ingress, durable broker and separate consumers | Confirmed durable broker publish                  | **Deferred.** Separately scalable intake/consumers, but extra credentials, TLS/ACLs, publisher confirms, ACK policy and recovery operations are unjustified for this POC.   |

The chosen Agent authenticates source keys, maps source identity, validates/canonicalizes reports,
then commits payload and receipt before 202. Its worker calls authenticated Backend ingestion;
Backend rechecks source grants, deduplicates and commits business effects before acknowledging.
New REST sources need configured credentials and grants, not another business workflow. SQL-backed
Agent and Backend databases are separate; a shared SQL Server outage can still stop both.

### Synchronous relay — conceptual alternative

<details>
<summary>View conceptual diagram and editable Mermaid</summary>

[![Rejected synchronous relay](diagrams/agent-synchronous-relay.svg)](diagrams/agent-synchronous-relay.svg)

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

### Broker and consumers — conceptual alternative

<details>
<summary>View conceptual diagram and editable Mermaid</summary>

[![Deferred broker and consumers](diagrams/agent-broker-consumers.svg)](diagrams/agent-broker-consumers.svg)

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
        Consumer["Forwarding consumers<br/>Retry and poison handling"]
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

## Assistance and review boundaries

Codex assisted with design, implementation, documentation and verification. Suggestions were evaluated
against concrete boundaries: durable acceptance precedes acknowledgment; receipts resolve duplicate
retries; server authorization remains authoritative; the offline bonus stays theoretical. A durable
broker and a second Agent runtime were not adopted for the current flow. Official documentation and
pinned package/source checks inform the choices; [quality review](../QUALITY_REVIEW.md) records actual
technical verification and limits. This document does not attest to a completed candidate code review;
the candidate remains responsible for understanding and defending the submission.
