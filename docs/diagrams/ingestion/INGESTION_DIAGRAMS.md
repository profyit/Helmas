# Source ingestion and delivery

Agent alternatives, admission, canonical identity and durable forwarding.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

Application behavior is owned by [architecture](../../../ARCHITECTURE.md), operations by the
[root guide](../../../APPLICATION_SETUP.md), database definitions by the [database guide](../../../docs/DATABASE.md),
and engineering rules by [AGENTS.md](../../../AGENTS.md). Follow the SVG source footer to its owner.

| Diagram                                                      | Reading guide                                                                                                                                                                                                  |
| ------------------------------------------------------------ | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [Agent C / Broker and consumers](agent-broker-consumers.svg) | Source acceptance follows durable broker confirmation. Consumers ACK only after Backend commit. Broker operations, capacity, poison-message policy and duplicate handling still need an explicit design.       |
| [Agent A / Store and forward](agent-store-and-forward.svg)   | Source acceptance follows Agent DB commit. The worker retries the same identity until a durable Backend receipt or terminal delivery outcome. Storage loss and finite capacity remain explicit limits.         |
| [Agent B / Synchronous relay](agent-synchronous-relay.svg)   | There is no Agent backlog. The source must retain every report and retry uncertain outcomes. Backend or SQL downtime prevents successful acceptance, which is why this option was rejected.                    |
| [Durable admission](durable-admission.svg)                   | Forwarding runs after local acceptance. The Backend commits the event, audit, inbox and outbox before its receipt lets the Agent mark the item delivered. The two commits are separate boundaries.             |
| [Canonical identity and ingestion](ingestion-identity.svg)   | A matching identity and fingerprint returns the original receipt. Changed content under an existing identity is rejected. A new report commits its business state and notification intent atomically.          |
| [Queue recovery and delivery](queue-recovery.svg)            | Transient failures return work to Pending; an expired lease permits recovery. Permanent or exhausted failures remain DeadLetter until authorized replay. Delivered payload cleanup preserves receipt identity. |
| [Source intake and durable delivery](source-intake.svg)      | HTTP 202 confirms Agent DB acceptance only. Backend delivery may be delayed or retried. The authorized workspace reads committed SQL business data after live notification or reconciliation.                  |
