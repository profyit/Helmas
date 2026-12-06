# Documentation management

A guide should answer what to do and why. A record should answer what happened, when, and with what
evidence. Keeping those purposes separate makes instructions usable without hiding the project's
history.

## Choose the canonical owner

| Content                                           | Owner                                                                             | Keep out of it                                          |
| ------------------------------------------------- | --------------------------------------------------------------------------------- | ------------------------------------------------------- |
| Setup, commands, operation and troubleshooting    | `docs/APPLICATION_SETUP.md`; `client/ANGULAR_DEVELOPMENT.md` for workspace detail | Session transcripts and phase completion claims         |
| System boundaries, contracts, rationale and flows | Architecture                                                                      | Test counts and ongoing task updates                    |
| Engineering rules and official references         | Stack/clean-code standards                                                        | Individual implementation incidents                     |
| Detailed implementation plans and task checklists | Ignored local `plans/` folder                                                     | Competing permanent engineering policy                  |
| Assignment rationale and theoretical bonus        | `docs/proposed-and-future-work/`                                                  | Phase checklists, run logs and claims of implementation |
| Durable verification and review evidence          | `docs/QUALITY_REVIEW.md`                                                          | Optional local task notes                               |
| Substantive changes by date                       | Monthly changelog                                                                 | A second setup or architecture guide                    |
| Confirmed reusable failures                       | Error memory                                                                      | Speculative review concerns and routine retries         |
| Entry/navigation and tool adapters                | AGENTS and thin bridges                                                           | Copies of stack rules                                   |

[![Choose the documentation owner](../../docs/diagrams/guidance/documentation-ownership.svg)](../../docs/diagrams/guidance/documentation-ownership.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TD
    Content[New information] --> Type{What does it explain?}
    Type -->|How or why| Guide[Update the existing guide or architecture owner]
    Type -->|Work or acceptance state| Plan[Plans or quality review]
    Type -->|Substantive change| Log[Record concise monthly changelog entry]
    Type -->|Reusable confirmed failure| Memory[Apply error-memory admission policy]
    Guide --> Links[Repair incoming links and verify claims]
    Plan --> Links
    Log --> Links
    Memory --> Links
```

</details>

## Ownership and Markdown files

- Give each policy/subject one canonical owner and link to it. Keep `AGENTS.md` as the entry index
  and tool adapters thin; never copy rules between owners.
- Use descriptive subject-based filenames for owned documentation: `docs/APPLICATION_SETUP.md`,
  `ANGULAR_DEVELOPMENT.md` and `<SUBJECT>_DIAGRAMS.md` identify their purpose without opening them.
  Do not create generic `README.md` guides/indexes unless a concrete tool or submission requirement
  mandates that exact name. Preserve discovery filenames such as `AGENTS.md` and `SKILL.md` and
  generated/vendor files. A convention alone does not require a duplicate README navigation stub.
- Keep [the documentation index](../../docs/DOCUMENTATION_INDEX.md) current when adding, moving or
  renaming a guide; use it for navigation while canonical owners retain their rules.
- Preserve established locations and existing user documents. Update incoming links in the same
  change as a move/rename; do not create parallel copies.
- Current guides contain durable rules/procedures; architecture records contain decisions and
  rationale; plans contain pending work and scoped evidence; changelog contains changes; error
  memory contains reusable confirmed lessons.
- Update the narrowest owner when behavior or procedures change. Avoid unrelated rewrites and extra
  process files without a concrete consumer.

## Keep guides and diagrams current

Guides, architecture, database explanations, standards and diagram galleries describe the current
application, its responsibilities and instructions. Explain what the code does and why the chosen
design is used. Keep operational limits visible. Current application guides describe implemented behavior. Curated
assignment rationale and theoretical bonus designs are tracked separately in
`docs/proposed-and-future-work/`, explicitly labelled as implemented decisions, conceptual alternatives
or proposed behavior. Detailed execution plans and task checklists stay in ignored `plans/`.

Do not append fix narratives, bug IDs, before/after implementation stories, dated review updates,
test-run counts, passed/failed results or completion checklists to these documents or their diagrams.
An SVG's title, description, badges, nodes, arrows and reading guide follow the same rule as its
owning Markdown and editable Mermaid. Draw the current flow, including its actual failure handling;
do not keep obsolete failure paths as the application's diagram after the behavior changes.

Keep past and future execution plans, task checklists and private design notes in ignored `plans/`.
Never link distributed guides to those private files. Publish only explicitly requested, curated
assignment decisions/proposals under `docs/proposed-and-future-work/`; do not copy phase checklists,
run logs or completion claims into that folder. Keep current code, flows, technologies and operational
limits in the main application documentation. Put durable verification, review
findings and their disposition in `docs/QUALITY_REVIEW.md`, substantive dated changes in the monthly
changelog, and significant reusable failure-prevention lessons in error memory under its admission
policy. When cleaning a guide, move unique records to these owners before removing them. Do not
duplicate records already preserved there. A concise navigation link to the record is sufficient;
current guides must remain understandable without reading the work history. Business audit/event
history and database migration history are application concepts and remain documented normally.

## Planning, review and evidence

- Review requirements independently before evaluating a solution. Distinguish mandatory
  requirements, approved additions, proposals and verified behavior.
- Identify scope, dependencies, important fixes, acceptance gates and critical unresolved decisions.
  Order gates after their required functionality exists.
- Link to business/architecture owners rather than repeating rules in execution instructions. Record
  changes to accepted decisions explicitly.
- A review is not authorization to implement. Existing implementation approval remains valid within
  its scope; do not invent repeated permission steps.
- Keep editable diagrams consistent with written flows and verified wiring. Describe owners, trust
  boundaries, asynchronous work and failure outcomes.
- Separate source review, compilation, mocks, provider integration and live acceptance. A historical
  run or unchecked plan item is not current evidence.
- Keep evidence concise in the owning phase/change record. Archive completed plans only when useful,
  preserve limitations and update links.

## Changelog and memory

- For substantive code, configuration, guidance or documentation changes, read and update
  `.github/changelog/YYYY-MM.md` using the user's local current month. Create the matching month
  file if absent; preserve previous months.
- Pure plan drafting/review does not require changelog entries. Findings are not confirmed incidents
  and do not automatically qualify for error memory.
- Follow [error-memory policy](../memory/errors.md) before recording a lesson; never copy another
  project's incidents as local facts.
- Verify changed Markdown links and keep instructions consistent with source. Documentation-only
  verification does not establish application acceptance.

## Editing workflow

1. **Read the owner and its consumers.** Search incoming links, headings, commands and references
   before changing structure.
2. **Check the claim.** Inspect source/configuration for behavior, and actual results for acceptance
   claims. Mark a proposal as a proposal.
3. **Separate durable instructions from history.** Move necessary records to their owning
   plan/changelog; retain a concise link from the guide. Preserve disclosures and limitations
   instead of deleting inconvenient context.
4. **Improve navigation.** Use descriptive headings, short explanatory paragraphs, parallel tables
   and diagrams that answer a concrete question.
5. **Verify the change.** Check local paths/anchors, fences, commands against native tooling, and
   the diff. Run semantic checks when documentation is tied to code.

### Diagram and formatting conventions

Group current SVG assets under `docs/diagrams/` by the functionality they explain. Keep private design-only
illustrations under ignored `plans/diagrams/`. Curated submission diagrams live with their labelled
proposals in `docs/proposed-and-future-work/diagrams/`, outside the current-runtime gallery. Update
incoming links and both the functional gallery and main diagram index when moving an illustration.

Use Mermaid for editable component, sequence, state and relationship diagrams. Explain the diagram's
question and important limitations in nearby text. Label transport and trust boundaries; distinguish
durable storage, asynchronous work and external actors. Unimplemented application paths belong in private plans or explicitly labelled submission proposals,
never in diagrams that claim to show current runtime behavior. Keep each diagram readable at normal document width;
split independent flows instead of building one overloaded graph.

Tables suit choices, ownership and troubleshooting. Numbered steps suit procedures. Use fenced
commands with their shell and working directory stated. Separate headings, paragraphs and lists with
blank lines. Keep secrets out of examples. Avoid decorative status icons in guides; execution status
belongs in the plan.

### Evidence vocabulary

| Claim          | Required basis                                        |
| -------------- | ----------------------------------------------------- |
| Described      | Design or documented intended behavior                |
| Implemented    | Source/configuration contains the behavior            |
| Builds         | Actual compiler/build outcome                         |
| Tested         | Named behavior and actual scoped test result          |
| Delivered      | Observation at the stated transport/provider boundary |
| User confirmed | Explicit human observation under recorded conditions  |

A document/link check establishes document integrity. It does not establish runtime acceptance. Keep
command, outcome and relevant limitations in the evidence owner, not appended to each guide that
mentions the feature.

## Documentation ownership workflow

[![Documentation ownership workflow](../../docs/diagrams/guidance/current-source-review.svg)](../../docs/diagrams/guidance/current-source-review.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Source[Inspect current source and document purpose] --> Type{What belongs here?}
    Type -->|Behavior and instructions| Guide[Update owning guide and current flow]
    Type -->|Execution and results| Record[Quality review record]
    Type -->|Dated change| Log[Use monthly changelog]
    Type -->|Reusable confirmed lesson| Memory[Apply error-memory admission policy]
    Guide --> Diagrams[Align Mermaid and SVG]
    Diagrams --> Verify[Verify links, formatting and rendering]
    Record --> Verify
    Log --> Verify
    Memory --> Verify
```

</details>
