# Setup, intake and operational demos

Styled SVGs for [README.md](../../../README.md). The linked documents own the editable Mermaid
source, behavior descriptions and evidence limitations. Each image contains a title, reading guide
and accessible description. Open the SVG for a full-size view.

See the [diagram library](../README.md) for other groups. Exports use Mermaid CLI 12.2.0 and the
same self-contained SVG framing as the architecture diagrams. These illustrations add no runtime
implementation or new acceptance evidence.

| Diagram                                                 | Reading guide                                                                                                                                                                                                      |
| ------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| [Start the local stack](start-stack.svg)                | Retain existing secrets, certificates and volumes on an upgrade. Validate configuration, start services and inspect readiness before attempting account sign-in or business acceptance.                            |
| [Source intake and durable delivery](source-intake.svg) | HTTP 202 confirms SQLite acceptance only. Backend delivery may be delayed or retried. The authorized workspace reads committed SQL business data after live notification or reconciliation.                        |
| [Push enablement and receipt](push-presence.svg)        | A live inbox ACK suppresses fallback. Browser and OS control presentation; a provider receipt does not prove a toast. Clicks open the authenticated inbox, then authorized event navigation.                       |
| [Reproducible workflow demo](workflow-demo.svg)         | Use stable public fixtures and process-supplied credentials. Keep SQL outage tests sequential. The supported push demo closes application tabs while the browser remains running; full browser exit is unverified. |
