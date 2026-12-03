# Repository agent entry point

Read this file first, then load only the focused guidance needed for the task. This structure adapts
AutoAgent's entry point, standards, documentation ownership, error memory and review guides. Its
project-specific implementation rules and incident history do not apply here.

## How to use this guidance

[![Repository work and review workflow](docs/diagrams/guidance/repository-workflow.svg)](docs/diagrams/guidance/repository-workflow.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Task[Understand the requested task] --> Memory[Search relevant error memory]
    Memory --> Owner[Find source and documentation owners]
    Owner --> Rules[Load only relevant stack and review guidance]
    Rules --> Work[Review or implement within authorization]
    Work --> Verify[Run proportionate checks and update owning docs]
```

</details>

| Task                           | Read next                                             |
| ------------------------------ | ----------------------------------------------------- |
| Server behavior                | .NET standards and server review guide                |
| Angular behavior               | Angular standards and client review guide             |
| Cross-cutting refactor         | Clean-code standards and code review guide            |
| Documentation                  | Documentation management and maintenance review guide |
| Repository standards audit     | Standards Reviewer agent and code review guide        |
| Application QA planning        | QA Planner and application QA test plan               |
| Playwright application testing | Playwright QA Tester and application QA test plan     |
| Completion                     | Meaningful-change checklist                           |

Use the linked ownership index below to open these files. Bridges in `.codex/` and Copilot
instructions only point here; they do not create additional policy.

## Working rules

- Read before editing. Preserve user changes and keep work within the requested scope. Review
  requests authorize review; implementation requests authorize the relevant changes without repeated
  confirmation for routine reversible steps.
- Separate original requirements, approved extensions, proposed decisions, implemented behavior and
  verified acceptance. Plans are not runtime evidence.
- Keep guides, architecture and their Mermaid/SVG diagrams about current behavior, instructions and
  clearly labelled future designs. Put fix/review history and run results in the existing records,
  changelog and admitted error-memory lessons; follow documentation management for ownership.
- Search [error memory](.github/memory/errors.md) before planning, reviewing or developing. Verify
  that dated lessons apply to current source and dependencies.
- Follow [clean-code standards](.github/knowledge/standards/clean-code-standards.md) and the
  relevant stack standards below. Prefer simple cohesive code over speculative layers, interfaces,
  dependencies or configuration.
- Keep finite classifications as numeric enums across persistence, API contracts and the generated
  client; keep user-visible wording in the client's label mapping and repeated budgets/limits in one
  named owner. See the enum and literal rules in the standards before adding `.ToString()` to a
  contract or a number to a template.
- For Angular components, use one named folder per component and follow the external
  TypeScript/HTML/SCSS file rule in
  [Angular standards](.github/knowledge/standards/angular-standards.md); do not put component
  templates or styles inline in TypeScript.
- Search for an existing owner before adding shared logic. Keep dependencies explicit and acyclic;
  do not duplicate business policy or contract definitions.
- Use framework-provided tools, generators, builders, analyzers, test runners and documented
  configuration formats first. Before adding infrastructure, check the installed framework and its
  official documentation for an existing supported solution. Follow conventional filenames and
  default paths within the approved repository layout. Do not invent configuration schemas, loaders,
  wrapper scripts, test attributes, runners or directory conventions when the framework already
  supplies the capability. Add custom infrastructure only for a concrete requirement the standard
  tools cannot satisfy, and document that gap in the existing owning design document. A
  project-specific value inside a standard configuration file does not make its format custom.
- Resolve routine choices using documented boundaries. Raise unresolved scope, security, data-loss
  or compatibility decisions before dependent implementation.
- Check package APIs and compatibility against pinned dependencies and official documentation. Do
  not import another repository's framework-version assumptions.
- Verify affected behavior with proportionate checks. Fix root causes rather than weakening tests,
  lint rules, compiler settings, validation or TLS checks.
- Treat an unexpected failing test as a possible implementation bug. Change a test only when its
  expectation is demonstrably wrong.
- Keep credentials, private payloads and tokens out of source, logs and examples. Never reset
  storage or discard user data to conceal an initialization failure.
- Report actual commands, outcomes and limitations. Build success, unit tests, provider integration
  and real delivery each support different acceptance claims.
- Do not commit, publish or deploy unless authorized. Stage only task-owned files when staging is
  requested; leave unrelated changes alone.

## Guidance and ownership index

| Subject                                                 | Canonical owner                                                             |
| ------------------------------------------------------- | --------------------------------------------------------------------------- |
| Entry rules and navigation                              | This file                                                                   |
| SOLID, DRY, KISS, YAGNI, responsibilities and literals  | [Clean-code standards](.github/knowledge/standards/clean-code-standards.md) |
| C#, async, persistence, errors and configuration        | [.NET standards](.github/knowledge/standards/dotnet-standards.md)           |
| Angular, TypeScript, state, templates and accessibility | [Angular standards](.github/knowledge/standards/angular-standards.md)       |
| Markdown ownership, plans, evidence and changelog       | [Documentation management](.github/knowledge/documentation-management.md)   |
| Significant reusable failure-prevention lessons         | [Error memory](.github/memory/errors.md)                                    |
| Completion review                                       | [Meaningful-change checklist](.github/ai/checklists/meaningful-change.md)   |
| Substantive changes by month                            | `.github/changelog/YYYY-MM.md`                                              |

## Focused review guides

The architecture, code and documentation guides below are task checklists, not instructions to
spawn agents or duplicate work. Selectable profiles apply these guides when explicitly invoked;
adding them does not schedule background work. Standards Reviewer may delegate confirmed stale
documentation corrections to Documentation Updater within the invoking user's scope.

- [Standards Reviewer agent](.github/agents/standards-reviewer.agent.md): whole-repository coverage
  by default, source/rule evidence, documentation relevance checks and scoped documentation-update
  delegation; application code remains read-only.
- [Documentation Updater agent](.github/agents/documentation-updater.agent.md): correct evidenced
  stale Markdown/Mermaid/SVG together, verify links/rendering and return changes for reviewer recheck.
- [QA Planner agent](.github/agents/qa-planner.agent.md): whole-application coverage, test cases and
  prerequisites in the [QA test plan](docs/QA_TEST_PLAN.md).
- [Playwright QA Tester agent](.github/agents/playwright-qa-tester.agent.md): execute selected plan
  groups, investigate failures and report bugs with actual evidence; no production-code fixes.
- [Server architecture](.github/agents/server-architect.agent.md)
- [Client architecture](.github/agents/client-architect.agent.md)
- [Code review](.github/agents/code-review.agent.md)
- [Documentation maintenance](.github/agents/documentation-maintainer.agent.md)

Existing requirements and architecture/implementation plans retain ownership of application-specific
decisions. These general standards do not choose an identity provider, database, framework version,
project topology or business workflow.

## Source of the adaptation

General practices were adapted from `C:/DevProjects/AutoAgent/AGENTS.md`, its `.codex/AGENTS.md`,
`.github/knowledge/standards/` files, documentation-management rules, memory policy and review
guides. Maintain these local documents independently. Do not copy AutoAgent's deployment commands,
services, schema/enum policies, tenant boundaries, migration tooling or incidents.
