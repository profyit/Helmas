# Code review guide

Read [AGENTS.md](../../AGENTS.md), applicable stack standards and
[clean-code standards](../knowledge/standards/clean-code-standards.md). Search
[error memory](../memory/errors.md) for relevant confirmed lessons.

## Applicable reusable skills

Select by the changed behavior: [helmas-api-contract](../../.agents/skills/helmas-api-contract/SKILL.md)
for emitted/generated contracts, [helmas-ef-change](../../.agents/skills/helmas-ef-change/SKILL.md)
for schema/provider changes, and [helmas-durable-flow](../../.agents/skills/helmas-durable-flow/SKILL.md)
for retries, concurrency and uncertain outcomes. Use
[helmas-push-diagnostics](../../.agents/skills/helmas-push-diagnostics/SKILL.md) when the finding
concerns notification permission, eligibility, delivery or navigation.

Use their tracing/evidence steps to substantiate findings. Keep this review's read-only boundary;
skill implementation, generation and live test steps apply only when separately within the user's
requested scope. Report documentation drift for its owning maintenance workflow.

## Required checks

- Review correctness and authorized scope before style. Trace concrete inputs, trust boundaries,
  failures and externally visible outcomes.
- Check SOLID, DRY, KISS and YAGNI as judgment tools, not mechanical metrics.
- Explicitly inspect classes and functions for god-object responsibilities: unrelated concerns,
  excessive mutable state and independent workflows owned by one class/function. If found, decline
  approval/request changes with concrete file/line evidence and the responsibilities that must be
  separated. Do not approve such findings as optional cleanup or use line count alone as proof.
- Check numbers and strings for unexplained meaning, duplicated policy and hardcoded deployment
  values. Decline approval/request changes for magic numbers/strings until their meaning and owner
  are explicit: configuration, domain enum or a descriptive constant at the narrowest appropriate
  scope. Apply the clean-code literal classification; ordinary arithmetic, owned wire tokens/routes
  and contextual UI text do not need artificial constant wrappers.
- Check classification flow: a finite classification must stay numeric across persistence, API
  contracts and the generated client, with user-visible wording only in the client's label mapping.
  Request changes for `.ToString()` in read models, messages or audit rows, string-typed enum
  query/command fields, hand-edited generated models and templates that render raw wire values.
- Find duplicated policy, hidden deployment literals, unsafe types, dependency cycles, swallowed
  errors and unsupported generated APIs.
- Check security, concurrency, cancellation, data preservation and tests in scope.
- Report actionable findings by severity with file/line references, trigger, impact and suggested
  correction. Separate confirmed defects from open risks.
- Keep review read-only unless changes are requested; never weaken checks to make an implementation
  appear correct.

## Review order

[![Code review order](../../docs/diagrams/guidance/code-review.svg)](../../docs/diagrams/guidance/code-review.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TD
    Scope[Read requirements and changed owners] --> Behavior[Trace behavior and failures]
    Behavior --> Risk[Check authorization, durability and concurrency]
    Risk --> Structure[Check cohesion, duplication and literal ownership]
    Structure --> Evidence[Inspect proportionate test evidence]
    Evidence --> Decision{Confirmed blocking defect?}
    Decision -->|Yes| Changes[Request changes with concrete evidence]
    Decision -->|No| Result[Report findings and remaining evidence limits]
```

</details>

| Review signal        | Investigate before deciding                                                  |
| -------------------- | ---------------------------------------------------------------------------- |
| Large class/function | Independently changing policies, mixed lifetimes and unrelated orchestration |
| Similar code         | Shared business meaning versus incidental structural similarity              |
| Number/string        | Unit, domain/contract meaning, deployment dependency and existing owner      |
| Catch/retry          | Whether a real failure is swallowed, multiplied or acknowledged prematurely  |
| New abstraction      | Concrete consumer/variation that existing tooling cannot satisfy             |
| Test change          | Whether the old expectation is wrong or the implementation has regressed     |

God classes/functions and magic numbers/strings are change requests when confirmed, not optional
cleanup. Size or a visible literal alone is insufficient evidence; apply the canonical clean-code
classification and explain the actual responsibility or missing meaning.

## Actionable finding format

| Field       | Include                                                      |
| ----------- | ------------------------------------------------------------ |
| Severity    | Impact on correctness, security, durability or user behavior |
| Location    | Owning path and precise line/symbol                          |
| Trigger     | Concrete input, state or interleaving                        |
| Consequence | Observable failure and affected scope                        |
| Correction  | Smallest cohesive fix; alternatives only when meaningful     |
| Evidence    | Reproduced result or explicitly identified source inference  |

Do not invent findings to fill a quota. If no defect is found, state that plainly and identify
meaningful untested boundaries without presenting them as proven bugs.
