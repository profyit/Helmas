# Documentation index

For a quick visual tour, open the root [repository map](../REPOSITORY_MAP.svg).

Use this page to find the owner for a task. Guides describe current behavior and procedures;
standards define engineering rules; records contain dated evidence. Agents start at
[AGENTS.md](../AGENTS.md), then read only the relevant owners. This index supplies navigation,
not additional application requirements.

## Setup and operation

| Need                                                                                      | Read                                                                                                                                                                                                                               |
| ----------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Install prerequisites, run Docker/native services, configure credentials and troubleshoot | [Application setup](APPLICATION_SETUP.md)                                                                                                                                                                                          |
| Install and run without Docker or WSL                                                     | [Native Windows setup](WINDOWS_NATIVE.md)                                                                                                                                                                                          |
| Build/send a self-contained Windows POC ZIP                                               | [Latest Windows distribution](../releases/windows/WINDOWS_POC_INSTALLATION.md), [standalone packaging](APPLICATION_SETUP.md#find-the-right-instructions), [recipient instructions](../scripts/windows-standalone/WINDOWS_START.md) |
| Develop, build or troubleshoot the Angular workspace                                      | [Angular development](../client/ANGULAR_DEVELOPMENT.md)                                                                                                                                                                            |
| Understand health checks, configuration and optional telemetry                            | [Health/configuration](APPLICATION_SETUP.md#health-and-configuration-diagnostics), [OpenTelemetry](APPLICATION_SETUP.md#opentelemetry-basic-poc)                                                                                   |
| Configure and verify browser push                                                         | [Push operating procedure](APPLICATION_SETUP.md#browser-push-and-presence)                                                                                                                                                         |

## Application design and source ownership

| Area                                                                          | Read                                                                                                                                |
| ----------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------- |
| System overview, repository layout, deployment and design decisions           | [Architecture](ARCHITECTURE.md)                                                                                                     |
| Agent versus direct Backend requests                                          | [Routing and responsibilities](ARCHITECTURE.md#when-requests-use-the-agent-or-call-backend-directly)                                |
| REST/gRPC ingestion, canonical identity, durable admission and queue recovery | [Agent intake/delivery](ARCHITECTURE.md#4-agent-intake-and-delivery)                                                                |
| Event lifecycle, assignments and role boundaries                              | [Business workflow](ARCHITECTURE.md#5-business-workflow)                                                                            |
| Tables, classification lookups, constraints, migrations and safe queries      | [Database guide](DATABASE.md)                                                                                                       |
| Human/machine identity, authentication and authorization                      | [Identity and security](ARCHITECTURE.md#7-identity-and-security)                                                                    |
| Inbox, outbox, live updates, presence, ACK fallback and Web Push              | [Notification architecture](ARCHITECTURE.md#8-notification-architecture)                                                            |
| Client state, snapshot reconciliation and app-shell updates                   | [Angular architecture](ARCHITECTURE.md#9-angular-application)                                                                       |
| Why dependencies are used and where their versions are pinned                 | [Open-source solutions](OPEN_SOURCE_SOLUTIONS.md)                                                                                   |
| Visual flows and editable diagram owners                                      | [Diagram library](diagrams/DIAGRAM_LIBRARY.md), [engineering guidance diagrams](diagrams/guidance/ENGINEERING_GUIDANCE_DIAGRAMS.md) |

## Assignment decisions and future work

| Need                                                                | Read                                                                                   |
| ------------------------------------------------------------------- | -------------------------------------------------------------------------------------- |
| Understand the assignment submission boundary                       | [Submission companion](proposed-and-future-work/PROPOSED_AND_FUTURE_WORK.md)           |
| Explain choices, Agent alternatives and trade-offs                  | [Architecture decisions](proposed-and-future-work/ARCHITECTURE_DECISIONS.md)           |
| Read the short theoretical offline bonus: stack, rationale and flow | [Offline technician proposal](proposed-and-future-work/OFFLINE_TECHNICIAN_PROPOSAL.md) |

## Engineering rules and agent workflows

| Need                                                                     | Canonical owner                                                                |
| ------------------------------------------------------------------------ | ------------------------------------------------------------------------------ |
| Agent entry point and critical reminders                                 | [AGENTS.md](../AGENTS.md)                                                      |
| Working rules, ownership map, review profiles and skill catalog          | [Repository guidance](REPOSITORY_GUIDANCE.md)                                  |
| SOLID, DRY, KISS, YAGNI, responsibilities, enums and literal ownership   | [Clean-code standards](../.github/knowledge/standards/clean-code-standards.md) |
| C#, async lifetimes, persistence, configuration, contracts and analyzers | [.NET standards](../.github/knowledge/standards/dotnet-standards.md)           |
| Angular structure, forms, state, templates, accessibility and security   | [Angular standards](../.github/knowledge/standards/angular-standards.md)       |
| Documentation ownership, naming, local plans, records and diagrams       | [Documentation management](../.github/knowledge/documentation-management.md)   |
| Reusable, confirmed failure-prevention lessons                           | [Error memory](../.github/memory/errors.md)                                    |
| Completion checks and evidence appropriate to the change                 | [Meaningful-change checklist](../.github/ai/checklists/meaningful-change.md)   |

Use the matching existing skill within the authorized task:

| Task                                                               | Skill                                                                  |
| ------------------------------------------------------------------ | ---------------------------------------------------------------------- |
| Update guides or audit Markdown/Mermaid/SVG drift                  | [Documentation sync](../.agents/skills/helmas-docs-sync/SKILL.md)      |
| Change REST/OpenAPI contracts and regenerate the Angular SDK       | [API contract](../.agents/skills/helmas-api-contract/SKILL.md)         |
| Change models, migrations, indexes or persisted classifications    | [EF change](../.agents/skills/helmas-ef-change/SKILL.md)               |
| Investigate replay, leases, retry or commit boundaries             | [Durable flow](../.agents/skills/helmas-durable-flow/SKILL.md)         |
| Execute scoped browser QA                                          | [Playwright QA](../.agents/skills/helmas-playwright-qa/SKILL.md)       |
| Diagnose push permission, enrollment, delivery or event navigation | [Push diagnostics](../.agents/skills/helmas-push-diagnostics/SKILL.md) |

For review/planning roles, use the [focused profile index](REPOSITORY_GUIDANCE.md#focused-review-guides).
Profiles and skills retain their scope restrictions; selecting one does not launch background work.

## Tests, verification and records

| Need                                                                          | Read                                                    |
| ----------------------------------------------------------------------------- | ------------------------------------------------------- |
| Whole-application QA scenarios, prerequisites and coverage gaps               | [QA test plan](QA_TEST_PLAN.md)                         |
| .NET/Angular test types, provider prerequisites, commands and evidence limits | [Testing and coverage guide](../tests/TESTING_GUIDE.md) |
| Coverage review and report-generation procedure                               | [Coverage agent guide](../tests/TEST_COVERAGE_AGENT.md) |
| Dated review findings, corrections and verification outcomes                  | [Quality review](QUALITY_REVIEW.md)                     |
| Substantive changes by date                                                   | [Changelog directory](../.github/changelog)             |

Detailed execution plans and private design notes live under ignored `plans/`; they are not
distributed documentation. Do not depend on private notes for setup, rules or durable acceptance
evidence. Curated assignment decisions and proposed bonus work belong in the separate, explicitly
labelled [submission companion](proposed-and-future-work/PROPOSED_AND_FUTURE_WORK.md).

When adding, moving or renaming a guide, update this index and its incoming links according to
[documentation management](../.github/knowledge/documentation-management.md).
