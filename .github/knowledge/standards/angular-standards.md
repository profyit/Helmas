# Angular standards

Apply [clean-code standards](clean-code-standards.md). Verify APIs and defaults against the pinned
Angular version; do not transplant another project's package versions, import names, global bans or
deprecated-API assumptions.

## Tooling and feature structure

- Enable strict TypeScript and Angular template checking. Fix unsafe models and missing checks
  rather than adding `any`, assertions or suppression comments.
- Prefer Angular CLI builders, generated configuration names and default paths. Use `environment.ts`
  for production and CLI `fileReplacements` for development. Import these trusted build-time values
  directly; do not add runtime loaders, configuration services or validation suites unless external
  runtime input actually requires them. Use the CLI unit-test builder and colocated `.spec.ts`
  files; Playwright owns browser tests. Separate Node tooling tsconfig settings only where browser
  and Node types require different compilation contexts.
- Organize by feature and use descriptive names. Keep a component's TypeScript, template, styles and
  tests together; reuse existing owners before creating generic helpers. Follow the official Angular
  style guide.
- Use the standard TypeScript `paths` aliases `@app/*` and `@environments/*` from
  `client/tsconfig.json` for imports across folders, including lazy route imports. Keep same-folder
  imports and component resource URLs relative. Do not use parent-directory import chains (`../`);
  ESLint rejects them. Keep alias definitions in the shared tsconfig inherited by application and
  tests; use the Angular builders without custom resolution loaders.
- Give each feature component its own descriptive kebab-case folder, such as
  `authentication/sign-in/`, containing `sign-in.ts`, `sign-in.html`, `sign-in.scss` and its
  colocated tests when present. Do not flatten multiple component file groups into a feature
  directory. Keep the standard bootstrap component at `src/app/`; organize feature services and
  routes by responsibility. Set the Angular CLI component schematic's standard `flat` option to
  `false`.
- Use separate sibling files for every component: `<name>.ts` for logic, `<name>.html` for its
  template and `<name>.scss` for component styles. Reference them with Angular's standard
  `templateUrl` and `styleUrl` metadata. Do not use inline `template`, `styles` or HTML/CSS strings
  in component TypeScript, including test fixture components. Keep generator defaults in
  `angular.json`; the installed Angular ESLint rule enforces zero inline template/style lines.

## Components, state and asynchronous work

- Prefer standalone components and focused composition. Where supported, prefer signal
  inputs/outputs, built-in template control flow and `inject()` in a valid injection context. Do not
  rewrite compatible code solely for new syntax.
- Keep synchronous local state in signals and derived state in `computed` where appropriate. Avoid
  effects that merely copy one signal into another.
- Use RxJS or supported resource APIs for cancellable route/query/filter reads. Prevent stale
  responses from overwriting current state. Use promises for finite command workflows when ordered
  steps are clearer imperatively.
- Tie subscriptions and browser-resource cleanup to the owning lifetime using
  `DestroyRef`/`takeUntilDestroyed` where supported; avoid unmanaged subscriptions.
- Move complex route/API orchestration into a focused page store/facade when useful. Presentational
  components take narrow data/actions; do not require a facade for every simple component.
- Use a deliberate change-detection strategy compatible with the selected version and
  immutable/signal state. Keep complex business logic out of templates.
- Use Signal Forms (`@angular/forms/signals`) with a typed model signal. Bind native controls with
  `[formField]`/`[formRoot]`, declare validation in `schema()` and `apply()` so each control or
  control group owns its rules while the component coordinates submission and disabled states. Keep
  Reactive Forms and `[ngValue]` out of the client: a `<select>` holds string values in the DOM, so
  model select fields as strings and convert them to contract enums at the API boundary. Verify
  UI-control compatibility and keep one coherent model within a form.

## Contracts, security and user experience

- Generate or explicitly own API contracts. Do not edit generated output, duplicate DTOs without a
  reason or replicate server authorization as authority.
- Treat generated enums as the only representation of a classification on the wire: send numeric
  enum values in query parameters and commands, and render them through one feature-owned label
  mapping instead of displaying the raw numeric value. Never pass a string where the generated model
  declares an enum; keep the wording of every label in that mapping so display text changes in one
  place.
- Share paging sizes and field-length budgets that mirror server limits from one module rather than
  repeating numeric literals across stores, validators and templates.
- Put public operator settings in typed validated configuration with no secrets. Manage credentials
  according to the application's documented auth contract.
- Treat guards as UX. Enforce access on the server, clear private state on logout and recheck access
  when following notification/deep links.
- Handle expected API failures in their feature and unexpected failures through a global reporting
  boundary. Show loading, empty, error, retry and reconnect states rather than hiding errors in
  catch-all interceptors.
- Preserve Angular sanitization. Avoid unsafe HTML, direct DOM manipulation and trust-bypass APIs
  without a narrowly documented and reviewed reason.
- Use semantic HTML, labels, keyboard support, focus management and indicators independent of color.
  Scope styles and avoid conflicting UI resets.
- Keep global navigation in the application shell: the header owns connection status, user identity
  and sign-in/out controls, a side menu directly under the header links to sections that are each
  their own route, and route pages render only page content. Sign-in lands on the role's workspace
  root and sign-out ends the Identity session in place, without intermediate landing or confirmation
  pages.
- Test user interactions, state races and cleanup through Angular's real injector/lifecycle. Use
  production-build browser checks for service workers and deployment routes. Mocks do not prove
  authentication or real delivery.

## Enforced lint and update practices

The executable rule owner is [`client/eslint.config.mjs`](../../../client/eslint.config.mjs). It
applies type-aware strict TypeScript checks to application code, tests and browser tooling, plus
Angular template accessibility/control-flow checks. Enforce OnPush, signal/inject conventions,
type-only imports, explicit function return types and promise safety. Inline ESLint configuration
and TypeScript suppression comments must not conceal errors; `npm run lint --prefix client` fails on
warnings. Compiler/template strictness is owned by the client's tsconfig files. CI runs the normal
npm lint/typecheck/test/build commands; no auxiliary lint probes are required. Client configuration
lives in typed `src/environments/` files selected through Angular build configurations; never put
secrets in these bundled values.

## Service-worker updates and cache boundaries

For service-worker updates, versioned assets belong in `assetGroups`; choose prefetch/lazy behavior
according to their actual use. Observe `SwUpdate` with injector-bound cleanup and offer a
user-confirmed full reload on `VERSION_READY` rather than silently activating code underneath an
active session. Test failed installation and unrecoverable-state behavior separately. Keep private
API, identity/token and runtime-configuration responses out of static caches; any future
`dataGroups` policy needs an explicit data/privacy/staleness contract. Verify actual server/CDN
cache headers for update manifests and worker scripts and preserve security headers when adding
cache-specific location rules.

## Designing a feature for readable ownership

```text
feature-name/
├── feature.routes.ts             Feature navigation when needed
├── feature-state.ts              Focused asynchronous state owner when needed
└── component-name/
    ├── component-name.ts         Component behavior and bindings
    ├── component-name.html       Semantic template
    ├── component-name.scss       Scoped styles
    └── component-name.spec.ts    Observable component behavior
```

This illustrates ownership, not a requirement to create every listed file. Simple components do not
need a facade, service or route file of their own. The bootstrap component follows its standard root
location.

| Concern                   | Prefer                                                                 | Avoid                                                         |
| ------------------------- | ---------------------------------------------------------------------- | ------------------------------------------------------------- |
| Local editable state      | Private signal with narrow update methods                              | Public writable state shared across features                  |
| Derived synchronous state | `computed`                                                             | Effects copying one signal into another                       |
| Route/filter query        | Cancellable RxJS or supported resource API                             | Late responses replacing newer filters                        |
| Finite ordered command    | Explicit async workflow and stable operation identity                  | Blind duplicate submit or hidden retry                        |
| Form                      | Signal Forms model plus `schema()`/`apply()`, component as coordinator | Reactive Forms, `[ngValue]`, validation spread into templates |
| Public URLs               | Standard build environments                                            | Runtime loader without a runtime requirement                  |
| Contract types            | Generated SDK or explicit single owner                                 | Hand-edited generated output                                  |

### Reads, invalidations and cleanup

[![Angular reads and lifecycle cleanup](../../../docs/diagrams/guidance/angular-read-lifecycle.svg)](../../../docs/diagrams/guidance/angular-read-lifecycle.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant View
    participant State as Feature state
    participant API
    View->>State: Route or filter changes
    State->>API: Start query
    View->>State: New filter before response
    State->>State: Cancel superseded read
    State->>API: Query current filter
    API-->>State: Current authorized snapshot
    State-->>View: Readonly loading/data/error state
    View->>State: Destroy, logout or lose access
    State->>State: Cancel work and clear owned private state
```

</details>

Register live listeners before initial snapshot retrieval where event ordering matters. Treat
reconnect/invalidation as a reason to reconcile with authorized server data. A socket message or
route guard is not permission to display detail. Commands need their own uncertainty/conflict
handling; read cancellation is not proof that a submitted server mutation was cancelled.

### User experience and cache decisions

| Situation               | Expected handling                                                   |
| ----------------------- | ------------------------------------------------------------------- |
| Initial request         | Visible loading and a stable layout                                 |
| No results              | Explain the empty state without implying a server failure           |
| Recoverable API failure | Contextual error and explicit retry                                 |
| Version conflict        | Refresh and ask the user to review; no silent resubmit              |
| Dialog closes           | Restore focus to an enabled, meaningful trigger                     |
| New worker build ready  | Offer coherent full-page reload                                     |
| Private API response    | Do not add worker caching without explicit privacy/staleness policy |

Test real DOM events and form directives, route changes, cancellation and cleanup. Production
browser tests own deployment headers and actual service-worker behavior; a dev-server component test
cannot establish those hosting contracts.

## Official documentation and best-practice references

Read the relevant topic before introducing or changing its behavior. Angular's live documentation
may describe a newer release than this project: check API availability and defaults against the
pinned Angular/TypeScript versions. These references do not authorize package upgrades or additional
application scope.

| Topic                                | Official reference / when to use                                                                                                                           |
| ------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Maintainable organization and naming | [Angular style guide](https://angular.dev/style-guide): feature organization, component responsibilities and consistent file names                         |
| Security                             | [Angular security](https://angular.dev/best-practices/security): sanitization, trust boundaries, CSP and browser protections                               |
| Accessibility                        | [Angular accessibility](https://angular.dev/best-practices/a11y): semantic controls, keyboard interaction, focus and assistive technology                  |
| Runtime performance                  | [Runtime performance](https://angular.dev/best-practices/runtime-performance): profiling and diagnosing framework/runtime work before optimizing           |
| Reactive state                       | [Angular signals](https://angular.dev/guide/signals): signal dependencies, computed state and appropriate effects                                          |
| Error ownership                      | [Unhandled errors in Angular](https://angular.dev/best-practices/error-handling): contextual recovery and global reporting responsibilities                |
| Unit and component tests             | [Angular testing](https://angular.dev/guide/testing): framework-aware setup and tests compatible with the selected version                                 |
| HTTP behavior tests                  | [HTTP testing](https://angular.dev/guide/http/testing): request assertions, controlled responses and failure paths; supplement with real integration tests |
| Deployment                           | [Angular deployment](https://angular.dev/tools/cli/deployment): production output, routing fallback and hosting requirements                               |
| Build environments                   | [CLI environments](https://angular.dev/tools/cli/environments): generated environment names and configuration-specific replacements                        |
| Service-worker notifications         | [Push notifications](https://angular.dev/ecosystem/service-workers/push-notifications): payloads and notification-click operations                         |
| Service-worker updates               | [Communicating with the worker](https://angular.dev/ecosystem/service-workers/communications): ready versions, reload prompts and unrecoverable states     |
| Asset/data cache policy              | [Worker configuration](https://angular.dev/ecosystem/service-workers/config): asset groups, update modes and explicit data-cache strategies                |
| Supported dependency combinations    | [Version compatibility](https://angular.dev/reference/versions): Angular requirements for Node.js, TypeScript and RxJS                                     |
| Safe upgrades                        | [Keeping up-to-date](https://angular.dev/update): supported update tools and migration guidance                                                            |
| TypeScript correctness               | [TypeScript strict checking](https://www.typescriptlang.org/tsconfig/strict.html): strict-mode guarantees and the effect of compiler upgrades              |

When dependencies change, recheck version-specific recommendations against the pinned packages.
Official examples explain APIs; repository checks establish compatibility and behavior.
