# Offline application

Planned browser storage/replay, full-feature flow and technical stack.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

All offline diagrams describe future designs, not implemented runtime behavior. This guide retains
editable sources for the expanded conceptual flow and stack below;
[architecture](../../ARCHITECTURE.md#offline-technician-synchronization--future-design) owns the
original technician foundation. These diagrams do not approve implementation or establish delivery.

| Diagram                                                                   | Reading guide                                                                                                                                                                                                                                                                                                                             |
| ------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Offline command and recovery flow](offline-command-replay.svg)           | Follow local intent, reauthentication, authorized refresh, frozen-request dispatch and SQL receipt/commit. Distinguish accepted work from lost responses, conflicts and confirmed access loss. Browser durability is proposed; server replay protection exists.                                                                           |
| [Offline technical stack and package owners](offline-technical-stack.svg) | Pinned Angular/RxJS/OIDC/generated SDK owners connect to existing Carter/domain/EF Core/SQL layers. Dashed panels identify proposed native IndexedDB and synchronization work; the Agent remains ingestion-only.                                                                                                                          |
| [Offline technician synchronization](offline-technician-design.svg)       | Proposed assigned-event detail, downloaded history/comments and versioned reference data stay separate from pending actions. Same-user authentication precedes ordered replay; uncertain requests keep their original identity/version. Conflicts require review and access loss purges private event data. This flow is not implemented. |
| [Full offline application flow](offline-application-flow.svg)             | Authorized download, durable intent, browser/companion runners and authoritative replay outcomes.                                                                                                                                                                                                                                         |
| [Offline application technical stack](offline-application-stack.svg)      | Existing Angular/.NET owners versus proposed IndexedDB, vault, checkpoint and Windows companion components.                                                                                                                                                                                                                               |

## Full offline application flow

Conceptual future design; implementation and acceptance remain pending.

[![Full offline application flow](offline-application-flow.svg)](offline-application-flow.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Download[Online enrollment and authorized download] --> Unlock[Local session or proposed vault unlock]
    Unlock --> Save[Atomic IndexedDB intent and tentative overlay]
    Save --> Browser[Foreground browser runner with Web Locks]
    Save --> Handoff[Secure durable companion handoff]
    Handoff --> Companion[Windows background runner with valid delegation]
    Browser --> Backend[Backend checks access, versions and prior receipts]
    Companion --> Backend
    Backend --> Accepted[Persist acceptance then refresh and release dependencies]
    Backend --> Conflict[Pause conflicting chain for explicit review]
    Backend --> Lost[Lock or redact after expiry or access loss]
```

</details>

## Offline application technical stack

Conceptual future design; implementation and acceptance remain pending.

[![Offline application technical stack](offline-application-stack.svg)](offline-application-stack.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    subgraph Existing[Existing application components]
        UI[Angular and Material 22.3 / TypeScript 6 / RxJS 7]
        Auth[AuthService and angular-oauth2-oidc: memory tokens]
        API[ASP.NET Core / Carter / FluentValidation / Stateless / OpenIddict]
        SQL[EF Core SQL Server: business data and command receipts]
        Agent[Separate ingestion Agent and durable source queue]
    end
    subgraph Proposed[Proposed offline additions]
        Local[Native IndexedDB snapshots and pending operations]
        Runner[Web Locks owner and BroadcastChannel hints]
        Vault[Encrypted local vault and bounded offline grant]
        Contract[Immutable command checkpoints and background delegation]
        Host[Separate per-user Windows .NET companion and durable ledger]
        Bridge[Reviewed authenticated local bridge]
    end
    UI --> Auth
    UI --> API
    API --> SQL
    UI -.-> Local
    Vault -.-> Local
    Runner -.-> Local
    Runner -.-> API
    UI -.-> Bridge
    Bridge -.-> Host
    Host -.-> API
    Contract -.-> API
    Agent --> API
```

</details>
