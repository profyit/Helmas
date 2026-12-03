# Angular development and data flows

Styled SVGs for [client/README.md](../../../client/README.md). The linked documents own the editable
Mermaid source, behavior descriptions and evidence limitations. Each image contains a title, reading
guide and accessible description. Open the SVG for a full-size view.

See the [diagram library](../README.md) for other groups. Exports use Mermaid CLI 12.2.0 and the
same self-contained SVG framing as the architecture diagrams. These illustrations add no runtime
implementation or new acceptance evidence.

| Diagram                                                           | Reading guide                                                                                                                                                                                                                 |
| ----------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Angular feature data flow](feature-flow.svg)                     | The server authorizes reads and mutations. Features expose readonly signals, cancel obsolete reads, preserve uncertain operation IDs and reconcile live invalidations with current authorized snapshots.                      |
| [Server pages and local grid filters](grid-filter-boundaries.svg) | The server supplies one authorized page and a full matching-set total. Local column filtering and sorting affect only loaded rows. Summary cards follow the server query, not local column filters.                                |
| [Production client and worker updates](production-worker.svg)     | Use the development server for editing and the production stack for worker acceptance. A ready version offers reload; private API and identity responses remain excluded from worker caches.                                  |
