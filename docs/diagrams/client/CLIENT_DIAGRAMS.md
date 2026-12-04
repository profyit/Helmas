# Client experience and data flows

Feature state, paging, dialogs, drafts, reconciliation and app-shell updates.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

Application behavior is owned by [architecture](../../../ARCHITECTURE.md), operations by the
[root guide](../../../APPLICATION_SETUP.md), database definitions by the [database guide](../../../docs/DATABASE.md),
and engineering rules by [AGENTS.md](../../../AGENTS.md). Follow the SVG source footer to its owner.

| Diagram                                                           | Reading guide                                                                                                                                                                                                       |
| ----------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [App-shell updates and caching](app-shell-updates.svg)            | A ready build prompts the user to reload. App-shell assets may be cached, but private APIs, identity and token responses are excluded. An offline app shell does not provide offline business synchronization.      |
| [Pending comment drafts](comment-draft-race.svg)                  | A successful comment submission clears only an unchanged submitted draft.                                                                                                                                           |
| [Reviewed command targets](dialog-version-race.svg)               | Assignment, reassignment, Close and Cancel retain the event identity and version reviewed by the user.                                                                                                              |
| [Angular feature data flow](feature-flow.svg)                     | The server authorizes reads and mutations. Features expose readonly signals, cancel obsolete reads, preserve uncertain operation IDs and reconcile live invalidations with current authorized snapshots.            |
| [Server pages and local grid filters](grid-filter-boundaries.svg) | The server supplies one authorized page and a full matching-set total. Local column filtering and sorting affect only loaded rows. Summary cards follow the server query, not local column filters.                 |
| [Production client and worker updates](production-worker.svg)     | Use the development server for editing and the production stack for worker acceptance. A ready version offers reload; private API and identity responses remain excluded from worker caches.                        |
| [Snapshot reconciliation](snapshot-reconciliation.svg)            | Cancel superseded reads before replacing feature state. SignalR invalidates snapshots rather than providing private entity truth. Reconnect refreshes the current view; logout and access loss clear private state. |
