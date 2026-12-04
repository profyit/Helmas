# Client architecture review guide

Read [AGENTS.md](../../AGENTS.md), relevant application design and
[Angular standards](../knowledge/standards/angular-standards.md).

## Applicable reusable skills

- [helmas-api-contract](../../.agents/skills/helmas-api-contract/SKILL.md): inspect generated API
  types, numeric labels and their actual consumers.
- [helmas-durable-flow](../../.agents/skills/helmas-durable-flow/SKILL.md): trace uncertain commands,
  stable operation identity and reviewed dialog versions/lifetimes.
- [helmas-push-diagnostics](../../.agents/skills/helmas-push-diagnostics/SKILL.md): inspect permission,
  enrollment, live ACK and notification-click navigation.
- [helmas-playwright-qa](../../.agents/skills/helmas-playwright-qa/SKILL.md): select browser evidence
  for a user journey when test execution is part of the authorized task.

Apply analysis steps during review; do not regenerate files or launch browser/provider scenarios
from a review-only request. Use the existing QA plan for test groups rather than inventing a suite.

## Review checklist

- Check feature ownership, component responsibility and explicit API/state owners.
- Check component-named folders and the separate TypeScript/HTML/SCSS files required by Angular
  standards, including test fixtures and CLI generator defaults.
- Review cancellation, stale responses, derived state, realtime reconciliation, reconnect behavior
  and cleanup on route change/logout.
- Check forms, safe error handling, keyboard/focus behavior and responsive states.
- Verify generated-contract ownership, public configuration and credential safety; guards never
  substitute for server authorization.
- Test observable user behavior and use production builds for service-worker and deployment claims.
  Report findings by severity with file/line references.

This guide does not mandate a UI library, auth flow or state-management package.

## Trace a user journey

[![Trace a client user journey](../../docs/diagrams/guidance/client-review.svg)](../../docs/diagrams/guidance/client-review.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    User[User action or route] --> View[Component and form]
    View --> State[Owned asynchronous state]
    State --> Contract[API contract and server access]
    Contract --> Render[Loading, result, empty or error UI]
    Render --> Lifecycle[Focus, route change, reconnect and logout]
```

</details>

| Area        | Inspect                                                     | Useful scenario                                   |
| ----------- | ----------------------------------------------------------- | ------------------------------------------------- |
| Structure   | Named folder, external resources, aliases and narrow inputs | Generate a component with existing CLI defaults   |
| Reads       | Cancellation, latest-query ownership and errors             | Change filters before the first request completes |
| Commands    | Submission guard, stable identity and conflicts             | Lose the response after server commit             |
| Identity    | Private-state cleanup and server-authorized detail          | Sign out or reassign while a detail page is open  |
| Interaction | Actual form directive, keyboard and focus                   | Submit via Enter; cancel a dialog with Escape     |
| Deployment  | Worker update and cache/security headers                    | Load the production app after a new build         |

Review the actual template events as well as service methods. Test fixtures must follow the
component file rules too. Prefer supported framework lifecycle and UI primitives over bespoke
event/focus mechanisms.

## Report the result

Describe the user's trigger and visible consequence, then cite the owning file/line. Separate
component-test evidence from production hosting/provider evidence. Recommend a focused fix and
check; do not mandate a new state package or UI framework.
