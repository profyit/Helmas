# Database guide

The system uses two independent databases. **SQL Server is the authoritative store for business
events, user identity, workflow history and notifications. A separate SQL Server database is the
Agent's durable intake and delivery ledger.** They do not share transactions, entity models or direct cross-database access.
Stable event identities, receipts and retries connect their responsibilities.

The Windows standalone presentation POC uses separate Backend and Agent SQLite files; the diagrams and SQL table dictionary below describe the default native/Docker setup.
`SqliteAppDbContext` reuses the logical Backend model with its own migrations in
`Persistence/SqliteMigrations`. It stores UTC timestamps as ticks, uses binary text comparison
and eight-byte random concurrency tokens. Tracked writes refresh tokens; triggers also refresh
outbox/delivery tokens on bulk lease updates. Both POC databases enable WAL and migrate on startup.
They remain independent files, `data/backend.db` and `data/agent.db`, beside the extracted apps.
Existing SQL Server databases and migrations retain their provider and schema.

This guide documents the checked-in EF models and migration snapshots, not a live database
inspection. They define **34 Backend tables and 5 Agent tables**, plus the EF migration-history
table created separately in each database. The [architecture](ARCHITECTURE.md) owns application
boundaries and flow decisions; this guide owns the detailed database dictionary. The
[setup guide](APPLICATION_SETUP.md#native-development) owns connection and migration commands.

The [database illustration gallery](diagrams/database/DATABASE_DIAGRAMS.md) includes eight relationship/flow
diagrams and one full-column SVG card for every mapped table. Table cards appear inside the
expandable physical reference below; open any illustration for its full-size view.

## Find a subject

- [Database ownership and access](#database-ownership-and-access)
- [How a report becomes business data](#how-a-report-becomes-business-data)
- [SQL Server business and workflow tables](#sql-server-business-and-workflow-tables)
- [SQL Server notification and delivery tables](#sql-server-notification-and-delivery-tables)
- [Identity, permissions and OAuth tables](#identity-permissions-and-oauth-tables)
- [Numeric classification tables](#numeric-classification-tables)
- [Agent queue tables](#agent-queue-tables)
- [Integrity, concurrency and retention](#integrity-concurrency-and-retention)
- [Migrations and operational boundaries](#migrations-and-operational-boundaries)
- [Safe read-only examples](#safe-read-only-examples)
- [Physical column reference](#physical-column-reference)
- [Source owners](#source-owners)

---

## Database ownership and access

[![Database ownership and access](diagrams/database/database-ownership.svg)](diagrams/database/database-ownership.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Source[External source] -->|Authenticated report| Agent[Agent service]
    Agent -->|Local acceptance transaction| SQLite[(Agent SQL queue and receipts)]
    Agent -->|REST or gRPC with machine identity| Backend[Backend service]
    Browser[Angular user interface] -->|User APIs and SignalR| Backend
    Backend -->|Scoped EF persistence| SQL[(SQL Server business and identity)]
    Agent -.->|Does not write SQL directly| Boundary[Separate database ownership]
    Browser -.->|No direct database connection| Boundary
```

</details>

| Database                                                 | Owner                           | Role                                                                                                          | Access boundary                                                                                                        |
| -------------------------------------------------------- | ------------------------------- | ------------------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------- |
| SQL Server, `FieldEvents` in the default Compose profile | Backend `AppDbContext`          | Authoritative events, assignments, comments, audit, identity, command replay and notification intent/delivery | Backend reads/writes through EF Core; Angular uses authenticated APIs, and the Agent uses authenticated ingestion APIs |
| SQL Server, `FieldEventsAgent` in Compose                | Agent `SqlServerAgentDbContext` | Local acceptance, retry backlog, lease ownership, receipts and queue audit                                    | Only the Agent opens this store; sources submit through its authenticated HTTP endpoint                                |

The Agent never writes directly to Backend's SQL database. The browser opens neither database. Database
constraints protect persisted relationships; Backend authorization still decides which user can read
or mutate a particular event. There is no database row-level security policy implementing the
Dispatcher/Technician boundary in this model.

There are also two different meanings of **role**:

| Kind of role               | Current meaning                                                                                                                                                                                                                                                                           |
| -------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Application role           | `Dispatcher` or `Technician`, stored through Identity role tables and enforced by Backend policies/resource checks                                                                                                                                                                        |
| OAuth machine principal    | A registered Agent client with ingestion permissions and enabled source grants; it is not a human technician                                                                                                                                                                              |
| Database login/permissions | Infrastructure access to SQL Server. The local demo uses its configured SQL login; application roles do not create matching SQL logins. Least-privilege runtime and separate migration identities are production operating requirements, not an implemented per-user database-login model |

The existing [business relationship illustration](diagrams/database/business-data-model.svg) and
[Agent schema illustration](diagrams/database/agent-data-model.svg) provide graphical overviews.
The dictionary and column reference below include framework and lookup tables omitted from those
simplified diagrams.

---

## How a report becomes business data

[![Report acceptance and business commit](diagrams/database/report-commit-boundaries.svg)](diagrams/database/report-commit-boundaries.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant Source
    participant Agent
    participant SQLite as Agent database
    participant Backend
    participant SQL as SQL Server
    Source->>Agent: Submit stable external report
    Agent->>SQLite: Commit IngestionReceipts and QueuedEvents
    Agent-->>Source: 202 with original acceptance receipt
    Agent->>Backend: Forward original message identity
    Backend->>SQL: Check enabled source grant and duplicate identity
    Backend->>SQL: Commit Events, EventHistory, inbox and outbox
    Backend-->>Agent: Durable persistence receipt
    Agent->>SQLite: Mark payload Delivered and append queue audit
```

</details>

1. A source authenticates to the Agent. The Agent supplies the trusted `SourceId`; a submitted body
   cannot choose another source's identity.
2. One Agent database transaction creates `IngestionReceipts` and `QueuedEvents`. Only a successful commit
   permits HTTP `202`. A matching retry returns the original receipt; changed content under the same
   source/external identity conflicts.
3. The forwarding worker claims queued work, records queue audit and sends the original identity
   through the selected REST or gRPC transport. Backend process availability is not required for
   earlier acceptance, but regular Agent intake requires its SQL database. A shared SQL instance
   outage affects both apps. Only the SQLite POC accepts without a SQL Server dependency.
4. Backend validates the machine principal and `AgentSourceGrants`, then creates `Events`, its
   initial `EventHistory`, dispatcher `UserNotifications` and `OutboxMessages` in one SQL commit.
   Unique identities resolve duplicate deliveries without a second business event.
5. A validated Backend receipt lets the Agent mark its payload delivered. If the SQL commit succeeds
   but its response is lost, the Agent can resend the same identity safely.
6. Subsequent human commands go directly to Backend. Event changes, related requests/comments, audit
   entries, `CommandReceipts` and notification intent commit together. Background workers later
   deliver that committed intent.

The [durable admission illustration](diagrams/ingestion/durable-admission.svg) shows both commit
boundaries. Agent acceptance, Backend persistence, an inbox ACK, a provider acceptance and a human
reading a notification are distinct outcomes.

---

## SQL Server business and workflow tables

[![Business and workflow relationships](diagrams/database/business-table-relationships.svg)](diagrams/database/business-table-relationships.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
erDiagram
    EventSources ||--o{ Events : originates
    EventSources ||--o{ AgentSourceGrants : grants_source
    OpenIddictApplications ||--o{ AgentSourceGrants : registers_agent
    AspNetUsers o|--o{ Events : assigned_to
    Events ||--o{ EventHistory : audit_entries
    Events ||--o{ EventComments : field_notes
    AspNetUsers ||--o{ EventComments : author
    Events ||--o{ AssignmentRequests : requested_work
    AspNetUsers ||--o{ AssignmentRequests : requesting_technician
    AspNetUsers o|--o{ AssignmentRequests : deciding_user
    AspNetUsers ||--o{ CommandReceipts : operation_actor
```

</details>

### Events

**Role:** The current authoritative state of one external field event. Lists, detail screens,
assignment checks and dashboard aggregates read this table.

| Fields                                                                   | Meaning                                                                                                                                       |
| ------------------------------------------------------------------------ | --------------------------------------------------------------------------------------------------------------------------------------------- |
| `Id`                                                                     | Business event primary key, distinct from Agent `MessageId`                                                                                   |
| `MessageId`, `SourceId`, `ExternalEventId`, `PayloadHash`                | Original delivery identity, source identity and canonical input fingerprint; they remain useful after current title/status/assignment changes |
| `Type`, `Title`, `Description`, `LocationLabel`, `Latitude`, `Longitude` | Small business payload; coordinates are optional together and use `decimal(9,6)`                                                              |
| `Status`, `Priority`, `AssignedTechnicianId`                             | Current lifecycle, priority and optional user assignment; classifications reference lookup tables                                             |
| `OccurredAtUtc`, `ReceivedAtUtc`, `UpdatedAtUtc`                         | Source occurrence, initial Backend receipt and latest business mutation times                                                                 |
| `Revision`, `RowVersion`                                                 | Application mutation revision and SQL-generated concurrency token; `RowVersion` is not a timestamp                                            |

`MessageId` and `(SourceId, ExternalEventId)` each have unique indexes. Source and external IDs use
the configured binary collation so case changes are not silently merged. Foreign keys reference
`EventSources`, optional `AspNetUsers`, `EventStatuses` and `EventPriorities`. Indexes support
state/update ordering and technician/state/update queries.

Check constraints enforce coordinate pairing/ranges and assignment consistency: New is unassigned;
Assigned/InProgress/Waiting/Closed require an assignee; Cancelled may retain an assignee or be
unassigned. The full legal transition graph is enforced by domain code, not by those SQL checks.

### EventHistory

**Role:** Append-only explanation of how an event reached its current state. The history UI reads
these entries in stable `(EventId, CreatedAtUtc, Id)` order.

`Id` is the primary key and `EventId` references `Events`. `Action`, old/new status, old/new
assignee and old/new priority record the change; `Reason` carries optional bounded explanation.
`ActorType`, `ActorId` and `CreatedAtUtc` identify the responsible machine or human and UTC time.
Creation is machine-stamped; later business mutations are human-stamped.

Action, actor type, status and priority fields reference their classification tables. `ActorId` can
identify an Agent client, so it is not a universal FK to `AspNetUsers`; old/new technician IDs are
also recorded audit values rather than separate configured user FKs. The EF context rejects tracked
updates/deletes to history. That guard is not a database trigger preventing privileged direct SQL
modification.

### EventComments

**Role:** Immutable text updates attached to an event, separate from lifecycle transitions.

`Id` is the primary key; `EventId` and `AuthorUserId` reference `Events` and `AspNetUsers`. `Text`
stores the bounded comment and `CreatedAtUtc` its time. The event/time/ID index supports paged
reading. Comment creation advances the event's mutation state and writes associated audit/
notification intent through the workflow transaction. EF rejects tracked comment edits/deletes;
server resource policy controls reading and posting.

### EventSources

**Role:** Backend registry of external origins that may produce business events.

`Id` is the source identifier; `DisplayName` is operator-readable metadata and `IsEnabled` is the
Backend eligibility switch. Existing events reference this registry. This table does not store
source API keys: the Agent authenticates sources using separately configured key digests.

### AgentSourceGrants

**Role:** Restrict which registered Agent may ingest reports for which source. Authenticating a
machine alone is not sufficient permission to submit for every source.

The primary key is `(AgentClientId, SourceId)`. `SourceId` references `EventSources`;
`ApplicationId` references `OpenIddictApplications.Id`; `IsEnabled` controls the grant.
`AgentClientId` is the public OAuth client identifier used for policy matching. It is distinct from
the framework application's internal store key `ApplicationId`, whose provider mapping is inherited
from the principal entity. Source/client identifiers use binary comparison.

### AssignmentRequests

**Role:** A technician's request to take a currently available event, with a dispatcher decision.

`Id` is the primary key. `EventId` and `TechnicianId` reference the event and requesting user.
`Status` references `AssignmentRequestStatuses`; `RequestedAtUtc`, optional `DecidedAtUtc` and
`DecidedByUserId` describe the request/decision; `RowVersion` protects concurrent decisions. The
deciding user, when present, also references `AspNetUsers`.

A filtered unique index on `(EventId, TechnicianId)` where `Status = 1` permits at most one Pending
request per technician/event. It does not prohibit multiple technicians requesting the same event.
Approval assigns the event and resolves competitors in one workflow transaction; direct
assignment/cancellation also resolve pending requests. The event version and request version are
checked so concurrent approval paths cannot both overwrite ownership.

### CommandReceipts

**Role:** Durable replay result for human workflow commands whose HTTP result may be lost.

The primary key is `(ActorUserId, OperationId)`, so two different actors may use the same operation
UUID independently. `Id` is an alternate unique receipt key used by notification relationships.
`CommandKind`, `TargetId`, `RequestHash`, optional `ResultId`, `ResultCode` and `CompletedAtUtc`
record what input completed and its safe result. Actor/kind/result-code fields reference the user
and classification tables. `TargetId` and `ResultId` are correlation identifiers, not configured
polymorphic FKs to every possible event/comment/request target.

An identical authorized replay returns the original result. Reusing an actor/operation identity for
changed input conflicts. Receipt existence never bypasses current resource authorization. SQL
provider retries use the original identifiers with fresh contexts to resolve uncertain commits.

---

## SQL Server notification and delivery tables

[![Inbox, outbox and push delivery](diagrams/database/notification-table-relationships.svg)](diagrams/database/notification-table-relationships.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
erDiagram
    AspNetUsers ||--o{ UserNotifications : recipient
    Events o|--o{ UserNotifications : optional_event
    CommandReceipts o|--o{ UserNotifications : command_receipt
    UserNotifications o|--o| OutboxMessages : personal_notice_intent
    AspNetUsers ||--o{ PushSubscriptions : endpoint_owner
    PushSubscriptions ||--o{ PushSessionBindings : eligible_sessions
    UserNotifications ||--o{ NotificationDeliveries : per_device_work
    PushSubscriptions ||--o{ NotificationDeliveries : endpoint_target
```

</details>

### UserNotifications

**Role:** The durable per-user inbox item, independent of live delivery or Windows presentation.

`Id` is the primary key; `(Id, UserId)` is an alternate key for owner-consistent relationships.
`UserId` references the recipient and optional `EventId` references an event. Removed-owner notices
can omit the event link. `Kind`, `Title`, `Message`, `CreatedAtUtc` describe the notice.
`AcknowledgedAtUtc` confirms an authorized inbox merge; `ReadAtUtc` records the user's separate read
action. `OperationId` correlates the originating operation; optional `CommandReceiptId` references
the completed human command.

Two filtered unique indexes deliberately have different scopes:

- Without a command receipt: `(OperationId, UserId, Kind)` deduplicates ingestion/legacy notices.
- With a command receipt: `(CommandReceiptId, UserId, Kind)` deduplicates the actor-scoped command.

The inbox uses `(UserId, CreatedAtUtc, Id)` indexing. An ACK can suppress push fallback, but is not
a claim that the user read the event. Links are reauthorized when read; an old notification does not
preserve access after reassignment.

### OutboxMessages

**Role:** Durable intent to send a personal notification or invalidate authorized client snapshots
after the business transaction commits.

`Id` is the key. `WorkKind` distinguishes `NotificationDelivery` from `LiveInvalidation`;
`NotificationId` is present only for the former. `OperationId` provides correlation. `Audience` and
bounded `PayloadJson` describe invalidation routing. `Stage`, `Attempts`, `NextAttemptAtUtc`,
`LeaseOwner`, `LeaseExpiresAtUtc`, `LastErrorCode` and `ProcessedAtUtc` track recoverable work.
`RowVersion` fences concurrent/stale updates.

`AcknowledgementEligibleAtUtc` and `AcknowledgementDeadlineUtc` persist the live ACK window before
send, so an early ACK or worker crash cannot silently restart its deadline. An optional unique
`NotificationId` index permits one personal-notice outbox row per notice; invalidations need no
inbox item. Check constraints enforce work-kind/notification consistency and nonnegative attempts.
The stage/due/lease index supports bounded claims. Network sends occur outside the SQL transaction.

### PushSubscriptions

**Role:** One browser push endpoint owned by one user, with protected provider capabilities.

`Id` is the key and `(Id, UserId)` an alternate owner key. `UserId` references `AspNetUsers`;
`DeviceId` is a client label, not identity or authorization. `Endpoint`, `P256dh` and `Auth` are
stored as protected strings through persistent Data Protection. `EndpointHash` is a unique stable
lookup/deduplication hash, allowing comparisons without exposing the protected endpoint.
`IsEnabled`, `CreatedAtUtc` and `UpdatedAtUtc` describe subscription lifecycle.

The endpoint hash is globally unique so another user cannot claim an existing endpoint by changing a
device label. Database backup alone is insufficient to read protected capabilities: retain the Data
Protection keys too. Public API metadata does not return decrypted endpoint or key material.

### PushSessionBindings

**Role:** Make a subscription eligible only while at least one bound human authorization session
remains valid. One subscription may have several bindings for the same owner.

The primary key is `(SubscriptionId, SessionId)`. `UserId` participates in the composite FK
`(SubscriptionId, UserId)` to `PushSubscriptions`, preventing cross-user attachment. `CreatedAtUtc`
and optional `RevokedAtUtc` record binding lifecycle; a session index supports revocation.
`SessionId` logically identifies an OpenIddict authorization, but there is no configured FK from
this column to `OpenIddictAuthorizations`. Eligibility checks validate that relationship,
authorization status, user enablement and session expiry in application code.

Logout revokes the relevant session/bindings; explicit disable affects the browser's owned bindings.
Enrollment and revocation run in serializable SQL transactions owned by the EF execution strategy.
Revocation holds its transaction through binding changes, the remaining-eligibility check and the
subscription-disable decision. The unsubscribe response describes the committed decision; it does
not reserve the endpoint against later enrollment. See the
[push binding coordination flow](ARCHITECTURE.md#push-binding-coordination).

### NotificationDeliveries

**Role:** Independent Web Push execution state for one inbox notice and one subscription, allowing
one device's failure to retry without replaying all other devices.

`Id` is the key. `(NotificationId, SubscriptionId)` is unique. `UserId` participates in composite
FKs to both `(UserNotifications.Id, UserId)` and `(PushSubscriptions.Id, UserId)`, keeping recipient
and endpoint ownership consistent. `Stage`, `Attempts`, `NextAttemptAtUtc`, `LastErrorCode`,
`LeaseOwner`, `LeaseExpiresAtUtc` and `RowVersion` support claiming/recovery; attempts cannot be
negative. `ProviderAcceptedAtUtc` records provider acceptance, not OS display or human reading.

Stages distinguish Pending, Processing, Sent, Disabled and Failed. A notice can have many delivery
rows, but still only one inbox item. The stage/due index supports worker scans.

---

## Identity, permissions and OAuth tables

### ASP.NET Core Identity

[![Identity accounts, roles and claims](diagrams/database/identity-role-tables.svg)](diagrams/database/identity-role-tables.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
erDiagram
    AspNetUsers ||--o{ AspNetUserRoles : membership
    AspNetRoles ||--o{ AspNetUserRoles : role
    AspNetUsers ||--o{ AspNetUserClaims : user_claims
    AspNetRoles ||--o{ AspNetRoleClaims : role_claims
    AspNetUsers ||--o{ AspNetUserLogins : external_login_slot
    AspNetUsers ||--o{ AspNetUserTokens : framework_token_slot
```

</details>

These seven framework tables share SQL Server with business data. They support the configured
account/session APIs; their existence does not mean every optional Identity feature or provider is
enabled. Framework FKs and delete behaviors differ from the restricted business/audit relationships.

| Table              | Key and relationships                                                  | Stored information and role                                                                                                                                                                                                                            |
| ------------------ | ---------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `AspNetUsers`      | String `Id`; referenced by business users/owners and Identity children | Account names/emails and normalized forms, password hash, security/concurrency stamps, confirmation/phone/two-factor/lockout fields, failed-access count, plus application `IsEnabled`. Disablement is checked by Backend policies/session eligibility |
| `AspNetRoles`      | String `Id`; unique normalized role name                               | Role vocabulary, including seeded Dispatcher and Technician, with concurrency stamp                                                                                                                                                                    |
| `AspNetUserRoles`  | `(UserId, RoleId)`; FKs to users and roles                             | Membership determining the authenticated user's application role; no per-user SQL login is created                                                                                                                                                     |
| `AspNetUserClaims` | Integer `Id`; user FK                                                  | Additional user claim type/value pairs managed through Identity                                                                                                                                                                                        |
| `AspNetRoleClaims` | Integer `Id`; role FK                                                  | Claim type/value pairs associated with an Identity role                                                                                                                                                                                                |
| `AspNetUserLogins` | `(LoginProvider, ProviderKey)`; user FK                                | Framework external-login association and provider display name; schema support does not establish configured social login                                                                                                                              |
| `AspNetUserTokens` | `(UserId, LoginProvider, Name)`; user FK                               | Framework user-token slots. This is separate from OpenIddict protocol-token tracking and is not a browser-token persistence mechanism                                                                                                                  |

### OpenIddict

[![OAuth clients, sessions and token records](diagrams/database/oauth-session-tables.svg)](diagrams/database/oauth-session-tables.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Tokens[OpenIddictTokens] -->|Optional FK ApplicationId| Apps[OpenIddictApplications]
    Tokens -->|Optional FK AuthorizationId| Auth[OpenIddictAuthorizations]
    Auth -->|Optional FK ApplicationId| Apps
    Grants[AgentSourceGrants] -->|FK ApplicationId| Apps
    Auth -.->|Subject validated by policy| Users[AspNetUsers]
    Binding[PushSessionBindings] -.->|SessionId validated by policy| Auth
    Binding -->|Composite owner FK| Sub[PushSubscriptions]
    Scopes[OpenIddictScopes] -.->|Protocol scope and resource names| Apps
```

</details>

OpenIddict owns four framework tables in the same context. Their string status/type vocabularies are
framework-owned; the application's numeric classification policy does not rewrite those framework
columns.

| Table                      | Key and relationships                                                                  | Stored information and role                                                                                                                                                                                                                                |
| -------------------------- | -------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `OpenIddictApplications`   | Internal string `Id`; unique optional public `ClientId`                                | Registered SPA and confidential Agent clients, client/consent/application types, framework-managed client-secret representation, allowed redirect/logout URIs, permissions, requirements, settings, optional key metadata and concurrency token            |
| `OpenIddictAuthorizations` | String `Id`; optional application FK                                                   | Subject, granted scopes, type/status, creation date, properties and concurrency token. A validated authorization is the application's human-session identity; revocation/absolute lifetime checks use it                                                   |
| `OpenIddictScopes`         | String `Id`; unique optional `Name`                                                    | Protocol scope registry, including ingestion resources/permissions, display/description metadata, resource names and concurrency token                                                                                                                     |
| `OpenIddictTokens`         | String `Id`; optional application and authorization FKs; unique optional `ReferenceId` | Framework token type/status, subject, creation/expiration/redemption times, optional payload/properties and concurrency token. Supports issuance, redemption, rotation and revocation tracking; rows are not proof that every token is stored as plaintext |

Application/user/authorization references owned by OpenIddict are resolved through its managers and
the configured model. Do not modify protocol status, token payloads or credential columns with
ad-hoc SQL as a substitute for account/issuer operations. SPA tokens remain in memory; the existence
of server token records does not authorize persisting them in browser storage.

---

## Numeric classification tables

[![Numeric classifications and readable reports](diagrams/database/classification-table-pattern.svg)](diagrams/database/classification-table-pattern.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Enum[Code enum with explicit numeric members] -->|EF seed data| Lookup[Lookup row with Id, Code and DisplayName]
    Fact[Fact row with numeric classification] -->|Restricted foreign key| Lookup
    Fact -->|Numeric enum in API| Client[Client label mapping]
    Lookup -->|Join readable names| Report[Database report]
    Query[Active and sort query vocabulary] -.->|Not automatically persisted| Boundary[No extra lookup implied]
```

</details>

Each application lookup has `Id` (numeric enum PK), unique `Code` and required `DisplayName`. EF
seeds both text fields from enum member names. Fact tables reference the numeric key with restricted
deletion, so a report can join readable names without turning API enums into strings. Client wording
still belongs to the client label mapping; database `DisplayName` is not a localized UI label store.
Do not add a row without the corresponding code enum and reviewed migration.

### SQL Server lookups

| Table                        | Meaning and referring fields                                                                                                                           |
| ---------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `EventStatuses`              | New=1, Assigned=2, InProgress=3, Waiting=4, Closed=5, Cancelled=6; `Events.Status`, history old/new status                                             |
| `EventPriorities`            | Low=1, Normal=2, High=3, Critical=4; event and history priority                                                                                        |
| `EventActions`               | Created, Assign, Reassign, Start, Wait, Resume, Close, Cancel, ChangePriority, AddComment and request actions; `EventHistory.Action`                   |
| `AuditActorTypes`            | Machine=1, Human=2; `EventHistory.ActorType`                                                                                                           |
| `EventCommandKinds`          | Assign, Reassign, Transition, ChangePriority, AddComment, CreateRequest, ApproveRequest, RejectRequest, WithdrawRequest; `CommandReceipts.CommandKind` |
| `CommandResultCodes`         | Completed=1; `CommandReceipts.ResultCode`                                                                                                              |
| `AssignmentRequestStatuses`  | Pending=1, Approved=2, Rejected=3, Withdrawn=4; request status                                                                                         |
| `NotificationKinds`          | EventCreated, AssignmentChanged, StatusChanged, AssignmentRequested, CommentAdded, RequestDecided, PriorityChanged, EventRemoved; inbox notice kind    |
| `OutboxWorkKinds`            | NotificationDelivery=1, LiveInvalidation=2; outbox work type                                                                                           |
| `OutboxStages`               | Pending, Processing, AwaitingAcknowledgement, PushPending, Completed, DeadLetter; outbox scheduling/delivery stage                                     |
| `NotificationDeliveryStages` | Pending, Processing, Sent, Disabled, Failed; per-subscription push work                                                                                |

### Agent lookups

| Table               | Meaning and referring fields                                                                       |
| ------------------- | -------------------------------------------------------------------------------------------------- |
| `QueueStatuses`     | Pending=1, Processing=2, Delivered=3, DeadLetter=4; `QueuedEvents.Status`                          |
| `QueueAuditActions` | Claimed=1, RetryScheduled=2, Delivered=3, DeadLettered=4, OperatorReplayed=5; `QueueAudits.Action` |

Query vocabularies such as `EventStatusFilter.Active`, sort selection and workflow triggers do not
each imply a table or a stored event status. Active is a query predicate excluding terminal states.

---

## Agent queue tables

[![Agent receipts, queue and audit ledger](diagrams/database/agent-queue-relationships.svg)](diagrams/database/agent-queue-relationships.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
erDiagram
    IngestionReceipts ||--o| QueuedEvents : composite_identity
    IngestionReceipts ||--o{ QueueAudits : retained_history
    QueueStatuses ||--o{ QueuedEvents : numeric_status
    QueueAuditActions ||--o{ QueueAudits : numeric_action
```

</details>

### IngestionReceipts

**Role:** Immutable proof of accepted source identity, retained after payload cleanup.

`MessageId` is the PK. `SourceId`, `ExternalEventId`, `PayloadHash` and `AcceptedAtUtc` identify the
canonical report and original acceptance. `(SourceId, ExternalEventId)` is unique; an alternate
`(MessageId, SourceId, ExternalEventId)` key supports the queue's composite FK. Binary comparison
preserves exact identifier identity. Check constraints enforce identifier length/trim rules and
fixed hash length. EF rejects tracked updates/deletes to receipts.

This table is why an unchanged report can return its original receipt even after the delivered
payload has expired. A receipt is a local acceptance result, not proof of Backend delivery.

### QueuedEvents

**Role:** The payload still retained for forwarding, retry or operator recovery.

| Fields                                                    | Meaning                                                                                               |
| --------------------------------------------------------- | ----------------------------------------------------------------------------------------------------- |
| `MessageId`, `SourceId`, `ExternalEventId`                | Composite FK to the same immutable receipt identity; `MessageId` is the queue PK                      |
| `PayloadJson`, `PayloadBytes`                             | Canonical report and exact UTF-8 byte accounting used for admission limits                            |
| `Status`, `Attempts`, `NextAttemptAtUtc`, `LastErrorCode` | Delivery outcome, attempt budget and next due time                                                    |
| `LeaseOwner`, `LeaseExpiresAtUtc`                         | Current worker's fenced processing ownership                                                          |
| `AcceptedAtUtc`, `DeliveredAtUtc`                         | Original acceptance and optional delivery completion                                                  |
| `Version`                                                 | Application-managed GUID concurrency token, refreshed on tracked changes; not SQL Server `rowversion` |

The status/due/lease index supports claims. Check constraints require nonnegative attempts, positive
payload bytes matching `length(CAST(PayloadJson AS BLOB))`, and a non-null lease owner/expiry
exactly while Processing. `QueueStatuses` restricts numeric membership. Workers scan the persisted
queue after startup and missed Channel wakeups; the in-memory Channel does not hold the durable
payload.

### QueueAudits

**Role:** Append-only operational history for claims, retries, delivery, dead letters and replay.

`Id` is an integer sequence PK, `MessageId` references the receipt, and `Action` references
`QueueAuditActions`. `AtUtc`, `Actor`, optional `ErrorCode` and `Attempt` explain the processing
decision. The `(MessageId, AtUtc, Id)` index supports a stable history. Because its FK points to
`IngestionReceipts`, audit survives removal of a delivered queue payload. EF rejects tracked audit
updates/deletes; this is an operational ledger, distinct from SQL business `EventHistory`.

The two remaining Agent tables, `QueueStatuses` and `QueueAuditActions`, are described in the
[classification dictionary](#agent-lookups).

---

## Integrity, concurrency and retention

| Concern                      | SQL Server                                                                                                        | Agent database                                                                                                                             |
| ---------------------------- | ----------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------ |
| Source duplicate protection  | Unique message and source/external identity in `Events`; canonical hash comparison in ingestion policy            | Unique source/external identity in `IngestionReceipts`, with atomic payload/receipt acceptance                                             |
| Command duplicate protection | Actor/operation receipt key and request hash; current authorization rechecked                                     | No human business-command queue                                                                                                            |
| Concurrent changes           | SQL-generated `RowVersion` on Events, AssignmentRequests, OutboxMessages and NotificationDeliveries               | Application GUID `Version` on queued work plus lease/owner predicates                                                                      |
| Time representation          | Application `DateTimeOffset` conventions use precision 7; framework OpenIddict timestamps have their own mappings | UTC ticks in bigint columns (INTEGER in the SQLite POC)                                                                                    |
| Audit protection             | Restricted business FKs and EF append-only history/comment guards                                                 | Receipt/audit guards and restricted receipt references                                                                                     |
| Cleanup                      | No generic business-event/inbox/receipt purge is implemented by these mappings                                    | Cleanup deletes only sufficiently old Delivered payloads, in bounded batches; receipts, queue audits, pending work and dead letters remain |

Deletes of business records and protected references generally use `Restrict`; the framework
Identity/OpenIddict relationships retain their own conventions. Foreign keys preserve relationships
but do not replace authorization, lifecycle rules or a complete archival policy. Append-only EF
guards apply to tracked context writes, not arbitrary bulk/direct SQL operations.

There is no transaction spanning Agent and Backend databases. At-least-once network delivery plus
idempotent ingestion handles the gap; it does not create distributed exactly-once delivery. The POC SQLite
WAL supports its local store, but does not provide replication, backups or disk loss
recovery. SQL execution retries are bounded. Outbox, push-delivery and presence workers handle
classified storage failures, including exhausted EF retries, retain durable work and resume polling.
See the [hosted storage recovery flow](ARCHITECTURE.md#hosted-storage-recovery) for the boundary
between retryable storage failures, shutdown cancellation and unrelated exceptions.

---

## Migrations and operational boundaries

Each context owns checked-in EF migrations and its own `__EFMigrationsHistory` table. That framework
table records `MigrationId` and `ProductVersion`; it is not a domain entity/DbSet and is not counted
among the 39 mapped tables. A model snapshot describes the last scaffolded model, not proof that a
particular running database has applied every migration.

The migrations introduce the initial schemas, receipt-scoped notification uniqueness, ACK/protected
push persistence, numeric command receipts and enum lookup tables. Application startup migration is
opt-in; the demo Compose profile enables it. Initializers verify connectivity/schema readiness and
preserve existing data on failure. Agent defaults to SQL Server with its own migration set. The
SQLite POC rejects in-memory storage and enables WAL after schema checks. SQL queue writes acquire
a transaction-owned exclusive application lock before reads, matching SQLite's single-writer
admission/claim semantics. Agent operation failures are retried by source callers or worker polling;
implicit EF execution retries are disabled around these explicit transactions.

Use the [root migration instructions](APPLICATION_SETUP.md#native-development) and standard EF commands;
check both contexts for pending model changes when the model changes. Do not edit applied migrations
or delete a database/volume to conceal a startup error. Lookup membership, indexes, filtered unique
constraints and data conversions belong in reviewed migrations, not manual repair scripts.

Keep SQL data, Agent data and required cryptographic keys when restarting or upgrading. The
notification capabilities protected by Data Protection require retained keys; issuer signing keys
and VAPID credentials have separate purposes. Agent source API-key digests and machine credentials
come from configuration, not the queue dictionary. This guide contains no connection passwords,
source keys, endpoint capabilities or token payload examples.

---

## Safe read-only examples

These queries explain relationships against the documented schema. Run them only through an
appropriately scoped operator/read-only account. They return counts and classifications rather
than private payloads; application reporting uses the authorized APIs.

SQL Server counts by current business state:

```sql
SELECT s.Code, COUNT_BIG(*) AS EventCount
FROM dbo.Events AS e
JOIN dbo.EventStatuses AS s ON s.Id = e.Status
GROUP BY s.Code
ORDER BY s.Code;
```

SQL Server notification delivery counts distinguish provider processing from inbox read state:

```sql
SELECT s.Code, COUNT_BIG(*) AS DeliveryCount
FROM dbo.NotificationDeliveries AS d
JOIN dbo.NotificationDeliveryStages AS s ON s.Id = d.Stage
GROUP BY s.Code
ORDER BY s.Code;
```

Agent outstanding queue counts, using its own classification table:

```sql
SELECT s.Code, COUNT(*) AS ItemCount, SUM(q.PayloadBytes) AS PayloadBytes
FROM QueuedEvents AS q
JOIN QueueStatuses AS s ON s.Id = q.Status
WHERE q.Status IN (1, 2, 4)
GROUP BY s.Code
ORDER BY s.Code;
```

---

## Physical column reference

The following reference transcribes every mapped property from the checked-in EF snapshots. Provider
types and required/nullability describe storage; field meanings and relationship rules are explained
above. **PK** marks membership in the primary key, not every alternate key/index. **Concurrency**
marks the EF concurrency token. SQL Server `rowversion` is database-generated; Agent GUID versions
and framework concurrency stamps have different owners. Framework optional columns do not imply
their corresponding feature is enabled. `__EFMigrationsHistory` is described separately because EF
creates it outside the mapped model.

### SQL Server physical tables

<details>
<summary>AgentSourceGrants · 4 columns</summary>

[![AgentSourceGrants table dictionary](diagrams/database/sql-agent-source-grants.svg)](diagrams/database/sql-agent-source-grants.svg)

Primary key: `AgentClientId` + `SourceId`.

| Column          | Provider type   | Required | Key/concurrency |
| --------------- | --------------- | -------- | --------------- |
| `AgentClientId` | `nvarchar(100)` | Yes      | PK              |
| `SourceId`      | `nvarchar(64)`  | Yes      | PK              |
| `ApplicationId` | `nvarchar(450)` | Yes      | —               |
| `IsEnabled`     | `bit`           | Yes      | —               |

</details>

<details>
<summary>AspNetRoleClaims · 4 columns</summary>

[![AspNetRoleClaims table dictionary](diagrams/database/sql-asp-net-role-claims.svg)](diagrams/database/sql-asp-net-role-claims.svg)

Primary key: `Id`.

| Column       | Provider type   | Required | Key/concurrency |
| ------------ | --------------- | -------- | --------------- |
| `Id`         | `int`           | Yes      | PK              |
| `ClaimType`  | `nvarchar(max)` | No       | —               |
| `ClaimValue` | `nvarchar(max)` | No       | —               |
| `RoleId`     | `nvarchar(128)` | Yes      | —               |

</details>

<details>
<summary>AspNetRoles · 4 columns</summary>

[![AspNetRoles table dictionary](diagrams/database/sql-asp-net-roles.svg)](diagrams/database/sql-asp-net-roles.svg)

Primary key: `Id`.

| Column             | Provider type   | Required | Key/concurrency |
| ------------------ | --------------- | -------- | --------------- |
| `Id`               | `nvarchar(128)` | Yes      | PK              |
| `ConcurrencyStamp` | `nvarchar(max)` | No       | Concurrency     |
| `Name`             | `nvarchar(256)` | No       | —               |
| `NormalizedName`   | `nvarchar(256)` | No       | —               |

</details>

<details>
<summary>AspNetUserClaims · 4 columns</summary>

[![AspNetUserClaims table dictionary](diagrams/database/sql-asp-net-user-claims.svg)](diagrams/database/sql-asp-net-user-claims.svg)

Primary key: `Id`.

| Column       | Provider type   | Required | Key/concurrency |
| ------------ | --------------- | -------- | --------------- |
| `Id`         | `int`           | Yes      | PK              |
| `ClaimType`  | `nvarchar(max)` | No       | —               |
| `ClaimValue` | `nvarchar(max)` | No       | —               |
| `UserId`     | `nvarchar(128)` | Yes      | —               |

</details>

<details>
<summary>AspNetUserLogins · 4 columns</summary>

[![AspNetUserLogins table dictionary](diagrams/database/sql-asp-net-user-logins.svg)](diagrams/database/sql-asp-net-user-logins.svg)

Primary key: `LoginProvider` + `ProviderKey`.

| Column                | Provider type   | Required | Key/concurrency |
| --------------------- | --------------- | -------- | --------------- |
| `LoginProvider`       | `nvarchar(128)` | Yes      | PK              |
| `ProviderKey`         | `nvarchar(128)` | Yes      | PK              |
| `ProviderDisplayName` | `nvarchar(max)` | No       | —               |
| `UserId`              | `nvarchar(128)` | Yes      | —               |

</details>

<details>
<summary>AspNetUserRoles · 2 columns</summary>

[![AspNetUserRoles table dictionary](diagrams/database/sql-asp-net-user-roles.svg)](diagrams/database/sql-asp-net-user-roles.svg)

Primary key: `UserId` + `RoleId`.

| Column   | Provider type   | Required | Key/concurrency |
| -------- | --------------- | -------- | --------------- |
| `UserId` | `nvarchar(128)` | Yes      | PK              |
| `RoleId` | `nvarchar(128)` | Yes      | PK              |

</details>

<details>
<summary>AspNetUsers · 16 columns</summary>

[![AspNetUsers table dictionary](diagrams/database/sql-asp-net-users.svg)](diagrams/database/sql-asp-net-users.svg)

Primary key: `Id`.

| Column                 | Provider type       | Required | Key/concurrency |
| ---------------------- | ------------------- | -------- | --------------- |
| `Id`                   | `nvarchar(128)`     | Yes      | PK              |
| `AccessFailedCount`    | `int`               | Yes      | —               |
| `ConcurrencyStamp`     | `nvarchar(max)`     | No       | Concurrency     |
| `Email`                | `nvarchar(256)`     | No       | —               |
| `EmailConfirmed`       | `bit`               | Yes      | —               |
| `IsEnabled`            | `bit`               | Yes      | —               |
| `LockoutEnabled`       | `bit`               | Yes      | —               |
| `LockoutEnd`           | `datetimeoffset(7)` | No       | —               |
| `NormalizedEmail`      | `nvarchar(256)`     | No       | —               |
| `NormalizedUserName`   | `nvarchar(256)`     | No       | —               |
| `PasswordHash`         | `nvarchar(max)`     | No       | —               |
| `PhoneNumber`          | `nvarchar(max)`     | No       | —               |
| `PhoneNumberConfirmed` | `bit`               | Yes      | —               |
| `SecurityStamp`        | `nvarchar(max)`     | No       | —               |
| `TwoFactorEnabled`     | `bit`               | Yes      | —               |
| `UserName`             | `nvarchar(256)`     | No       | —               |

</details>

<details>
<summary>AspNetUserTokens · 4 columns</summary>

[![AspNetUserTokens table dictionary](diagrams/database/sql-asp-net-user-tokens.svg)](diagrams/database/sql-asp-net-user-tokens.svg)

Primary key: `UserId` + `LoginProvider` + `Name`.

| Column          | Provider type   | Required | Key/concurrency |
| --------------- | --------------- | -------- | --------------- |
| `UserId`        | `nvarchar(128)` | Yes      | PK              |
| `LoginProvider` | `nvarchar(128)` | Yes      | PK              |
| `Name`          | `nvarchar(128)` | Yes      | PK              |
| `Value`         | `nvarchar(max)` | No       | —               |

</details>

<details>
<summary>AssignmentRequests · 8 columns</summary>

[![AssignmentRequests table dictionary](diagrams/database/sql-assignment-requests.svg)](diagrams/database/sql-assignment-requests.svg)

Primary key: `Id`.

| Column            | Provider type       | Required | Key/concurrency |
| ----------------- | ------------------- | -------- | --------------- |
| `Id`              | `uniqueidentifier`  | Yes      | PK              |
| `DecidedAtUtc`    | `datetimeoffset(7)` | No       | —               |
| `DecidedByUserId` | `nvarchar(128)`     | No       | —               |
| `EventId`         | `uniqueidentifier`  | Yes      | —               |
| `RequestedAtUtc`  | `datetimeoffset(7)` | Yes      | —               |
| `RowVersion`      | `rowversion`        | Yes      | Concurrency     |
| `Status`          | `int`               | Yes      | —               |
| `TechnicianId`    | `nvarchar(128)`     | Yes      | —               |

</details>

<details>
<summary>AssignmentRequestStatuses · 3 columns</summary>

[![AssignmentRequestStatuses table dictionary](diagrams/database/sql-assignment-request-statuses.svg)](diagrams/database/sql-assignment-request-statuses.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>AuditActorTypes · 3 columns</summary>

[![AuditActorTypes table dictionary](diagrams/database/sql-audit-actor-types.svg)](diagrams/database/sql-audit-actor-types.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>CommandReceipts · 9 columns</summary>

[![CommandReceipts table dictionary](diagrams/database/sql-command-receipts.svg)](diagrams/database/sql-command-receipts.svg)

Primary key: `ActorUserId` + `OperationId`.

| Column           | Provider type       | Required | Key/concurrency |
| ---------------- | ------------------- | -------- | --------------- |
| `ActorUserId`    | `nvarchar(128)`     | Yes      | PK              |
| `OperationId`    | `uniqueidentifier`  | Yes      | PK              |
| `CommandKind`    | `int`               | Yes      | —               |
| `CompletedAtUtc` | `datetimeoffset(7)` | Yes      | —               |
| `Id`             | `uniqueidentifier`  | Yes      | —               |
| `RequestHash`    | `varchar(64)`       | Yes      | —               |
| `ResultCode`     | `int`               | Yes      | —               |
| `ResultId`       | `uniqueidentifier`  | No       | —               |
| `TargetId`       | `uniqueidentifier`  | Yes      | —               |

</details>

<details>
<summary>CommandResultCodes · 3 columns</summary>

[![CommandResultCodes table dictionary](diagrams/database/sql-command-result-codes.svg)](diagrams/database/sql-command-result-codes.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>EventActions · 3 columns</summary>

[![EventActions table dictionary](diagrams/database/sql-event-actions.svg)](diagrams/database/sql-event-actions.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>EventCommandKinds · 3 columns</summary>

[![EventCommandKinds table dictionary](diagrams/database/sql-event-command-kinds.svg)](diagrams/database/sql-event-command-kinds.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>EventComments · 5 columns</summary>

[![EventComments table dictionary](diagrams/database/sql-event-comments.svg)](diagrams/database/sql-event-comments.svg)

Primary key: `Id`.

| Column         | Provider type       | Required | Key/concurrency |
| -------------- | ------------------- | -------- | --------------- |
| `Id`           | `uniqueidentifier`  | Yes      | PK              |
| `AuthorUserId` | `nvarchar(128)`     | Yes      | —               |
| `CreatedAtUtc` | `datetimeoffset(7)` | Yes      | —               |
| `EventId`      | `uniqueidentifier`  | Yes      | —               |
| `Text`         | `nvarchar(2000)`    | Yes      | —               |

</details>

<details>
<summary>EventHistory · 13 columns</summary>

[![EventHistory table dictionary](diagrams/database/sql-event-history.svg)](diagrams/database/sql-event-history.svg)

Primary key: `Id`.

| Column            | Provider type       | Required | Key/concurrency |
| ----------------- | ------------------- | -------- | --------------- |
| `Id`              | `uniqueidentifier`  | Yes      | PK              |
| `Action`          | `int`               | Yes      | —               |
| `ActorId`         | `nvarchar(128)`     | Yes      | —               |
| `ActorType`       | `int`               | Yes      | —               |
| `CreatedAtUtc`    | `datetimeoffset(7)` | Yes      | —               |
| `EventId`         | `uniqueidentifier`  | Yes      | —               |
| `NewPriority`     | `int`               | Yes      | —               |
| `NewStatus`       | `int`               | Yes      | —               |
| `NewTechnicianId` | `nvarchar(128)`     | No       | —               |
| `OldPriority`     | `int`               | No       | —               |
| `OldStatus`       | `int`               | No       | —               |
| `OldTechnicianId` | `nvarchar(128)`     | No       | —               |
| `Reason`          | `nvarchar(500)`     | No       | —               |

</details>

<details>
<summary>EventPriorities · 3 columns</summary>

[![EventPriorities table dictionary](diagrams/database/sql-event-priorities.svg)](diagrams/database/sql-event-priorities.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>Events · 19 columns</summary>

[![Events table dictionary](diagrams/database/sql-events.svg)](diagrams/database/sql-events.svg)

Primary key: `Id`.

| Column                 | Provider type       | Required | Key/concurrency |
| ---------------------- | ------------------- | -------- | --------------- |
| `Id`                   | `uniqueidentifier`  | Yes      | PK              |
| `AssignedTechnicianId` | `nvarchar(128)`     | No       | —               |
| `Description`          | `nvarchar(2000)`    | No       | —               |
| `ExternalEventId`      | `nvarchar(128)`     | Yes      | —               |
| `Latitude`             | `decimal(9,6)`      | No       | —               |
| `LocationLabel`        | `nvarchar(200)`     | No       | —               |
| `Longitude`            | `decimal(9,6)`      | No       | —               |
| `MessageId`            | `uniqueidentifier`  | Yes      | —               |
| `OccurredAtUtc`        | `datetimeoffset(7)` | Yes      | —               |
| `PayloadHash`          | `varchar(64)`       | Yes      | —               |
| `Priority`             | `int`               | Yes      | —               |
| `ReceivedAtUtc`        | `datetimeoffset(7)` | Yes      | —               |
| `Revision`             | `bigint`            | Yes      | —               |
| `RowVersion`           | `rowversion`        | Yes      | Concurrency     |
| `SourceId`             | `nvarchar(64)`      | Yes      | —               |
| `Status`               | `int`               | Yes      | —               |
| `Title`                | `nvarchar(200)`     | Yes      | —               |
| `Type`                 | `nvarchar(64)`      | Yes      | —               |
| `UpdatedAtUtc`         | `datetimeoffset(7)` | Yes      | —               |

</details>

<details>
<summary>EventSources · 3 columns</summary>

[![EventSources table dictionary](diagrams/database/sql-event-sources.svg)](diagrams/database/sql-event-sources.svg)

Primary key: `Id`.

| Column        | Provider type   | Required | Key/concurrency |
| ------------- | --------------- | -------- | --------------- |
| `Id`          | `nvarchar(64)`  | Yes      | PK              |
| `DisplayName` | `nvarchar(200)` | Yes      | —               |
| `IsEnabled`   | `bit`           | Yes      | —               |

</details>

<details>
<summary>EventStatuses · 3 columns</summary>

[![EventStatuses table dictionary](diagrams/database/sql-event-statuses.svg)](diagrams/database/sql-event-statuses.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>NotificationDeliveries · 12 columns</summary>

[![NotificationDeliveries table dictionary](diagrams/database/sql-notification-deliveries.svg)](diagrams/database/sql-notification-deliveries.svg)

Primary key: `Id`.

| Column                  | Provider type       | Required | Key/concurrency |
| ----------------------- | ------------------- | -------- | --------------- |
| `Id`                    | `uniqueidentifier`  | Yes      | PK              |
| `Attempts`              | `int`               | Yes      | —               |
| `LastErrorCode`         | `nvarchar(128)`     | No       | —               |
| `LeaseExpiresAtUtc`     | `datetimeoffset(7)` | No       | —               |
| `LeaseOwner`            | `nvarchar(128)`     | No       | —               |
| `NextAttemptAtUtc`      | `datetimeoffset(7)` | Yes      | —               |
| `NotificationId`        | `uniqueidentifier`  | Yes      | —               |
| `ProviderAcceptedAtUtc` | `datetimeoffset(7)` | No       | —               |
| `RowVersion`            | `rowversion`        | Yes      | Concurrency     |
| `Stage`                 | `int`               | Yes      | —               |
| `SubscriptionId`        | `uniqueidentifier`  | Yes      | —               |
| `UserId`                | `nvarchar(128)`     | Yes      | —               |

</details>

<details>
<summary>NotificationDeliveryStages · 3 columns</summary>

[![NotificationDeliveryStages table dictionary](diagrams/database/sql-notification-delivery-stages.svg)](diagrams/database/sql-notification-delivery-stages.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>NotificationKinds · 3 columns</summary>

[![NotificationKinds table dictionary](diagrams/database/sql-notification-kinds.svg)](diagrams/database/sql-notification-kinds.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>OpenIddictApplications · 16 columns</summary>

[![OpenIddictApplications table dictionary](diagrams/database/sql-open-iddict-applications.svg)](diagrams/database/sql-open-iddict-applications.svg)

Primary key: `Id`.

| Column                   | Provider type   | Required | Key/concurrency |
| ------------------------ | --------------- | -------- | --------------- |
| `Id`                     | `nvarchar(450)` | Yes      | PK              |
| `ApplicationType`        | `nvarchar(50)`  | No       | —               |
| `ClientId`               | `nvarchar(100)` | No       | —               |
| `ClientSecret`           | `nvarchar(max)` | No       | —               |
| `ClientType`             | `nvarchar(50)`  | No       | —               |
| `ConcurrencyToken`       | `nvarchar(50)`  | No       | Concurrency     |
| `ConsentType`            | `nvarchar(50)`  | No       | —               |
| `DisplayName`            | `nvarchar(max)` | No       | —               |
| `DisplayNames`           | `nvarchar(max)` | No       | —               |
| `JsonWebKeySet`          | `nvarchar(max)` | No       | —               |
| `Permissions`            | `nvarchar(max)` | No       | —               |
| `PostLogoutRedirectUris` | `nvarchar(max)` | No       | —               |
| `Properties`             | `nvarchar(max)` | No       | —               |
| `RedirectUris`           | `nvarchar(max)` | No       | —               |
| `Requirements`           | `nvarchar(max)` | No       | —               |
| `Settings`               | `nvarchar(max)` | No       | —               |

</details>

<details>
<summary>OpenIddictAuthorizations · 9 columns</summary>

[![OpenIddictAuthorizations table dictionary](diagrams/database/sql-open-iddict-authorizations.svg)](diagrams/database/sql-open-iddict-authorizations.svg)

Primary key: `Id`.

| Column             | Provider type   | Required | Key/concurrency |
| ------------------ | --------------- | -------- | --------------- |
| `Id`               | `nvarchar(450)` | Yes      | PK              |
| `ApplicationId`    | `nvarchar(450)` | No       | —               |
| `ConcurrencyToken` | `nvarchar(50)`  | No       | Concurrency     |
| `CreationDate`     | `datetime2`     | No       | —               |
| `Properties`       | `nvarchar(max)` | No       | —               |
| `Scopes`           | `nvarchar(max)` | No       | —               |
| `Status`           | `nvarchar(50)`  | No       | —               |
| `Subject`          | `nvarchar(400)` | No       | —               |
| `Type`             | `nvarchar(50)`  | No       | —               |

</details>

<details>
<summary>OpenIddictScopes · 9 columns</summary>

[![OpenIddictScopes table dictionary](diagrams/database/sql-open-iddict-scopes.svg)](diagrams/database/sql-open-iddict-scopes.svg)

Primary key: `Id`.

| Column             | Provider type   | Required | Key/concurrency |
| ------------------ | --------------- | -------- | --------------- |
| `Id`               | `nvarchar(450)` | Yes      | PK              |
| `ConcurrencyToken` | `nvarchar(50)`  | No       | Concurrency     |
| `Description`      | `nvarchar(max)` | No       | —               |
| `Descriptions`     | `nvarchar(max)` | No       | —               |
| `DisplayName`      | `nvarchar(max)` | No       | —               |
| `DisplayNames`     | `nvarchar(max)` | No       | —               |
| `Name`             | `nvarchar(200)` | No       | —               |
| `Properties`       | `nvarchar(max)` | No       | —               |
| `Resources`        | `nvarchar(max)` | No       | —               |

</details>

<details>
<summary>OpenIddictTokens · 13 columns</summary>

[![OpenIddictTokens table dictionary](diagrams/database/sql-open-iddict-tokens.svg)](diagrams/database/sql-open-iddict-tokens.svg)

Primary key: `Id`.

| Column             | Provider type   | Required | Key/concurrency |
| ------------------ | --------------- | -------- | --------------- |
| `Id`               | `nvarchar(450)` | Yes      | PK              |
| `ApplicationId`    | `nvarchar(450)` | No       | —               |
| `AuthorizationId`  | `nvarchar(450)` | No       | —               |
| `ConcurrencyToken` | `nvarchar(50)`  | No       | Concurrency     |
| `CreationDate`     | `datetime2`     | No       | —               |
| `ExpirationDate`   | `datetime2`     | No       | —               |
| `Payload`          | `nvarchar(max)` | No       | —               |
| `Properties`       | `nvarchar(max)` | No       | —               |
| `RedemptionDate`   | `datetime2`     | No       | —               |
| `ReferenceId`      | `nvarchar(100)` | No       | —               |
| `Status`           | `nvarchar(50)`  | No       | —               |
| `Subject`          | `nvarchar(400)` | No       | —               |
| `Type`             | `nvarchar(150)` | No       | —               |

</details>

<details>
<summary>OutboxMessages · 16 columns</summary>

[![OutboxMessages table dictionary](diagrams/database/sql-outbox-messages.svg)](diagrams/database/sql-outbox-messages.svg)

Primary key: `Id`.

| Column                         | Provider type       | Required | Key/concurrency |
| ------------------------------ | ------------------- | -------- | --------------- |
| `Id`                           | `uniqueidentifier`  | Yes      | PK              |
| `AcknowledgementDeadlineUtc`   | `datetimeoffset(7)` | No       | —               |
| `AcknowledgementEligibleAtUtc` | `datetimeoffset(7)` | No       | —               |
| `Attempts`                     | `int`               | Yes      | —               |
| `Audience`                     | `nvarchar(256)`     | No       | —               |
| `LastErrorCode`                | `nvarchar(128)`     | No       | —               |
| `LeaseExpiresAtUtc`            | `datetimeoffset(7)` | No       | —               |
| `LeaseOwner`                   | `nvarchar(128)`     | No       | —               |
| `NextAttemptAtUtc`             | `datetimeoffset(7)` | Yes      | —               |
| `NotificationId`               | `uniqueidentifier`  | No       | —               |
| `OperationId`                  | `uniqueidentifier`  | Yes      | —               |
| `PayloadJson`                  | `nvarchar(2000)`    | No       | —               |
| `ProcessedAtUtc`               | `datetimeoffset(7)` | No       | —               |
| `RowVersion`                   | `rowversion`        | Yes      | Concurrency     |
| `Stage`                        | `int`               | Yes      | —               |
| `WorkKind`                     | `int`               | Yes      | —               |

</details>

<details>
<summary>OutboxStages · 3 columns</summary>

[![OutboxStages table dictionary](diagrams/database/sql-outbox-stages.svg)](diagrams/database/sql-outbox-stages.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>OutboxWorkKinds · 3 columns</summary>

[![OutboxWorkKinds table dictionary](diagrams/database/sql-outbox-work-kinds.svg)](diagrams/database/sql-outbox-work-kinds.svg)

Primary key: `Id`.

| Column        | Provider type  | Required | Key/concurrency |
| ------------- | -------------- | -------- | --------------- |
| `Id`          | `int`          | Yes      | PK              |
| `Code`        | `nvarchar(64)` | Yes      | —               |
| `DisplayName` | `nvarchar(64)` | Yes      | —               |

</details>

<details>
<summary>PushSessionBindings · 5 columns</summary>

[![PushSessionBindings table dictionary](diagrams/database/sql-push-session-bindings.svg)](diagrams/database/sql-push-session-bindings.svg)

Primary key: `SubscriptionId` + `SessionId`.

| Column           | Provider type       | Required | Key/concurrency |
| ---------------- | ------------------- | -------- | --------------- |
| `SubscriptionId` | `uniqueidentifier`  | Yes      | PK              |
| `SessionId`      | `nvarchar(128)`     | Yes      | PK              |
| `CreatedAtUtc`   | `datetimeoffset(7)` | Yes      | —               |
| `RevokedAtUtc`   | `datetimeoffset(7)` | No       | —               |
| `UserId`         | `nvarchar(128)`     | Yes      | —               |

</details>

<details>
<summary>PushSubscriptions · 10 columns</summary>

[![PushSubscriptions table dictionary](diagrams/database/sql-push-subscriptions.svg)](diagrams/database/sql-push-subscriptions.svg)

Primary key: `Id`.

| Column         | Provider type       | Required | Key/concurrency |
| -------------- | ------------------- | -------- | --------------- |
| `Id`           | `uniqueidentifier`  | Yes      | PK              |
| `Auth`         | `nvarchar(1024)`    | Yes      | —               |
| `CreatedAtUtc` | `datetimeoffset(7)` | Yes      | —               |
| `DeviceId`     | `nvarchar(128)`     | Yes      | —               |
| `Endpoint`     | `nvarchar(max)`     | Yes      | —               |
| `EndpointHash` | `varchar(64)`       | Yes      | —               |
| `IsEnabled`    | `bit`               | Yes      | —               |
| `P256dh`       | `nvarchar(1024)`    | Yes      | —               |
| `UpdatedAtUtc` | `datetimeoffset(7)` | Yes      | —               |
| `UserId`       | `nvarchar(128)`     | Yes      | —               |

</details>

<details>
<summary>UserNotifications · 11 columns</summary>

[![UserNotifications table dictionary](diagrams/database/sql-user-notifications.svg)](diagrams/database/sql-user-notifications.svg)

Primary key: `Id`.

| Column              | Provider type       | Required | Key/concurrency |
| ------------------- | ------------------- | -------- | --------------- |
| `Id`                | `uniqueidentifier`  | Yes      | PK              |
| `AcknowledgedAtUtc` | `datetimeoffset(7)` | No       | —               |
| `CommandReceiptId`  | `uniqueidentifier`  | No       | —               |
| `CreatedAtUtc`      | `datetimeoffset(7)` | Yes      | —               |
| `EventId`           | `uniqueidentifier`  | No       | —               |
| `Kind`              | `int`               | Yes      | —               |
| `Message`           | `nvarchar(500)`     | Yes      | —               |
| `OperationId`       | `uniqueidentifier`  | Yes      | —               |
| `ReadAtUtc`         | `datetimeoffset(7)` | No       | —               |
| `Title`             | `nvarchar(200)`     | Yes      | —               |
| `UserId`            | `nvarchar(128)`     | Yes      | —               |

</details>

### Agent SQL Server and SQLite POC physical tables

Regular Agent SQL schema is owned by
[SqlServerAgentDbContext](../server/FieldEventManagement.Agent/Persistence/SqlServerAgentDbContext.cs)
and its [SQL migrations](../server/FieldEventManagement.Agent/Persistence/SqlServerMigrations).
The same five tables use SQL `uniqueidentifier` IDs/version tokens, `bigint` UTC ticks and byte
counts, `nvarchar` text and an identity `bigint` audit ID. Source/external identifiers use
`Latin1_General_100_BIN2`; payload size checks measure UTF-8 bytes with a UTF-8 collation.
The field cards below document the retained SQLite POC representation and migration history.

<details>
<summary>IngestionReceipts · 5 columns</summary>

[![IngestionReceipts table dictionary](diagrams/database/sqlite-ingestion-receipts.svg)](diagrams/database/sqlite-ingestion-receipts.svg)

Primary key: `MessageId`.

| Column            | Provider type | Required | Key/concurrency |
| ----------------- | ------------- | -------- | --------------- |
| `MessageId`       | `TEXT`        | Yes      | PK              |
| `AcceptedAtUtc`   | `INTEGER`     | Yes      | —               |
| `ExternalEventId` | `TEXT`        | Yes      | —               |
| `PayloadHash`     | `TEXT`        | Yes      | —               |
| `SourceId`        | `TEXT`        | Yes      | —               |

</details>

<details>
<summary>QueueAuditActions · 3 columns</summary>

[![QueueAuditActions table dictionary](diagrams/database/sqlite-queue-audit-actions.svg)](diagrams/database/sqlite-queue-audit-actions.svg)

Primary key: `Id`.

| Column        | Provider type | Required | Key/concurrency |
| ------------- | ------------- | -------- | --------------- |
| `Id`          | `INTEGER`     | Yes      | PK              |
| `Code`        | `TEXT`        | Yes      | —               |
| `DisplayName` | `TEXT`        | Yes      | —               |

</details>

<details>
<summary>QueueAudits · 7 columns</summary>

[![QueueAudits table dictionary](diagrams/database/sqlite-queue-audits.svg)](diagrams/database/sqlite-queue-audits.svg)

Primary key: `Id`.

| Column      | Provider type | Required | Key/concurrency |
| ----------- | ------------- | -------- | --------------- |
| `Id`        | `INTEGER`     | Yes      | PK              |
| `Action`    | `INTEGER`     | Yes      | —               |
| `Actor`     | `TEXT`        | Yes      | —               |
| `AtUtc`     | `INTEGER`     | Yes      | —               |
| `Attempt`   | `INTEGER`     | Yes      | —               |
| `ErrorCode` | `TEXT`        | No       | —               |
| `MessageId` | `TEXT`        | Yes      | —               |

</details>

<details>
<summary>QueuedEvents · 14 columns</summary>

[![QueuedEvents table dictionary](diagrams/database/sqlite-queued-events.svg)](diagrams/database/sqlite-queued-events.svg)

Primary key: `MessageId`.

| Column              | Provider type | Required | Key/concurrency |
| ------------------- | ------------- | -------- | --------------- |
| `MessageId`         | `TEXT`        | Yes      | PK              |
| `AcceptedAtUtc`     | `INTEGER`     | Yes      | —               |
| `Attempts`          | `INTEGER`     | Yes      | —               |
| `DeliveredAtUtc`    | `INTEGER`     | No       | —               |
| `ExternalEventId`   | `TEXT`        | Yes      | —               |
| `LastErrorCode`     | `TEXT`        | No       | —               |
| `LeaseExpiresAtUtc` | `INTEGER`     | No       | —               |
| `LeaseOwner`        | `TEXT`        | No       | —               |
| `NextAttemptAtUtc`  | `INTEGER`     | Yes      | —               |
| `PayloadBytes`      | `INTEGER`     | Yes      | —               |
| `PayloadJson`       | `TEXT`        | Yes      | —               |
| `SourceId`          | `TEXT`        | Yes      | —               |
| `Status`            | `INTEGER`     | Yes      | —               |
| `Version`           | `TEXT`        | Yes      | Concurrency     |

</details>

<details>
<summary>QueueStatuses · 3 columns</summary>

[![QueueStatuses table dictionary](diagrams/database/sqlite-queue-statuses.svg)](diagrams/database/sqlite-queue-statuses.svg)

Primary key: `Id`.

| Column        | Provider type | Required | Key/concurrency |
| ------------- | ------------- | -------- | --------------- |
| `Id`          | `INTEGER`     | Yes      | PK              |
| `Code`        | `TEXT`        | Yes      | —               |
| `DisplayName` | `TEXT`        | Yes      | —               |

</details>

---

## Source owners

| Subject                                                       | Implemented owner                                                                                                                                                                        |
| ------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Backend model, lookup seeding and append-only guards          | [AppDbContext](../server/FieldEventManagement.Backend/Persistence/AppDbContext.cs)                                                                                                       |
| Backend column mappings, constraints and FKs                  | [Configurations](../server/FieldEventManagement.Backend/Persistence/Configurations)                                                                                                      |
| Backend physical model snapshot and migrations                | [SQL snapshot](../server/FieldEventManagement.Backend/Persistence/Migrations/AppDbContextModelSnapshot.cs), [migrations](../server/FieldEventManagement.Backend/Persistence/Migrations)  |
| Agent model, UTC-tick conversion and concurrency/audit guards | [AgentDbContext](../server/FieldEventManagement.Agent/Persistence/AgentDbContext.cs)                                                                                                     |
| Agent columns, constraints and FKs                            | [Configurations](../server/FieldEventManagement.Agent/Persistence/Configurations)                                                                                                        |
| Agent SQLite POC snapshot and migrations                      | [SQLite snapshot](../server/FieldEventManagement.Agent/Persistence/Migrations/AgentDbContextModelSnapshot.cs), [migrations](../server/FieldEventManagement.Agent/Persistence/Migrations) |
| Agent SQL model and migrations                                | [SQL model](../server/FieldEventManagement.Agent/Persistence/SqlServerAgentDbContext.cs), [SQL migrations](../server/FieldEventManagement.Agent/Persistence/SqlServerMigrations)         |
| Backend idempotent ingestion                                  | [EventIngestionService](../server/FieldEventManagement.Backend/Features/Ingestion/EventIngestionService.cs)                                                                              |
| Human workflow and receipt transaction                        | [EventCommandService](../server/FieldEventManagement.Backend/Features/Workflow/EventCommandService.cs)                                                                                   |
| Session eligibility and revocation                            | [HumanSessions](../server/FieldEventManagement.Backend/Authentication/HumanSessions.cs)                                                                                                  |
| Agent payload cleanup/replay                                  | [QueueMaintenance](../server/FieldEventManagement.Agent/Operations/QueueMaintenance.cs)                                                                                                  |

Keep this guide and the physical reference aligned when source models/migrations change. Source
review supports this dictionary; applying migrations and exercising actual provider constraints
remain separate verification activities whose dated outcomes belong in [quality review](QUALITY_REVIEW.md).
