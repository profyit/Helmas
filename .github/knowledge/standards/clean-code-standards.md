# Clean-code standards

## Engineering principles

- **KISS:** choose the simplest adequate implementation. Add abstraction or indirection only for a
  concrete responsibility or dependency boundary.
- **YAGNI:** implement authorized requirements. Avoid speculative features, extension points,
  infrastructure and configuration.
- **DRY:** give each policy and piece of knowledge one owner. Search for existing implementations
  before adding another; extract shared meaning rather than mechanically merging superficially
  similar code.
- **SOLID:** keep cohesive responsibilities, preserve substitutability, expose narrow interfaces and
  invert external dependencies when useful. These principles do not require an interface per class
  or extra project layers.
- Organize related behavior together. Keep dependency direction explicit and acyclic; communicate
  across features through deliberate contracts rather than importing their private implementation
  details.
- Review large functions/classes for branching, duplicated policy, independently changing
  responsibilities and lifetime coupling. Size is a review signal, not a mandatory limit; do not
  fragment cohesive code to satisfy line counts.
- Reject god classes/functions: owners that combine unrelated responsibilities, centralize excessive
  mutable state or orchestrate independent workflows beyond their purpose. Require cohesive
  responsibilities before approval; do not hide the problem by splitting methods mechanically or
  adding speculative layers.

## No hardcoded deployment values or magic numbers

Classify literals by meaning:

| Kind                                                                               | Appropriate owner                                                                      |
| ---------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------- |
| Environment URLs, origins, paths, credentials and operator-tunable limits/timeouts | Validated typed configuration; secrets supplied securely                               |
| Stable internal identifier, repeated budget or non-obvious invariant               | Descriptive named constant at the narrowest owning boundary                            |
| Finite business classification                                                     | Explicit domain type/enum, boundary validation and appropriate persistence constraints |
| Wire token, route, JSON name, contextual display text or ordinary arithmetic       | Its contract/UI/algorithm owner; centralize only when meaning is shared                |

Do not hardcode environment-specific settings or hide missing required configuration behind fallback
literals. Document intentional safe defaults. Do not turn every ordinary string or number into a
global constant. Shared policies such as retry limits and protocol constraints have one named owner.

Prefer generated contracts across language boundaries. Where duplication is unavoidable, document
both owners and verify parity. Preserve published wire representations through explicit adapters and
reject unknown values. Use typed exceptions/provider codes for error classification instead of
message matching.

## Errors and verification

- Validate untrusted input at boundaries; enforce business invariants in their owning model/service.
  UI checks never replace server validation/authorization.
- Handle errors explicitly. Never swallow a failure or return success after a failed operation. Log
  at the responsible boundary without repeating the same exception at every layer; keep public
  errors safe and consistent.
- Define cancellation, concurrency, retry and idempotency behavior for durable operations. Keep
  network side effects outside database transactions.
- Treat generated code as unverified. Review it and prove its behavior using the same checks as
  handwritten code; do not duplicate generated contracts manually.
- Test observable behavior, important failure paths and invariants. Use actual providers where
  query, migration, transaction or concurrency behavior matters. Keep checks deterministic and
  proportional to the change's risk.
- Keep the application behavior under test real. Replace external boundaries when useful, then
  assert the application's requests, results, state, persistence or UI; do not assert only values or
  calls produced directly by test setup. Label dependency compatibility probes separately. Coverage
  is execution evidence, not assertion quality or end-to-end acceptance; retain uncovered application
  paths in the denominator and record suite/provider limits alongside reported percentages.

## Choosing a responsibility boundary

Start with the behavior and the reason it changes. A class can coordinate several steps when they
form one cohesive operation; it becomes a god object when unrelated policies, lifetimes or workflows
accumulate under one owner.

| Principle             | Question to ask                                     | Useful correction                                                |
| --------------------- | --------------------------------------------------- | ---------------------------------------------------------------- |
| Single responsibility | Do these members change for the same reason?        | Separate independently changing policy or resource ownership     |
| Open/closed           | Is a real variation forcing repeated edits?         | Introduce one narrow extension boundary where variation exists   |
| Substitution          | Can callers rely on the same behavior and failures? | Preserve the contract instead of surprising callers              |
| Interface segregation | Does a consumer depend on unrelated operations?     | Expose the smallest meaningful capability                        |
| Dependency inversion  | Is policy coupled to an external mechanism?         | Isolate that mechanism where it improves testing or replacement  |
| DRY                   | Are two places deciding the same business rule?     | Give the rule one owner; similar syntax alone is not duplication |
| KISS / YAGNI          | What current requirement needs this layer?          | Remove speculative infrastructure and use native tooling         |

[![Choose a responsibility boundary](../../../docs/diagrams/guidance/responsibility-boundary.svg)](../../../docs/diagrams/guidance/responsibility-boundary.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TD
    Need[Concrete requested behavior] --> Owner{Existing cohesive owner?}
    Owner -->|Yes| Extend[Extend that owner]
    Owner -->|No| Native{Framework already provides the mechanism?}
    Native -->|Yes| Use[Use the supported framework capability]
    Native -->|No| Narrow[Add the narrowest justified boundary]
    Extend --> Check[Check dependencies, failure paths and observable behavior]
    Use --> Check
    Narrow --> Check
```

</details>

### Recognizing meaningful literals

A configurable timeout and a domain priority are different kinds of knowledge. The first belongs to
validated options; the second belongs to a domain type. A route is already owned by its HTTP
contract and ordinary contextual label text can stay with its view. Extract shared meaning rather
than every visible character.

Before extracting a constant, explain its unit, owner and reason to change. Avoid one global
constants file containing unrelated limits, transport tokens and UI text.

### Parameter objects

- When the same group of arguments is computed once and then passed through several methods or call
  sites — an actor with its clock and history id, a request with its derived hash, a loaded
  aggregate with its command — give it a named record and pass that instead. One object owns the
  group, call sites get shorter, and derived values (hashes, identifiers) are computed by their
  owner rather than threaded as extra parameters.
- Keep arguments that genuinely vary at the call site, and keep a cancellation token as the separate
  last parameter. Do not wrap distinct scalars that never travel together, do not smuggle
  infrastructure (a DbContext, an HttpClient) into a value object, and do not bundle parameters of a
  framework-imposed signature: interface implementations, endpoint handlers, dependency-injection
  constructors and test theory data keep their flat shapes.

### Enumerations across boundaries

- Give each finite classification one owner next to its domain or persistence vocabulary. Persist
  and transmit its numeric values across database, API and client boundaries; do not invent a
  parallel string vocabulary by calling `ToString()` in read models, messages or audit rows.
- Keep the only user-visible wording in the consuming view, in a single label mapping. Views render
  that mapping rather than the raw wire value, so wording changes without touching the contract and
  no template prints enum internals.
- When two vocabularies meet, for example a state-machine trigger and the recorded action it
  produces, bridge them with an explicit mapping instead of assuming the values or names line up.
- If the database must render the wording itself, for example in reports or ad-hoc SQL, give the
  classification a seeded type table keyed by the numeric value with a foreign key from the fact
  rows so joins resolve text from data. Application responses still carry only the number; the view
  keeps the single label mapping.

## Change and review workflow

1. Trace the input through validation, authorization, state changes and side effects.
2. Identify the single owner for each policy and the lifetime of each resource.
3. Make the smallest cohesive change; keep dependencies explicit and acyclic.
4. Exercise relevant success, conflict and failure behavior with proportionate checks.
5. Review the diff for hidden duplication, new configuration and accidental scope.

A refactor should improve comprehensibility without changing business semantics. If behavior changes
intentionally, describe the new contract and verify that change rather than presenting it as a
purely mechanical cleanup.
