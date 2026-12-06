# Angular client development guide

The `field-event-management-client` workspace is the independent Angular frontend for Field Event
Management. It contains dispatcher/technician workspaces, account screens, event detail, inbox and
browser notification preferences.

Start with the [setup guide](../docs/APPLICATION_SETUP.md#run-the-stack) for credentials, certificates and
running Backend/Agent services. See the
[system architecture](../docs/ARCHITECTURE.md#9-angular-application) for application boundaries and the
[Angular standards](../.github/knowledge/standards/angular-standards.md) for implementation rules.

For a computer without Docker or WSL, use the [native Windows installation](../docs/WINDOWS_NATIVE.md).
It covers native SQL Server, separate SDK-exported HTTPS files and exact Angular CLI commands for
development or local production-configuration service-worker checks.

## Choose a workflow

| Goal                         | Use                                                         |
| ---------------------------- | ----------------------------------------------------------- |
| Develop a component          | [HTTPS development server](#https-development-server)       |
| Add a feature                | [Feature organization](#feature-organization)               |
| Change a REST contract       | [Generated API client](#generated-api-client)               |
| Check behavior               | [Verification](#verification)                               |
| Check service worker or push | [Production browser behavior](#production-browser-behavior) |

Commands below run from `client/` unless explicitly stated otherwise.

## HTTPS development server

Use the Node/npm versions declared in [package.json](package.json). The global Angular CLI is not
required: npm scripts use the workspace's pinned CLI. Provision/trust `../certs/server.crt` and
`../certs/server.key` through the root guide.

```powershell
npm ci
npm start
```

Open `https://localhost:4200`. For an occupied port:

```powershell
npm start -- --port 4300
```

Match the chosen origin to Backend CORS, SPA origin and registered OIDC redirect/ logout URLs. The
browser calls Backend directly; the development server is not an API proxy. Run Backend
independently. Account credentials come from your ignored operator configuration, not this document.

### Public build environments

| File / configuration                          | Purpose                                                                 |
| --------------------------------------------- | ----------------------------------------------------------------------- |
| `src/environments/environment.ts`             | Production public API URL, hub URL and OIDC authority/client ID         |
| `src/environments/environment.development.ts` | Development replacement of the same public values                       |
| `angular.json`                                | Standard build configurations, file replacements and schematic defaults |
| `tsconfig.json`                               | Shared path aliases and TypeScript options                              |
| `eslint.config.mjs`                           | Type-aware application/test/tooling and template lint                   |
| `ngsw-config.json`                            | Production app-shell/media cache policy                                 |

Environment values are bundled at build time. Change them before building; never place secrets or
private signing material in these files.

The `timing` object in each environment owns public client timing settings in milliseconds:
`logoutTimeoutMs` bounds each remote logout request, `liveReconnectDelayMs` controls retries after
initial/closed SignalR connection failures, and `pushRegistrationTimeoutMs` bounds subscription
lookup while the service worker becomes ready. The SignalR library owns its automatic reconnect
schedule separately. Set positive values appropriate to the deployment and rebuild the client.

## Feature organization

```text
src/app/
├── authentication/
│   └── sign-in/
│       ├── sign-in.ts
│       ├── sign-in.html
│       ├── sign-in.scss
│       └── sign-in.spec.ts
├── api/
│   └── generated/       Generated REST services/models; do not edit
└── ...                  Feature routes, stores, services and named components
```

Generate from the workspace with the pinned CLI:

```powershell
npm run ng -- generate component feature-name/component-name
```

The configured schematic creates a component folder and external HTML/SCSS. Use `@app/*` and
`@environments/*` for cross-folder imports; keep sibling imports and component resource URLs
relative. Components own presentation; focused feature state owns asynchronous orchestration where
needed. Server authorization remains authoritative.

### Typical feature flow

[![Angular feature data flow](../docs/diagrams/client/feature-flow.svg)](../docs/diagrams/client/feature-flow.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Interaction[Route, filter or user action] --> Owner[Feature state or command owner]
    Owner --> SDK[Generated API service]
    SDK --> Backend[Backend authorization and business rules]
    Backend --> Snapshot[Authorized result or conflict]
    Snapshot --> State[Readonly signals]
    State --> View[External component template]
    Live[Live invalidation or reconnect] --> Owner
```

</details>

Cancel superseded reads so old responses cannot replace current filters. Keep uncertain commands'
original operation ID and inputs until resolved; do not retry with a new identity. Clear private
state on logout/access loss. Show loading, empty, error, retry and conflict states explicitly.

### Current form and authentication conventions

Application forms use `@angular/forms/signals`: `form()` owns the model, `schema()`/`apply()` own
reusable field rules, and `FormField`/`FormRoot` integrate controls and submission. Select elements
hold strings in the DOM; convert them to generated numeric enums at the API boundary. Do not
reintroduce Reactive Forms or duplicate enum label mappings.

Authentication initialization is shared by the shell and route guards through a memoized promise
keyed by the injected OAuth client. Each client configures once and reuses discovery endpoints for
renewal; independent application injectors initialize their own client instead of inheriting another
client's startup result.
The live-update service owns one native SignalR connection through `EVENT_HUB_CONNECTION`.
Production uses the configured hub URL and current access-token factory; lifecycle tests replace
that injected transport boundary while exercising the real service and its teardown/retry behavior.
Tokens and claims remain in memory; redirect correlation alone uses session storage. The
authenticated session owns live connection startup/cleanup, including when a workspace route is not
mounted.

### Event paging and local grid filters

`EventStore` owns the server page, server total and summary. It starts with an empty server filter,
loading all states in the server's newest-first order. `filter()` narrows that query only when a
view asks for it, such as the technician dashboard's scoped active list, and resets `skip`; the
technician receives only authorized assignments from the Backend.

`event-grid.ts` owns shared columns and native Community filters. Sorting and floating-column
filters operate on rows already loaded into AG Grid. They do not issue new HTTP queries or narrow
the summary cards. Cards cover the full server-filtered set, and list/summary requests are not one
atomic snapshot. An empty local filter result is therefore not proof that no matching event exists
on another server page.

[![Server pages and local grid filters](../docs/diagrams/client/grid-filter-boundaries.svg)](../docs/diagrams/client/grid-filter-boundaries.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Selection[Page change or live refresh] --> Query[EventStore server query]
    Query --> Page[Authorized event page and server total]
    Query --> Totals[Role-scoped full-set summary]
    Page --> Grid[AG Grid loaded rows]
    Column[Column filter or local sort] --> Grid
    Grid --> Visible[Visible subset of this page]
    Totals --> Cards[Statistic cards unaffected by column filters]
```

</details>

Both grids use client labels for numeric state/priority and date filters over converted `Date`
values. The dispatcher resolves assignee names from the first technician page (up to the shared API
maximum) and falls back to IDs. The native pagination buttons fetch another page; grid filters do
not become server filters.

Dialog confirmations retain the reviewed event ID/version and stop waiting when their owning view
is destroyed. Comment success clears only the draft that was submitted, preserving newer edits.
See the [concurrency flows](../docs/ARCHITECTURE.md#concurrency-and-recovery-flows) for dialog lifetime and
pending-draft behavior.

## Generated API client

The source of truth is [Backend OpenAPI](../server/contracts/backend-openapi.json). Do not duplicate
its DTOs or edit generated output. From repository root, export the running Backend contract as
described in [verification](../docs/APPLICATION_SETUP.md#verification). Then, from this workspace:

```powershell
npm run generate:api
npm run verify
```

Generation uses the pinned standard Docker OpenAPI Generator and
[generator configuration](openapi-generator-config.json), followed by the configured formatter.
Review the specification and generated diff together. For Linux UID/GID handling and no-drift
checks, use the root guide.

## Verification

### Coverage reports

The [test project guide](../tests/TESTING_GUIDE.md#angular-coverage-in-the-test-project-report)
describes the consolidated HTML/SVG view and coverage-agent workflow. Its Angular visual report
uses native LCOV with the client source directory to preserve the builder's line counts.

The normal `npm test` (and `npm run verify`) uses the Angular unit-test builder with its pinned
`@vitest/coverage-v8` provider. `angular.json` includes every `src/app/**/*.ts` file, including files
without a dedicated spec, while excluding generated SDK code and test sources. It prints statement,
branch, function and line percentages and writes HTML, LCOV, Cobertura and JSON summaries under
`coverage/field-event-management-client/`. Open `index.html` there to inspect uncovered branches.
The directory is ignored by Git and retained as a CI artifact. This uses
[Angular's supported coverage options](https://angular.dev/guide/testing/code-coverage).

Coverage belongs to the unit/component run; Playwright's browser scenarios are separate evidence.
An uncovered guard or page is not proven correct by a passing mocked store test. Controlled HTTP,
clock, service-worker and SignalR doubles are useful when real application code handles their
responses and assertions check observable state, requests, UI or cleanup. Keep dependency
compatibility probes distinct from application regression coverage. Measurements and current gaps
belong in the [quality review](../docs/QUALITY_REVIEW.md#coverage-and-test-quality-audit--4-december-2026).

| Command                                                         | Responsibility                                                                                                  |
| --------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------- |
| `npm run lint`                                                  | Strict TypeScript/template/tooling lint, zero warnings                                                          |
| `npm run typecheck`                                             | Angular template and tooling compilation checks                                                                 |
| `npm test`                                                      | CLI unit-test builder / Vitest, without watch mode                                                              |
| `npm run build`                                                 | Production build and configured bundle/style budgets                                                            |
| `npm run verify`                                                | All four checks above in order                                                                                  |
| `npm run test:browser -- --grep-invert '@provider' --workers=1` | Full non-provider regression, including service/SQL interruption; isolated or explicitly authorized target only |

Unit tests are colocated `.spec.ts` files. Browser scenarios live in `e2e/`, using
[playwright.config.ts](playwright.config.ts) and installed Edge. There is no configured `ng e2e`
target. Supply the accounts, source key and trusted CA process settings from the
[browser instructions](../docs/APPLICATION_SETUP.md#verification).

For routine smoke/regression, use the selected groups in the
[application QA plan](../docs/QA_TEST_PLAN.md#smoke-and-routine-regression). The broad command above
also selects fixtures that stop Backend/SQL and restart Agent; excluding `@provider` does not make
the run non-disruptive. Run that full scope only on an isolated stack or with existing authorization
for those interruptions, one worker at a time and separate from .NET integration suites. Provider
and manual Windows acceptance remain separate groups in the same plan.

Playwright defaults to `https://localhost:4300`; override `FIELD_EVENTS_CLIENT_URL` when your
deployed port differs. Building alone does not start a production server; rebuild/serve the
production client through the root Compose workflow.

## Production browser behavior

The development server is for editing; production hosting is needed to check the actual service
worker, Nginx fallback/headers and deployment updates.

[![Production client and worker updates](../docs/diagrams/client/production-worker.svg)](../docs/diagrams/client/production-worker.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TD
    Build[Production Angular build] --> Host[Nginx HTTPS hosting]
    Host --> Worker[Versioned app shell and service worker]
    Worker --> Version{New complete version ready?}
    Version -->|Yes| Prompt[Offer user reload]
    Version -->|No| Current[Continue current version]
    Prompt --> Reload[Reload into coherent new build]
```

</details>

`dataGroups` is empty: private API and identity responses are not worker-cached. Browser tokens
remain in memory; only OIDC redirect correlation uses session storage. The offline app shell does
not provide offline domain synchronization.

Enable push through an explicit user gesture and keep provider checks separate from deterministic
browser tests. A live inbox ACK can suppress push fallback; a provider receipt does not prove an OS
toast. Follow the [push procedure](../docs/APPLICATION_SETUP.md#browser-push-and-presence) for OS permission and
physical-click checks.

The separate [fully exited Edge scenario](../docs/APPLICATION_SETUP.md#fully-exited-edge-acceptance-on-windows) is
tagged `@provider @closed-browser @manual`. Select `closed-browser-push.spec.ts` explicitly; it
requires foreground user permission setup and human receipt/click confirmations. It is not part of
the full non-provider command above. A pending or failed manual gate is not delivery acceptance.

## Diagnosing common problems

| Symptom                   | First check                                               |
| ------------------------- | --------------------------------------------------------- |
| HTTPS error               | Certificate hostname, expiry and current-user CA trust    |
| Login redirect/CORS error | Exact selected origin in Backend and OIDC registration    |
| Old UI after deployment   | Reload prompt, worker manifest and no-store headers       |
| Old event data            | Network errors, authorized snapshot and reconnect state   |
| No push while app open    | Whether an eligible tab ACKed the inbox notice            |
| Generated type mismatch   | Exported OpenAPI, pinned generator and clean regeneration |

Use native tooling and fix the owning source/configuration; do not suppress lint, bypass TLS or
manually patch generated code to hide a failure.
