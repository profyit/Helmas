# Notifications and push

Enrollment, session bindings, live ACK, fallback and notification clicks.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

Application behavior is owned by [architecture](../../../ARCHITECTURE.md), operations by the
[root guide](../../../APPLICATION_SETUP.md), database definitions by the [database guide](../../../docs/DATABASE.md),
and engineering rules by [AGENTS.md](../../../AGENTS.md). Follow the SVG source footer to its owner.

| Diagram                                                      | Reading guide                                                                                                                                                                                                                                     |
| ------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Live delivery and push fallback](notification-fallback.svg) | The ACK deadline commits before live send. Without an ACK, unique per-subscription work is created. Push sends occur outside SQL transactions; provider acceptance does not prove OS display or human reading.                                    |
| [Push binding coordination](push-enrollment-race.svg)        | Enrollment and revocation coordinate through serializable SQL transactions.                                                                                                                                                                       |
| [Push enablement and receipt](push-presence.svg)             | A live inbox ACK suppresses fallback. Browser and OS control presentation; a provider receipt does not prove a toast. Clicks open the related event after sign-in and a current authorization check.                                              |
| [Push subscription lifecycle](push-subscription.svg)         | Enrollment requires an explicit gesture. Logout revokes the current binding; other valid sessions may remain. Explicit disable removes owned bindings and allowed native subscription data. An inbox remains available when permission is denied. |
