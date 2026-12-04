# Event workflows

Lifecycle transitions, command replay and assignment-request decisions.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

Application behavior is owned by [architecture](../../../ARCHITECTURE.md), operations by the
[root guide](../../../APPLICATION_SETUP.md), database definitions by the [database guide](../../../docs/DATABASE.md),
and engineering rules by [AGENTS.md](../../../AGENTS.md). Follow the SVG source footer to its owner.

| Diagram                                             | Reading guide                                                                                                                                                                                                    |
| --------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Assignment requests](assignment-requests.svg)      | Approval assigns the event and resolves competing pending requests in one transaction. Audit, command receipt, inbox and outbox commit with the decision; stale concurrent decisions cannot both win.            |
| [Event lifecycle](event-lifecycle.svg)              | Assignment precedes work. Start, Wait and Resume follow the defined graph; Close is available from InProgress. Closed and Cancelled are terminal. Server authorization also restricts who may fire each trigger. |
| [Workflow command and replay](workflow-command.svg) | Authorization and actor-scoped receipts are checked before mutation. New actions commit business state, audit and notification work together; the UI then refreshes current authorized snapshots.                |
