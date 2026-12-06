---
name: helmas-docs-sync
description: Synchronize Helmas guides, architecture, database Markdown, Mermaid and SVG with current source. Use for documentation drift audits or documentation updates after a behavior change, including separating fix history from current instructions.
---

# Helmas documentation sync

Start at [AGENTS.md](../../../AGENTS.md) and search relevant
[error memory](../../../.github/memory/errors.md). Use
[documentation management](../../../.github/knowledge/documentation-management.md) for ownership and
[Documentation Updater](../../../.github/agents/documentation-updater.agent.md) for the editing and
rendering procedure. These owners define policy; this skill supplies the project workflow.

## Establish the documentation set

Identify the source behavior and its audience before editing. For a whole-library request, inventory
first-party Markdown and SVG, including hidden agent/standards folders; exclude dependencies, build
outputs and ignored artifacts. Classify guides separately from plan/review/changelog/memory records.
For a focused change, follow incoming links from the owning guide rather than scanning unrelated
features. A documentation request does not authorize application-code fixes.

Trace claims to current routes, contracts, persistence mappings or package manifests. Use the
[architecture](../../../docs/ARCHITECTURE.md), [database guide](../../../docs/DATABASE.md), [application setup](../../../docs/APPLICATION_SETUP.md),
[Angular development](../../../client/ANGULAR_DEVELOPMENT.md) and [diagram library](../../../docs/diagrams/DIAGRAM_LIBRARY.md) to find the existing owner. Read only
the relevant sections. Do not infer implemented behavior from an old plan or successful test count.

## Update the explanation and its illustrations

- Describe current behavior, responsibilities, operational instructions and actual failure handling.
  Preserve current limits. Follow documentation management for explicitly requested submission
  proposals versus private execution plans; never present proposed behavior as implemented.
- Relocate unique fix stories, bug disposition and dated execution evidence to the existing records
  named in documentation management. Do not copy already-preserved history or erase a failed result.
  Runtime logging instructions and business/migration history are current application concepts.
- Inspect each affected SVG's title, description, badges, nodes and reading guide, as well as the
  visible Markdown. Update editable Mermaid and its matching SVG together. Database table cards
  use native SVG; preserve their field dictionary and layout when correcting explanatory text.
- Repair incoming paths/anchors and gallery entries/counts. Keep existing asset paths when a rename
  brings no reader benefit. Use the installed Mermaid CLI or established native SVG approach;
  do not make a new rendering framework or rely on an ignored cache script being present.

## Verify and return

Format changed Markdown with the installed Prettier. Check local links, anchors, fences and Git
whitespace, then SVG XML, accessible text, external dependencies and text bounds. Render changed
SVGs and visually inspect them; parsing alone cannot establish readability. Keep disposable previews
under ignored artifacts. If rendering is unavailable, report that limit rather than claiming success.

Return corrected claims, owning files, actual validation and unresolved source contradictions.
Put execution counts/results in the existing record, not back into the guides or diagrams.
