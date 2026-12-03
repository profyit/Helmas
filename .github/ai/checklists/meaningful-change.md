# Meaningful-change checklist

Use this guide before reporting a substantive change as complete. Read the relevant
[entry guidance](../../../AGENTS.md) and stack standards first. The checklist is a review procedure;
actual outcomes belong to the plan or change record.

## Completion checks

- Confirm scope and preserve user changes. Read the relevant standards and applicable error-memory
  lessons.
- Review responsibilities, dependency direction, duplicated knowledge and literal/configuration
  ownership against clean-code standards.
- Check affected contracts, validation, authorization, secrets and public errors.
- Review cancellation, concurrency, retry, idempotency, transaction and recovery semantics where the
  change affects durable work.
- Run the smallest sufficient checks. Use real providers/live paths when those behaviors are part of
  the acceptance claim; do not weaken tests to hide bugs.
- Review the diff and changed documentation links. Update canonical guidance when behavior changes
  and the monthly changelog for substantive changes.
- Record only confirmed significant reusable causes in error memory.
- Report actual verification and limitations, keeping planned/implemented/verified status distinct.
  Commit or stage only when authorized.

## Select proportionate evidence

| Change touches         | Check that matters                                                      |
| ---------------------- | ----------------------------------------------------------------------- |
| Guide, command or link | Owning configuration, paths/anchors, formatting and diagram consistency |
| Pure business rule     | Positive/negative invariants and relevant transition boundaries         |
| Data model/query       | Actual provider behavior, migration and constraints                     |
| Async delivery/retry   | Duplicate, timeout, interrupted work and stale completion               |
| UI/form                | Actual DOM interaction, errors, cancellation and focus                  |
| Deployment/worker      | Production routes, TLS, headers and worker lifecycle                    |
| External delivery      | Provider boundary, with OS/human observation distinguished              |

Run affected required checks once. Broaden testing when changes, failures or unresolved risks
justify it; do not repeat unrelated suites merely to produce more output. Unexpected failures
require investigation, not weaker assertions or suppressions.

[![Meaningful change completion](../../../docs/diagrams/guidance/completion-review.svg)](../../../docs/diagrams/guidance/completion-review.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Scope[Confirm requested outcome and changed owners] --> Check[Run relevant checks]
    Check --> Review[Review behavior, diff and docs]
    Review --> Limits[Record outcomes and material limitations]
    Limits --> Report[Report completed work within authorization]
```

</details>

## Completion report

State what changed and why, what checks actually ran, and what remains uncertain. Distinguish
implementation from verified behavior and optional follow-ups from required unfinished work. Do not
claim provider/OS delivery from a build or mock. Commit, stage, publish and deploy only within the
user's authorization.
