# Background jobs

Hosted storage polling, failure classification and recovery.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

Application behavior is owned by [architecture](../../../ARCHITECTURE.md), operations by the
[root guide](../../../APPLICATION_SETUP.md), database definitions by the [database guide](../../../docs/DATABASE.md),
and engineering rules by [AGENTS.md](../../../AGENTS.md). Follow the SVG source footer to its owner.

| Diagram                                             | Reading guide                                                                                      |
| --------------------------------------------------- | -------------------------------------------------------------------------------------------------- |
| [Hosted storage recovery](sql-retry-exhaustion.svg) | Outbox, push delivery and presence retain their polling boundaries during classified SQL failures. |
