# Diagram library

This library contains 94 standalone SVG illustrations grouped by application functionality.
Open a group for its reading guides and full-size illustrations. The owning Markdown retains editable
Mermaid for flows and relationships; database field cards and selected offline layouts use native SVG.
Update a diagram and its owner together.

| Functionality                                         | SVGs | Coverage                                                                      |
| ----------------------------------------------------- | ---: | ----------------------------------------------------------------------------- |
| [System boundaries](system/README.md)                 |    3 | Components, deployment and trust boundaries.                                  |
| [Source ingestion and delivery](ingestion/README.md)  |    7 | Agent alternatives, admission, canonical identity and durable forwarding.     |
| [Event workflows](events/README.md)                   |    3 | Lifecycle transitions, command replay and assignment-request decisions.       |
| [Authentication](authentication/README.md)            |    1 | Human sign-in, token exchange and server authorization.                       |
| [Notifications and push](notifications/README.md)     |    4 | Enrollment, session bindings, live ACK, fallback and notification clicks.     |
| [Client experience and data flows](client/README.md)  |    7 | Feature state, paging, dialogs, drafts, reconciliation and app-shell updates. |
| [Database tables and persistence](database/README.md) |   49 | Table dictionaries, relationships, ownership and transaction boundaries.      |
| [Offline application](offline/README.md)              |    5 | Planned browser storage/replay, full-feature flow and technical stack.        |
| [Setup and operational demos](operations/README.md)   |    2 | Stack startup and reproducible role workflows.                                |
| [Background jobs](background-jobs/README.md)          |    1 | Hosted storage polling, failure classification and recovery.                  |
| [Engineering guidance](guidance/README.md)            |   12 | Repository work, reviews and documentation ownership.                         |

## Reading the illustrations

Titles and reading guides explain the boundary being illustrated. Current runtime, conceptual
alternatives, engineering procedures and proposed offline components remain explicitly labelled.
Future diagrams do not establish implemented behavior or completed acceptance.

The [offline group](offline/README.md) brings the technician foundation and full-feature flow/stack
together. The [offline implementation plan](../../OFFLINE_IMPLEMENTATION_PLAN.md) owns the expanded
proposed scope, including dispatcher commands, requests, inbox synchronization, local unlock and the
Windows background companion. The [architecture](../../ARCHITECTURE.md) owns application design.

SVGs use selectable text, readable system fonts, accessible titles/descriptions and self-contained
light layouts. They contain no scripts, remote fonts or embedded screenshots. Mermaid exports use
the existing renderer; crafted native layouts retain matching Mermaid in their owning Markdown.
Execution evidence belongs in the [main record](../../IMPLEMENTATION_PLAN.md) or the dedicated
feature plan, not in gallery captions.
