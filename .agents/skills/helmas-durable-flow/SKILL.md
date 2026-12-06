---
name: helmas-durable-flow
description: Trace and change Helmas durable intake, queue forwarding, workflow command replay or outbox recovery. Use for duplicate effects, lost responses, leases, retries, rowversion conflicts and transaction-boundary defects; not general code review.
---

# Helmas durable flow

Read [AGENTS.md](../../../AGENTS.md), search
[error memory](../../../.github/memory/errors.md) by the failure mechanism, and load the transaction,
retry and concurrency sections of [.NET standards](../../../.github/knowledge/standards/dotnet-standards.md).
Use [architecture](../../../docs/ARCHITECTURE.md) for the intended acknowledgement/ownership boundary.

## Choose the path being investigated

- Source intake/forwarding: trace Agent `EventAdmission`, receipt/payload persistence,
  `QueueDeliveryStore`, `QueueForwardingWorker` and the selected REST/gRPC transport into Backend
  ingestion. Local acceptance, Backend persistence and external presentation are different outcomes.
- Human workflow: trace `WorkflowEndpoints` through `EventCommandService`, the focused workflow,
  `CommandIdentifiers`, actor-scoped receipts and notification intent. Angular calls Backend for
  this path; do not route technician commands through the ingestion Agent.
- Background delivery: trace the responsible outbox/push store and worker through lease, external
  I/O, fenced completion and next polling iteration. Do not expand a focused defect into all paths.

Locate these owners from the current tree rather than assuming symbols are unchanged. In review
mode keep code read-only; an implementation request authorizes the relevant correction and tests.

## Establish the invariant before changing code

Write the concrete sequence: actor, stable identity, content/version, durable commit, concurrent
change and observed/uncertain result. Identify what survives retry or process loss and which owner
may retry. Distinguish identical replay, changed-input conflict and genuinely new work.

Check the whole transaction unit under the provider execution strategy, stable IDs across retries,
tracking/context lifetime and receipt reconciliation after an uncertain commit. Recheck current
authorization before returning private replay results. Inspect rowversion/lease predicates so stale
workers or dialogs cannot overwrite current state. Network I/O should follow the documented durable
intent boundary rather than hold a business transaction open.

At worker storage boundaries, inspect exhausted EF retries as well as provider/update exceptions;
preserve cancellation and let unrelated failures reach their responsible boundary. Avoid nested
retry owners that multiply attempts. Keep finite capacity, retry budgets and dead-letter outcomes
with their existing configuration owner.

## Reproduce and verify the mechanism

Use a deterministic interleaving or lost-response boundary tied to the actual invariant. Select
real SQL tests for locks/rowversions, real isolated SQLite for local durability and DOM/lifecycle
tests for asynchronous UI decisions. An injected exception establishes that boundary, not sustained
external outage recovery. Do not relax a failing invariant to accommodate an implementation bug.

Check single durable effects, stable replay results, conflict behavior and recoverability after
cancellation/restart as relevant to the changed path. Do not stop shared services merely to turn a
scoped regression into a broader outage claim; disruptive tests require an authorized target.

Return the invariant, correction or evidenced finding, tests actually run and remaining failure
boundaries. Keep diagrams current and run/fix history in its existing record.
