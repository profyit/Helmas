# Diagram library

This library contains 95 standalone SVG illustrations grouped by application functionality.
Open a group for its reading guides and full-size illustrations. The owning Markdown retains editable
Mermaid for flows and relationships; database field cards and selected offline layouts use native SVG.
Update a diagram and its owner together.

| Functionality                                                     | SVGs | Coverage                                                                      |
| ----------------------------------------------------------------- | ---: | ----------------------------------------------------------------------------- |
| [System boundaries](system/SYSTEM_DIAGRAMS.md)                    |    3 | Components, deployment and trust boundaries.                                  |
| [Source ingestion and delivery](ingestion/INGESTION_DIAGRAMS.md)  |    7 | Agent alternatives, admission, canonical identity and durable forwarding.     |
| [Event workflows](events/EVENT_WORKFLOW_DIAGRAMS.md)              |    3 | Lifecycle transitions, command replay and assignment-request decisions.       |
| [Authentication](authentication/AUTHENTICATION_DIAGRAMS.md)       |    1 | Human sign-in, token exchange and server authorization.                       |
| [Notifications and push](notifications/NOTIFICATION_DIAGRAMS.md)  |    4 | Enrollment, session bindings, live ACK, fallback and notification clicks.     |
| [Client experience and data flows](client/CLIENT_DIAGRAMS.md)     |    7 | Feature state, paging, dialogs, drafts, reconciliation and app-shell updates. |
| [Database tables and persistence](database/DATABASE_DIAGRAMS.md)  |   49 | Table dictionaries, relationships, ownership and transaction boundaries.      |
| [Offline application](offline/OFFLINE_DIAGRAMS.md)                |    5 | Planned browser storage/replay, full-feature flow and technical stack.        |
| [Setup and operational demos](operations/OPERATIONS_DIAGRAMS.md)  |    2 | Stack startup and reproducible role workflows.                                |
| [Background jobs](background-jobs/BACKGROUND_JOB_DIAGRAMS.md)     |    1 | Hosted storage polling, failure classification and recovery.                  |
| [Engineering guidance](guidance/ENGINEERING_GUIDANCE_DIAGRAMS.md) |   13 | Repository work, reviews, documentation ownership and open-source inventory.  |

## Reading the illustrations

Queue DB labels refer to the Agent's separate SQL Server database in regular native/Docker runs.
The standalone POC uses SQLite for both apps. Agent field cards labelled SQLite POC describe that
retained provider representation; the [database guide](../DATABASE.md) also links the SQL schema.

Test-owned [layer and coverage-flow diagrams](../../tests/TESTING_GUIDE.md) live with the test
project, alongside its visual-report procedure. They are separate from the application SVG groups
counted above; generated coverage badges/charts belong in ignored test results.

Titles and reading guides explain the boundary being illustrated. Current runtime, conceptual
alternatives, engineering procedures and proposed offline components remain explicitly labelled.
Future diagrams do not establish implemented behavior or completed acceptance.

The [offline group](offline/OFFLINE_DIAGRAMS.md) brings the technician foundation and full-feature flow/stack
together. The offline implementation plan (local-only `OFFLINE_IMPLEMENTATION_PLAN.md`) owns the expanded
proposed scope, including dispatcher commands, requests, inbox synchronization, local unlock and the
Windows background companion. The [architecture](../ARCHITECTURE.md) owns application design.

SVGs use selectable text, readable system fonts, accessible titles/descriptions and self-contained
light layouts. They contain no scripts, remote fonts or embedded screenshots. Mermaid exports use
the existing renderer; crafted native layouts retain matching Mermaid in their owning Markdown.
Execution evidence belongs in the main record (local-only `IMPLEMENTATION_PLAN.md`) or the dedicated
feature plan, not in gallery captions.
