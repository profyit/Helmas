# Repository engineering and review workflows

Styled SVGs for [AGENTS.md](../../../AGENTS.md),
[.github/agents/client-architect.agent.md](../../../.github/agents/client-architect.agent.md),
[.github/agents/code-review.agent.md](../../../.github/agents/code-review.agent.md),
[.github/agents/documentation-maintainer.agent.md](../../../.github/agents/documentation-maintainer.agent.md),
[.github/agents/server-architect.agent.md](../../../.github/agents/server-architect.agent.md),
[.github/ai/checklists/meaningful-change.md](../../../.github/ai/checklists/meaningful-change.md),
[.github/knowledge/documentation-management.md](../../../.github/knowledge/documentation-management.md),
[.github/knowledge/standards/angular-standards.md](../../../.github/knowledge/standards/angular-standards.md),
[.github/knowledge/standards/clean-code-standards.md](../../../.github/knowledge/standards/clean-code-standards.md),
[.github/knowledge/standards/dotnet-standards.md](../../../.github/knowledge/standards/dotnet-standards.md).
The linked documents own the editable Mermaid source, behavior descriptions and evidence
limitations. Each image contains a title, reading guide and accessible description. Open the SVG for
a full-size view.

See the [diagram library](../README.md) for other groups. Exports use Mermaid CLI 12.2.0 and the
same self-contained SVG framing as the architecture diagrams. These illustrations add no runtime
implementation or new acceptance evidence.

| Diagram                                                           | Reading guide                                                                                                                                                                                                                              |
| ----------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| [Repository work and review workflow](repository-workflow.svg)    | The repository entry point guides context selection, implementation or review, and proportionate verification. It describes an engineering process, not an application runtime or permission to deploy.                                    |
| [Trace a client user journey](client-review.svg)                  | Review cancellation, stale reads, command uncertainty, focus and logout cleanup. Component tests and production-browser/provider checks establish different evidence boundaries.                                                           |
| [Code review order](code-review.svg)                              | Trace ownership, policy and side effects through the current source. Report concrete findings with useful locations, distinguish risks from reproduced failures, and use checks proportionate to behavior.                                 |
| [Documentation review workflow](documentation-review.svg)         | Current guides own behavior and operating instructions; dated records own results. Check paths, headings, diagram handoffs and proposal labels without converting source review into runtime acceptance.                                   |
| [Trace a server operation](server-review.svg)                     | Verify commit and recovery boundaries, resource authorization and duplicate handling. Network work stays recoverable outside the business transaction; real providers are needed for database acceptance.                                  |
| [Meaningful change completion](completion-review.svg)             | Preserve user changes and review the final diff. Update the owning documentation, run only relevant checks and distinguish planned, implemented, tested and externally delivered behavior.                                                 |
| [Choose the documentation owner](documentation-ownership.svg)     | Keep each subject with one canonical owner and link from other documents. System rationale belongs in architecture; actual work and acceptance belong in records. Significant confirmed lessons follow the memory admission policy.        |
| [Angular reads and lifecycle cleanup](angular-read-lifecycle.svg) | Readonly feature state exposes current loading, data and errors. Reconciliation fetches authorized server truth; cancelling a read does not prove that an already submitted command was cancelled.                                         |
| [Choose a responsibility boundary](responsibility-boundary.svg)   | Keep dependencies explicit and choose the smallest boundary needed for a concrete requirement. Similar syntax alone is not shared business knowledge; avoid layers and infrastructure without a consumer.                                  |
| [Trace a .NET host operation](dotnet-operation.svg)               | Each operation owns its DbContext and cancellation lifetime. Commit state and recoverable intent before external I/O; transport adapters do not own duplicate business policy.                                                             |
| [Durable mutation and uncertain outcomes](durable-mutation.svg)   | Recheck current access, detect completed operations and preserve original identifiers through provider retries. New operations commit state, receipt and durable intent together; a lost response does not justify a new command identity. |
