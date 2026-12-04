# Setup and operational demos

Stack startup and reproducible role workflows.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

Application behavior is owned by [architecture](../../../ARCHITECTURE.md), operations by the
[root guide](../../../APPLICATION_SETUP.md), database definitions by the [database guide](../../../docs/DATABASE.md),
and engineering rules by [AGENTS.md](../../../AGENTS.md). Follow the SVG source footer to its owner.

| Diagram                                         | Reading guide                                                                                                                                                                                                      |
| ----------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| [Start the local stack](start-stack.svg)        | Retain existing secrets, certificates and volumes on an upgrade. Validate configuration, start services and inspect readiness before attempting account sign-in or business acceptance.                            |
| [Reproducible workflow demo](workflow-demo.svg) | Use stable public fixtures and process-supplied credentials. Keep SQL outage tests sequential. The supported push demo closes application tabs while the browser remains running; full browser exit is unverified. |
