# Repository working guidance

Start at [AGENTS.md](../AGENTS.md); use the [documentation index](DOCUMENTATION_INDEX.md) to find owners.
Follow these working rules and load only the focused guidance
needed for the task. This structure adapts
AutoAgent's entry point, standards, documentation ownership, error memory and review guides. Its
project-specific implementation rules and incident history do not apply here.

## How to use this guidance

[![Repository work and review workflow](diagrams/guidance/repository-workflow.svg)](diagrams/guidance/repository-workflow.svg)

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
| Coverage and assertion quality | Test Coverage Reviewer and tests/TESTING_GUIDE.md     |
| Completion                     | Meaningful-change checklist                           |

Use the linked ownership index below to open these files. Bridges in `.codex/` and Copilot
instructions only point here; they do not create additional policy.

## Working rules

- Read before editing. Preserve user changes and keep work within the requested scope. Review
  requests authorize review; implementation requests authorize the relevant changes without repeated
  confirmation for routine reversible steps.
- Separate original requirements, approved extensions, proposed decisions, implemented behavior and
  verified acceptance. Plans are not runtime evidence.
- Keep guides, architecture and their Mermaid/SVG diagrams about current behavior and instructions.
  Keep detailed execution plans in ignored `plans/`; curated assignment rationale and theoretical
  bonus designs belong in `docs/proposed-and-future-work/`, with their status explicit. Put fix/review history and run results in the existing records,
  changelog and admitted error-memory lessons; follow documentation management for ownership.
- Give documentation descriptive filenames that identify its subject, such as `docs/APPLICATION_SETUP.md`,
  `ANGULAR_DEVELOPMENT.md` or `DATABASE_DIAGRAMS.md`, rather than a generic `README.md`. Preserve
  framework-required discovery names such as `AGENTS.md` and `SKILL.md`, and generated/vendor names.
  When renaming a guide, repair incoming links, source captions and agent references in the same change.
- Search [error memory](../.github/memory/errors.md) before planning, reviewing or developing. Verify
  that dated lessons apply to current source and dependencies.
- Follow [clean-code standards](../.github/knowledge/standards/clean-code-standards.md) and the
  relevant stack standards below. Prefer simple cohesive code over speculative layers, interfaces,
  dependencies or configuration.
- Keep finite classifications as numeric enums across persistence, API contracts and the generated
  client; keep user-visible wording in the client's label mapping and repeated budgets/limits in one
  named owner. See the enum and literal rules in the standards before adding `.ToString()` to a
  contract or a number to a template.
- For Angular components, use one named folder per component and follow the external
  TypeScript/HTML/SCSS file rule in
  [Angular standards](../.github/knowledge/standards/angular-standards.md); do not put component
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

| Subject                                                 | Canonical owner                                                                |
| ------------------------------------------------------- | ------------------------------------------------------------------------------ |
| Entry rules and navigation                              | [AGENTS.md](../AGENTS.md)                                                      |
| SOLID, DRY, KISS, YAGNI, responsibilities and literals  | [Clean-code standards](../.github/knowledge/standards/clean-code-standards.md) |
| C#, async, persistence, errors and configuration        | [.NET standards](../.github/knowledge/standards/dotnet-standards.md)           |
| Angular, TypeScript, state, templates and accessibility | [Angular standards](../.github/knowledge/standards/angular-standards.md)       |
| Markdown ownership, plans, evidence and changelog       | [Documentation management](../.github/knowledge/documentation-management.md)   |
| Open-source components used by client and server        | [Open-source solutions](OPEN_SOURCE_SOLUTIONS.md)                              |
| Significant reusable failure-prevention lessons         | [Error memory](../.github/memory/errors.md)                                    |
| Completion review                                       | [Meaningful-change checklist](../.github/ai/checklists/meaningful-change.md)   |
| Substantive changes by month                            | `.github/changelog/YYYY-MM.md`                                                 |

## Focused review guides

The architecture, code and documentation guides below are task checklists, not instructions to
spawn agents or duplicate work. Selectable profiles apply these guides when explicitly invoked;
adding them does not schedule background work. Standards Reviewer may delegate confirmed stale
documentation corrections to Documentation Updater within the invoking user's scope.

- [Standards Reviewer agent](../.github/agents/standards-reviewer.agent.md): whole-repository coverage
  by default, source/rule evidence, documentation relevance checks and scoped documentation-update
  delegation; application code remains read-only.
- [Documentation Updater agent](../.github/agents/documentation-updater.agent.md): correct evidenced
  stale Markdown/Mermaid/SVG together, verify links/rendering and return changes for reviewer recheck.
- [QA Planner agent](../.github/agents/qa-planner.agent.md): whole-application coverage, test cases and
  prerequisites in the [QA test plan](QA_TEST_PLAN.md).
- [Test Coverage Reviewer](../.github/agents/test-coverage.agent.md): runs scoped native test types,
  inspects assertion quality and refreshes HTML/SVG reports using the
  [test-owned guide](../tests/TESTING_GUIDE.md) and pinned ReportGenerator tool.
- [Playwright QA Tester agent](../.github/agents/playwright-qa-tester.agent.md): execute selected plan
  groups, investigate failures and report bugs with actual evidence; no production-code fixes.
- [Server architecture](../.github/agents/server-architect.agent.md)
- [Client architecture](../.github/agents/client-architect.agent.md)
- [Code review](../.github/agents/code-review.agent.md)
- [Documentation maintenance](../.github/agents/documentation-maintainer.agent.md)

Existing requirements and architecture/implementation plans retain ownership of application-specific
decisions. Detailed implementation plans live under ignored `plans/`. Curated assignment rationale and
clearly labelled future designs live in tracked `docs/proposed-and-future-work/`. Keep durable verification and review evidence in `docs/QUALITY_REVIEW.md` and the changelog. These general standards do not choose an identity provider, database, framework version,
project topology or business workflow.

## Reusable project skills

Repository skills live in `.agents/skills/<name>/SKILL.md`, using the standard discoverable layout.
Invoke one with `$skill-name` or let a supporting host select it from its task description. Skills
supply repeatable task methods; existing agent profiles and canonical guides retain their roles and
policy ownership. Loading a skill does not launch a subagent or expand the user's authorized scope.

Agent profiles link skills at the tasks where they apply. Load only the matching skill and continue
the profile's procedure within its role and available tools. Reviewers use analysis steps without
regenerating contracts, creating migrations or running mutating workflows; planners use planning
steps without executing tests. Preserve explicit review-only/no-edits requests. Treat profile/skill
cross-links as references rather than instructions to recursively reload the same documents.

| Skill                                                                         | Use when                                                                           |
| ----------------------------------------------------------------------------- | ---------------------------------------------------------------------------------- |
| [helmas-docs-sync](../.agents/skills/helmas-docs-sync/SKILL.md)               | Synchronize current Markdown/Mermaid/SVG or audit misplaced fix history            |
| [helmas-api-contract](../.agents/skills/helmas-api-contract/SKILL.md)         | Change Backend REST/OpenAPI shapes and regenerate the Angular SDK                  |
| [helmas-ef-change](../.agents/skills/helmas-ef-change/SKILL.md)               | Change SQL Server/SQLite models, migrations, indexes or lookup membership          |
| [helmas-durable-flow](../.agents/skills/helmas-durable-flow/SKILL.md)         | Investigate or change replay, queue leases, retry/concurrency or commit boundaries |
| [helmas-playwright-qa](../.agents/skills/helmas-playwright-qa/SKILL.md)       | Execute baseline or selected browser QA and report reproducible defects            |
| [helmas-push-diagnostics](../.agents/skills/helmas-push-diagnostics/SKILL.md) | Trace permission, enrollment, fallback, provider delivery or notification clicks   |

Example: `Use $helmas-playwright-qa to run the baseline plan and report bugs.` Each skill loads only
the relevant linked owners and uses existing framework tools. Keep instructions focused, descriptions
specific and supporting files optional. Do not duplicate standards, add a second QA matrix or put
dated fix/run records in skills. Authoring references:
[OpenAI skill guidance](https://learn.chatgpt.com/docs/build-skills),
[VS Code skill discovery](https://code.visualstudio.com/docs/agent-customization/agent-skills), and
the [Agent Skills specification](https://agentskills.io/specification).

## Source of the adaptation

General practices were adapted from `C:/DevProjects/AutoAgent/AGENTS.md`, its `.codex/AGENTS.md`,
`.github/knowledge/standards/` files, documentation-management rules, memory policy and review
guides. Maintain these local documents independently. Do not copy AutoAgent's deployment commands,
services, schema/enum policies, tenant boundaries, migration tooling or incidents.
