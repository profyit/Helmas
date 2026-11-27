# Clean-code standards

## Engineering principles

- **KISS:** choose the simplest adequate implementation. Add abstraction or
  indirection only for a concrete responsibility or dependency boundary.
- **YAGNI:** implement authorized requirements. Avoid speculative features,
  extension points, infrastructure and configuration.
- **DRY:** give each policy and piece of knowledge one owner. Search for existing
  implementations before adding another; extract shared meaning rather than
  mechanically merging superficially similar code.
- **SOLID:** keep cohesive responsibilities, preserve substitutability, expose
  narrow interfaces and invert external dependencies when useful. These
  principles do not require an interface per class or extra project layers.
- Organize related behavior together. Keep dependency direction explicit and
  acyclic; communicate across features through deliberate contracts rather than
  importing their private implementation details.
- Review large functions/classes for branching, duplicated policy, independently
  changing responsibilities and lifetime coupling. Size is a review signal, not
  a mandatory limit; do not fragment cohesive code to satisfy line counts.
- Reject god classes/functions: owners that combine unrelated responsibilities,
  centralize excessive mutable state or orchestrate independent workflows beyond
  their purpose. Require cohesive responsibilities before approval; do not hide
  the problem by splitting methods mechanically or adding speculative layers.

## No hardcoded deployment values or magic numbers

Classify literals by meaning:

| Kind | Appropriate owner |
|---|---|
| Environment URLs, origins, paths, credentials and operator-tunable limits/timeouts | Validated typed configuration; secrets supplied securely |
| Stable internal identifier, repeated budget or non-obvious invariant | Descriptive named constant at the narrowest owning boundary |
| Finite business classification | Explicit domain type/enum, boundary validation and appropriate persistence constraints |
| Wire token, route, JSON name, contextual display text or ordinary arithmetic | Its contract/UI/algorithm owner; centralize only when meaning is shared |

Do not hardcode environment-specific settings or hide missing required
configuration behind fallback literals. Document intentional safe defaults.
Do not turn every ordinary string or number into a global constant. Shared
policies such as retry limits and protocol constraints have one named owner.

Prefer generated contracts across language boundaries. Where duplication is
unavoidable, document both owners and verify parity. Preserve published wire
representations through explicit adapters and reject unknown values. Use typed
exceptions/provider codes for error classification instead of message matching.

## Errors and verification

- Validate untrusted input at boundaries; enforce business invariants in their
  owning model/service. UI checks never replace server validation/authorization.
- Handle errors explicitly. Never swallow a failure or return success after a
  failed operation. Log at the responsible boundary without repeating the same
  exception at every layer; keep public errors safe and consistent.
- Define cancellation, concurrency, retry and idempotency behavior for durable
  operations. Keep network side effects outside database transactions.
- Treat generated code as unverified. Review it and prove its behavior using the
  same checks as handwritten code; do not duplicate generated contracts manually.
- Test observable behavior, important failure paths and invariants. Use actual
  providers where query, migration, transaction or concurrency behavior matters.
  Keep checks deterministic and proportional to the change's risk.
