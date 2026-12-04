# Offline application

Planned browser storage/replay, full-feature flow and technical stack.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

All offline diagrams describe future designs, not implemented runtime behavior. The
[full implementation plan](../../../OFFLINE_IMPLEMENTATION_PLAN.md) owns the expanded target;
[architecture](../../../ARCHITECTURE.md#offline-technician-synchronization--future-design) owns the
original technician foundation.

| Diagram                                                                   | Reading guide                                                                                                                                                                                                                                                                                                                             |
| ------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Offline command and recovery flow](offline-command-replay.svg)           | Follow local intent, reauthentication, authorized refresh, frozen-request dispatch and SQL receipt/commit. Distinguish accepted work from lost responses, conflicts and confirmed access loss. Browser durability is proposed; server replay protection exists.                                                                           |
| [Offline technical stack and package owners](offline-technical-stack.svg) | Pinned Angular/RxJS/OIDC/generated SDK owners connect to existing Carter/domain/EF Core/SQL layers. Dashed panels identify proposed native IndexedDB and synchronization work; the Agent remains ingestion-only.                                                                                                                          |
| [Offline technician synchronization](offline-technician-design.svg)       | Proposed assigned-event detail, downloaded history/comments and versioned reference data stay separate from pending actions. Same-user authentication precedes ordered replay; uncertain requests keep their original identity/version. Conflicts require review and access loss purges private event data. This flow is not implemented. |
| [Full offline application flow](offline-application-flow.svg)             | Authorized download, durable intent, browser/companion runners and authoritative replay outcomes.                                                                                                                                                                                                                                         |
| [Offline application technical stack](offline-application-stack.svg)      | Existing Angular/.NET owners versus proposed IndexedDB, vault, checkpoint and Windows companion components.                                                                                                                                                                                                                               |
