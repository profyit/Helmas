# Diagram library

This library contains 88 standalone SVG illustrations grouped by application functionality.
Open a group for its reading guides and full-size illustrations. The owning Markdown retains editable
Mermaid for flows and relationships; database field cards use native SVG.
Update a diagram and its owner together.

For a first visit, use the root [repository map](../../REPOSITORY_MAP.svg) to find code,
documentation, the Windows POC and important configuration files. This native SVG navigation map
sits outside the 88 application/guidance illustrations below.

| Functionality                                                     | SVGs | Coverage                                                                      |
| ----------------------------------------------------------------- | ---: | ----------------------------------------------------------------------------- |
| [System boundaries](system/SYSTEM_DIAGRAMS.md)                    |    3 | Components, deployment and trust boundaries.                                  |
| [Source ingestion and delivery](ingestion/INGESTION_DIAGRAMS.md)  |    5 | Agent admission, canonical identity and durable forwarding.                   |
| [Event workflows](events/EVENT_WORKFLOW_DIAGRAMS.md)              |    3 | Lifecycle transitions, command replay and assignment-request decisions.       |
| [Authentication](authentication/AUTHENTICATION_DIAGRAMS.md)       |    1 | Human sign-in, token exchange and server authorization.                       |
| [Notifications and push](notifications/NOTIFICATION_DIAGRAMS.md)  |    4 | Enrollment, session bindings, live ACK, fallback and notification clicks.     |
| [Client experience and data flows](client/CLIENT_DIAGRAMS.md)     |    7 | Feature state, paging, dialogs, drafts, reconciliation and app-shell updates. |
| [Database tables and persistence](database/DATABASE_DIAGRAMS.md)  |   49 | Table dictionaries, relationships, ownership and transaction boundaries.      |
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

Titles and reading guides explain the boundary being illustrated. Current runtime and engineering procedures remain distinct from historical execution records.
Unimplemented designs and their illustrations are kept outside this tracked library.

The [architecture](../ARCHITECTURE.md) owns current application design.

SVGs use selectable text, readable system fonts, accessible titles/descriptions and self-contained
light layouts. They contain no scripts, remote fonts or embedded screenshots. Mermaid exports use
the existing renderer; crafted native layouts retain matching Mermaid in their owning Markdown.
Execution evidence belongs in [quality review](../QUALITY_REVIEW.md) and the changelog, not in
gallery captions.

## Submission proposals

Conceptual Agent alternatives and the offline bonus have a separate
[proposal owner and diagram set](../proposed-and-future-work/PROPOSED_AND_FUTURE_WORK.md).
They are explicitly labelled and excluded from the 88 current-runtime/guidance illustrations above.
