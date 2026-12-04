# System boundaries

Components, deployment and trust boundaries.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

Application behavior is owned by [architecture](../../../ARCHITECTURE.md), operations by the
[root guide](../../../APPLICATION_SETUP.md), database definitions by the [database guide](../../../docs/DATABASE.md),
and engineering rules by [AGENTS.md](../../../AGENTS.md). Follow the SVG source footer to its owner.

| Diagram                                                  | Reading guide                                                                                                                                                                             |
| -------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Backend responsibilities](backend-responsibilities.svg) | REST and gRPC share ingestion policy. Workflow handlers apply lifecycle rules, queries project authorized data, and background workers recover committed delivery intent from SQL Server. |
| [Network topology and trust](network-topology.svg)       | Browser calls go directly to Backend. The Agent uses the trusted internal Backend address. SQL connections are encrypted; local SQLite persists independently of Backend availability.    |
| [System context](system-context.svg)                     | Read from source to Agent to Backend. SQLite protects intake; SQL Server owns business truth. Angular uses authenticated APIs and SignalR, with a separate Web Push delivery path.        |
