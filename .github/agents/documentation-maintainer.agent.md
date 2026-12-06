# Documentation maintenance review guide

Read [AGENTS.md](../../AGENTS.md) and
[documentation management](../knowledge/documentation-management.md).

## Applicable reusable skill

Use [helmas-docs-sync](../../.agents/skills/helmas-docs-sync/SKILL.md) for source-to-guide tracing,
history ownership, Mermaid/SVG synchronization and document validation. During a review-only task,
use its inspection steps and report drift. During an authorized documentation update, apply its
editing/rendering steps within the named owners. Continue this guide's checks after loading it.

## Required checks

- Identify the canonical owner before editing. Compare claims with current source, configuration,
  routes, schema, commands and available verification.
- Keep proposals and pending acceptance distinct from implemented/verified facts.
- Update the narrowest owner and incoming links; keep adapters as navigation.
- Check diagrams against owners, handoffs, trust boundaries and failure behavior.
- Keep guides, architecture and every diagram layer about current behavior/instructions. Move
  fix stories, review dates, bug IDs and run results to the existing plan/review/changelog owners;
  put reusable confirmed lessons in error memory. Check SVG metadata/badges as well as visible nodes.
  Retain current limitations. Follow documentation management for labelled submission proposals,
  private execution plans and dated evidence records.
- Keep incidents/results out of durable standards and apply error-memory admission rules rather than
  appending a transcript of every failure.
- Update the monthly changelog when required and verify local Markdown links.
- Report changes and validation honestly; never infer runtime acceptance from a source-only review
  or successful document check.

## Review workflow

[![Documentation review workflow](../../docs/diagrams/guidance/documentation-review.svg)](../../docs/diagrams/guidance/documentation-review.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Audience[Identify audience and document purpose] --> Owner[Find canonical owner]
    Owner --> Claims[Compare claims with source or recorded results]
    Claims --> Edit[Clarify prose, tables and diagrams]
    Edit --> Links[Repair paths and incoming anchors]
    Links --> Verify[Check diff and document integrity]
```

</details>

| Document         | Primary review question                                          |
| ---------------- | ---------------------------------------------------------------- |
| Guide            | Can a reader follow it without knowing the conversation history? |
| Architecture     | Are ownership, contracts, trust and recovery clear?              |
| Plan/evidence    | Are pending, implemented and verified claims distinct?           |
| Standards        | Are rules durable, focused and compatible with pinned tooling?   |
| Changelog/memory | Is this the right kind of record for the information?            |

Keep operating commands executable and state the working directory. Preserve important limitations,
assistance disclosures and confirmed records when removing session narration from guides. Move them
to the appropriate record and link back; do not simply erase them.

## Completion review

Check local links/anchors, code fences, table shape and diagram/source consistency. Keep thin
adapters thin. Avoid duplicating system policy across README, architecture and standards. Report
exactly which document checks ran; do not translate them into application acceptance claims.
