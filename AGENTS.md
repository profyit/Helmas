# Agent entry point

Quick visual tour: [repository map](REPOSITORY_MAP.svg).

Start with the [documentation index](docs/DOCUMENTATION_INDEX.md). Read the
[repository rules](docs/REPOSITORY_GUIDANCE.md), search [error memory](.github/memory/errors.md),
and load the relevant owners below before planning or editing. These reminders summarize existing
rules; the linked standards and application architecture retain ownership.

## Always

- Preserve user changes and authorized scope. Review requests authorize review, not implementation.
  Do not commit, publish or deploy without authorization.
- Reuse the existing owner; keep dependencies explicit and acyclic. Apply SOLID, DRY, KISS and
  YAGNI without speculative layers. Own shared limits once; use validated options for deployment values.
- Prefer installed framework tools, generators and standard configuration. Check pinned versions
  and official APIs before adding custom infrastructure or dependencies.
- Fix root causes. Never weaken tests, analyzers, types, validation or TLS to make checks pass.
  Keep credentials/private payloads out of code, logs and examples; never reset data to hide failure.

## Critical rules by area

| Area                | Required practice                                                                                                                                                                                                                                  | Canonical guidance                                                                                                                    |
| ------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------- |
| Backend and Agent   | Keep host/feature ownership explicit. Validate untrusted DTOs and authorization at the boundary; keep persistence entities separate from wire contracts.                                                                                           | [.NET](.github/knowledge/standards/dotnet-standards.md), [architecture](docs/ARCHITECTURE.md)                                         |
| Async and lifetimes | Propagate cancellation; avoid blocking async calls and unowned tasks. Scope DbContext per operation, never use it concurrently, and dispose/await owned work.                                                                                      | [.NET lifetimes](.github/knowledge/standards/dotnet-standards.md#lifetimes-concurrency-and-persistence)                               |
| Contracts and enums | Keep finite classifications numeric end to end; wording belongs in client label mappings. Regenerate OpenAPI/Angular clients with pinned tooling; never hand-edit generated output or duplicate contracts.                                         | [Contract skill](.agents/skills/helmas-api-contract/SKILL.md), [clean code](.github/knowledge/standards/clean-code-standards.md)      |
| Persistence         | Keep transactions short and external I/O outside them. Scaffold migrations with pinned EF tools, preserve data/history and check model drift for each context/provider. SQL is the normal deployment; SQLite is the standalone POC.                | [Database](docs/DATABASE.md), [EF skill](.agents/skills/helmas-ef-change/SKILL.md)                                                    |
| Durable delivery    | Preserve operation identity, idempotency, lease ownership and replay results. Acknowledge only after durable acceptance; leave interrupted work recoverable.                                                                                       | [Durable-flow skill](.agents/skills/helmas-durable-flow/SKILL.md)                                                                     |
| Angular             | One named folder per component with external TS/HTML/SCSS. Use strict types, shared import aliases and typed Signal Forms; cancel stale reads and clean up subscriptions/resources.                                                                | [Angular standards](.github/knowledge/standards/angular-standards.md), [client guide](client/ANGULAR_DEVELOPMENT.md)                  |
| Security and push   | Preserve human/machine and role/session boundaries, trusted TLS and safe ProblemDetails/log correlation. Check permission, enrollment, ACK fallback and click routing before claiming delivery.                                                    | [Security](docs/ARCHITECTURE.md#7-identity-and-security), [push skill](.agents/skills/helmas-push-diagnostics/SKILL.md)               |
| Testing             | Assert real application outcomes and failure paths. Use actual database providers for persistence/concurrency; mocks and coverage do not establish external or OS delivery. Investigate unexpected failures.                                       | [Testing](tests/TESTING_GUIDE.md), [QA plan](docs/QA_TEST_PLAN.md)                                                                    |
| Documentation       | Update the canonical guide, Mermaid/SVG, incoming links and index together. Keep current behavior, labelled submission proposals and dated evidence separate; follow documentation ownership. Record substantive changes in the monthly changelog. | [Documentation ownership](.github/knowledge/documentation-management.md), [docs-sync skill](.agents/skills/helmas-docs-sync/SKILL.md) |

## Before finishing

Run the affected native checks and report commands, outcomes and limits. Follow the
[completion checklist](.github/ai/checklists/meaningful-change.md): .NET changes use the documented
Release build, format check and relevant suites; Angular changes use the
[client verification commands](client/ANGULAR_DEVELOPMENT.md#verification).

[Review profiles](docs/REPOSITORY_GUIDANCE.md#focused-review-guides) and
[skills](docs/REPOSITORY_GUIDANCE.md#reusable-project-skills) supply focused workflows; loading one
does not launch agents or expand authorization. Detailed implementation plans belong in ignored `plans/`; never require them in a fresh clone.
Curated [assignment proposals](docs/proposed-and-future-work/PROPOSED_AND_FUTURE_WORK.md) remain tracked and explicitly labelled. Durable evidence belongs in
[quality review](docs/QUALITY_REVIEW.md) and the changelog.
