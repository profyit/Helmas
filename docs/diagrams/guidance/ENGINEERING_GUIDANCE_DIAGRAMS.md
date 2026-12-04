# Engineering guidance

Repository work, reviews and documentation ownership.

See the [diagram library](../DIAGRAM_LIBRARY.md) for all functional groups. Each SVG contains selectable
text, an accessible title/description and a reading guide. Its owning Markdown retains the editable
Mermaid source where applicable; database field cards are native SVG.

Application behavior is owned by [architecture](../../../ARCHITECTURE.md), operations by the
[root guide](../../../APPLICATION_SETUP.md), database definitions by the [database guide](../../../docs/DATABASE.md),
and engineering rules by [AGENTS.md](../../../AGENTS.md). Follow the SVG source footer to its owner.

| Diagram                                                           | Reading guide                                                                                                                                                                                                                              |
| ----------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| [Angular reads and lifecycle cleanup](angular-read-lifecycle.svg) | Readonly feature state exposes current loading, data and errors. Reconciliation fetches authorized server truth; cancelling a read does not prove that an already submitted command was cancelled.                                         |
| [Trace a client user journey](client-review.svg)                  | Review cancellation, stale reads, command uncertainty, focus and logout cleanup. Component tests and production-browser/provider checks establish different evidence boundaries.                                                           |
| [Code review order](code-review.svg)                              | Trace ownership, policy and side effects through the current source. Report concrete findings with useful locations, distinguish risks from reproduced failures, and use checks proportionate to behavior.                                 |
| [Meaningful change completion](completion-review.svg)             | Preserve user changes and review the final diff. Update the owning documentation, run only relevant checks and distinguish planned, implemented, tested and externally delivered behavior.                                                 |
| [Documentation ownership workflow](current-source-review.svg)     | Keep application instructions and current flows in guides, execution evidence in plan/review records, dated changes in the changelog and admitted lessons in error memory.                                                                 |
| [Choose the documentation owner](documentation-ownership.svg)     | Keep each subject with one canonical owner and link from other documents. System rationale belongs in architecture; actual work and acceptance belong in records. Significant confirmed lessons follow the memory admission policy.        |
| [Documentation review workflow](documentation-review.svg)         | Current guides own behavior and operating instructions; dated records own results. Check paths, headings, diagram handoffs and proposal labels without converting source review into runtime acceptance.                                   |
| [Trace a .NET host operation](dotnet-operation.svg)               | Each operation owns its DbContext and cancellation lifetime. Commit state and recoverable intent before external I/O; transport adapters do not own duplicate business policy.                                                             |
| [Durable mutation and uncertain outcomes](durable-mutation.svg)   | Recheck current access, detect completed operations and preserve original identifiers through provider retries. New operations commit state, receipt and durable intent together; a lost response does not justify a new command identity. |
| [Repository work and review workflow](repository-workflow.svg)    | The repository entry point guides context selection, implementation or review, and proportionate verification. It describes an engineering process, not an application runtime or permission to deploy.                                    |
| [Choose a responsibility boundary](responsibility-boundary.svg)   | Keep dependencies explicit and choose the smallest boundary needed for a concrete requirement. Similar syntax alone is not shared business knowledge; avoid layers and infrastructure without a consumer.                                  |
| [Trace a server operation](server-review.svg)                     | Verify commit and recovery boundaries, resource authorization and duplicate handling. Network work stays recoverable outside the business transaction; real providers are needed for database acceptance.                                  |
