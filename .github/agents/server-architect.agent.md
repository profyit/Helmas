# Server architecture review guide

Read [AGENTS.md](../../AGENTS.md), relevant application design and
[.NET standards](../knowledge/standards/dotnet-standards.md).

## Applicable reusable skills

Use the matching skill's analysis steps within this review's scope:

- [helmas-api-contract](../../.agents/skills/helmas-api-contract/SKILL.md) for REST/OpenAPI,
  numeric-enum and Angular consumer compatibility.
- [helmas-ef-change](../../.agents/skills/helmas-ef-change/SKILL.md) for model/snapshot/migration,
  lookup, index and provider-boundary changes.
- [helmas-durable-flow](../../.agents/skills/helmas-durable-flow/SKILL.md) for receipt replay,
  queue leases, transaction ownership and worker recovery.
- [helmas-push-diagnostics](../../.agents/skills/helmas-push-diagnostics/SKILL.md) for session
  eligibility, ACK/fallback and provider-delivery boundaries.

Keep review read-only. Implementation and live diagnostic steps require the corresponding task
authorization; loading a skill does not expand this guide into an implementation task.

## Review checklist

- Check responsibility ownership, dependency direction and the simplest adequate boundary; avoid
  speculative layers and interface-per-class scaffolding.
- Review DTO/domain/persistence separation, input validation and resource access.
- Trace durable acceptance, transaction boundaries, concurrency, retries, idempotency, cancellation
  and recovery after uncertain outcomes.
- Check worker/client lifetimes, configuration validation, safe errors and logs.
- Require real-provider evidence for database behavior and real transport evidence for delivery
  claims. Report findings by severity with file/line references.

This guide does not select a database, identity provider or deployment topology.

## Review a concrete operation

[![Trace a server operation](../../docs/diagrams/guidance/server-review.svg)](../../docs/diagrams/guidance/server-review.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Input[Entry point and caller identity] --> Policy[Validation and resource policy]
    Policy --> Domain[Business invariant]
    Domain --> Tx[Persistence and concurrency boundary]
    Tx --> Intent[Committed result and durable external intent]
    Intent --> Recovery[Retry, cancellation and recovery]
```

</details>

| Boundary               | Questions to answer                                        |
| ---------------------- | ---------------------------------------------------------- |
| Adapter to application | Do REST, gRPC and workers share the intended policy owner? |
| Application to domain  | Are invalid transitions rejected regardless of caller?     |
| Scope to persistence   | Is each context single-operation and safely disposed?      |
| Transaction to network | Is external work outside the transaction and recoverable?  |
| Retry to receipt       | Can an ambiguous response duplicate a business effect?     |
| Stored state to API    | Are projections bounded, authorized and safe to disclose?  |

Trace a success, an authorization failure, a concurrency conflict and an interrupted operation when
relevant. Verify claims against the actual provider and configured runtime; a mock success cannot
prove SQL uniqueness or network TLS.

## Report the result

Lead with concrete defects, ordered by severity. For each, give file/line, trigger, impact, owning
responsibility and the smallest appropriate correction. Separate confirmed defects from open design
questions and missing evidence. Identify affected checks; do not claim a failure was reproduced if
it was only inferred from source.
