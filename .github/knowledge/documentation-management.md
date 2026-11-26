# Documentation management

## Ownership and Markdown files

- Give each policy/subject one canonical owner and link to it. Keep `AGENTS.md`
  as the entry index and tool adapters thin; never copy rules between owners.
- Use self-explanatory filenames. Keep conventional discovery/submission names
  such as `AGENTS.md` and `README.md` when required by tooling or deliverables.
- Preserve established locations and existing user documents. Update incoming
  links in the same change as a move/rename; do not create parallel copies.
- Current guides contain durable rules/procedures; architecture records contain
  decisions and rationale; plans contain pending work and scoped evidence;
  changelog contains changes; error memory contains reusable confirmed lessons.
- Update the narrowest owner when behavior or procedures change. Avoid unrelated
  rewrites and extra process files without a concrete consumer.

## Planning, review and evidence

- Review requirements independently before evaluating a solution. Distinguish
  mandatory requirements, approved additions, proposals and verified behavior.
- Identify scope, dependencies, important fixes, acceptance gates and critical
  unresolved decisions. Order gates after their required functionality exists.
- Link to business/architecture owners rather than repeating rules in execution
  instructions. Record changes to accepted decisions explicitly.
- A review is not authorization to implement. Existing implementation approval
  remains valid within its scope; do not invent repeated permission steps.
- Keep editable diagrams consistent with written flows and verified wiring.
  Describe owners, trust boundaries, asynchronous work and failure outcomes.
- Separate source review, compilation, mocks, provider integration and live
  acceptance. A historical run or unchecked plan item is not current evidence.
- Keep evidence concise in the owning phase/change record. Archive completed
  plans only when useful, preserve limitations and update links.

## Changelog and memory

- For substantive code, configuration, guidance or documentation changes, read
  and update `.github/changelog/YYYY-MM.md` using the user's local current month.
  Create the matching month file if absent; preserve previous months.
- Pure plan drafting/review does not require changelog entries. Findings are not
  confirmed incidents and do not automatically qualify for error memory.
- Follow [error-memory policy](../memory/errors.md) before recording a lesson;
  never copy another project's incidents as local facts.
- Verify changed Markdown links and keep instructions consistent with source.
  Documentation-only verification does not establish application acceptance.
