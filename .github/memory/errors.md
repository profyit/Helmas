# Error memory

## Find relevant lessons

Before review, planning or development, search by subject, affected path, symbol and symptom. Read
matching cause/prevention details and confirm applicability to current source and dependencies.
Historical advice does not authorize validation or security bypasses.

## Admission and maintenance policy

- Record only confirmed, significant, reusable lessons: security, data loss, incorrect business
  behavior, reliability, concurrency, migrations/contracts or recurring build/deployment/test
  failures with an established cause.
- Skip typos, routine command retries, transient environment failures and session transcripts.
  Suspected review risks are not confirmed incidents.
- Search first. Extend/consolidate the same root cause instead of adding duplicates.
- Include date, subjects, affected paths, trigger/impact, confirmed cause, prevention and regression
  evidence. Keep entries concise and free of secrets.
- Put detailed run results in the owning change record and durable operating rules in knowledge
  files. Link rather than duplicate them.
- Recheck stale advice before changing it. Distinguish a verified fix from acceptance still pending;
  retain useful prevention even after the bug is fixed.

## Confirmed repository lessons

### Classify SQL connection failures at their boundary — 2026-12-06

- Subjects: Agent SQL storage, EF execution strategy, SqlClient pool exhaustion and worker recovery;
  owner: `server/FieldEventManagement.Agent/Persistence/AgentStorage.cs`.
- A real shared-SQL outage returned 500 for intake; a partial fix then exposed a pool timeout that
  stopped the Agent. EF wraps transient provider errors in `InvalidOperationException`; SqlClient
  also uses that type without a provider inner exception for connection-pool timeouts.
- Normalize untyped failures through EF's connection-failed interceptor and recognize storage-backed
  exception wrappers. Preserve provider exceptions for EF's database-existence probes. Do not
  classify every `InvalidOperationException` outside the connection boundary as a storage failure or
  match exception messages; unrelated programming errors must remain failures.
- Evidence: real SQL interruption/recovery passes, endpoint regressions preserve 503 versus 500
  and receipt atomicity, and forwarding/cleanup regressions recover retained work after wrapped
  failures. Commands and initial failures are retained in [quality review](../../docs/QUALITY_REVIEW.md).
- Fresh-catalog regression: wrapping SQL error 4060 prevented EF from creating the Agent database
  on first startup. SQL fixtures must let the application create their uniquely named catalog;
  precreating it masked this failure. Fresh creation/repeat startup and real synchronous/asynchronous
  pool-exhaustion tests pass after preserving provider exception types.

### Resolve database providers after final host configuration — 2026-12-05

- Subjects: EF Core, WebApplicationFactory, database provider selection; path:
  `server/FieldEventManagement.Backend/Persistence/BackendStorage.cs`.
- Cause/impact: reading provider configuration during service registration preceded test-host
  overrides. An intended isolated SQLite test selected the native SQL database and seeded test
  bootstrap identities there before failing.
- Prevention: choose the scoped context from final validated `IOptions<BackendOptions>`, retain
  independent provider migrations and explicitly clear unused SQL configuration in SQLite tests.
  Never infer isolation from a test's plan or a connection used only by its assertion context.
- Evidence: real SQLite host tests verify migrations, users, ingestion, workflow and restart
  against their own durable file. See the standalone verification record in
  [quality review](../../docs/QUALITY_REVIEW.md#standalone-sqlite-poc-verification--5-december-2026)
  for the original incident and pending cleanup authorization.

### SignalR module mocks can depend on Angular spec import order — 2026-12-04

- Subjects: Angular CLI unit-test bundling, Vitest module mocks, SignalR; paths:
  `client/src/app/events/event-connection.ts` and its spec.
- Cause/impact: a module mock of `@microsoft/signalr` did not reliably replace a client imported by
  other expanded specs first. Lifecycle tests then observed no registrations in their fake handler
  map, because the real service had another connection; the assertions depended on suite order.
- Prevention: expose the actual connection through an Angular injection token and substitute that
  external boundary with TestBed. Keep the real lifecycle owner under test, plus a separate real
  factory wiring check. Do not reset module caches, suppress assertions or lengthen timers to hide it.
- Evidence: the expanded suite reproduced missing fake listeners; the injected-boundary regressions
  preserve listener/retry/logout assertions and verify the real production URL/disconnected state.

### Invalid elliptic-curve points can throw platform exceptions on Windows — 2026-12-04

- Subjects: .NET 10, Windows CNG, P-256 configuration validation; path:
  `server/FieldEventManagement.Backend/Features/Push/PushOptions.cs`.
- Cause/impact: importing a malformed uncompressed point through `ECDsa.Create(ECParameters)`
  raised `PlatformNotSupportedException` wrapping `CryptographicException` on Windows. The validator
  caught crypto/format/argument exceptions but let this malformed-key failure escape.
- Prevention: at this configuration-validation boundary, translate the provider's platform exception
  to the same safe failed validation result. Do not accept invalid keys or disclose key material.
- Evidence: `PushOptionsTests` supplies an invalid curve point through the real validator and checks
  failed validation and redacted output, alongside valid-key and other malformed-key cases.
- Extension confirmed 2026-12-05: the same Windows CNG wrapper also escaped
  `PushEndpointPolicy.ValidKeys` through `ECDiffieHellman.Create(ECParameters)`. Apply the same
  safe rejection at subscription-key validation; `PushEndpointValidationTests` verifies an invalid
  all-zero point is rejected while a real P-256 key remains accepted.

### Authentication startup caching must follow its injected client — 2026-12-04

- Subjects: Angular/OAuth client lifetimes, independent injectors, test isolation; path:
  `client/src/app/authentication/initialize-authentication.ts`.
- Cause/impact: one module-level startup promise survived root injector teardown. A different OAuth
  client could receive an earlier injector's resolved promise without being configured or initialized;
  the expanded suite exposed the error through a different test execution order.
- Prevention: key startup memoization by the actual injected OAuth client. Preserve concurrent
  same-client sharing and discovery-derived endpoints; do not reset the module cache to hide the issue.
- Evidence: direct same-client concurrent/navigation checks and a separate two-injector regression
  in `initialize-authentication.spec.ts`; no relative module mocks or production test-reset hooks.

### Exhausted SQL retries need their own worker boundary — 2026-12-03

- Subjects: EF Core 10.0.15, outbox/push/presence workers, recovery.
- Cause/impact: `RetryLimitExceededException` is not a `SqlException` or `DbUpdateException`;
  filtering only those types lets exhausted retries escape a hosted storage loop.
- Prevention: handle the classified exhausted-retry wrapper at each responsible storage boundary,
  retain durable work, preserve shutdown cancellation and do not hide unrelated programming errors.
- Evidence: three injected-exhaustion integration cases resume successful SQL polling with workers
  still alive. This is not a sustained external SQL/host outage acceptance run. See the
  [fix verification](../../docs/QUALITY_REVIEW.md#fix-verification--3-december-2026).

### Eligibility and disabling must share enrollment's transaction boundary — 2026-12-03

- Subjects: SQL Server, push session bindings, logout/enrollment concurrency.
- Cause/impact: a separate eligibility read and unconditional disable could overwrite a binding
  committed by concurrent enrollment. Enrollment's serializable transaction alone did not protect
  the revocation path.
- Prevention: keep revocation, eligibility and disable decisions in a serializable transaction owned
  by the EF retry strategy, matching enrollment. Clear tracking state on a repeated attempt.
- Evidence: a controlled eligibility/disable window blocks concurrent enrollment; retry restores
  eligibility, and normal simultaneous enrollment/cleanup both complete. Native browser unsubscribe
  after a later enrollment remains outside the SQL snapshot's guarantee; see the fix record above.

### Dialogs must retain the target and version the user reviewed — 2026-12-03

- Subjects: Angular, event actions, live refresh, component destruction.
- Cause/impact: reading inputs after asynchronous confirmation silently adopted a refreshed target
  or rowversion, avoiding the intended stale-write conflict.
- Prevention: capture target/version before opening the dialog, bind its pending subscription to
  the owner's lifetime, and do not submit after destruction.
- Evidence: component regressions cover assignment, reassignment, Close and Cancel after input
  replacement and owner destruction; pending dialog observers are released.

### A successful request must not clear a newer editable draft — 2026-12-03

- Subjects: Signal Forms, comments, deferred command completion.
- Cause/impact: unconditional reset after comment A succeeded erased draft B typed during the wait.
- Prevention: retain the submitted value and clear only an unchanged draft; preserve later edits
  and drafts on rejected/uncertain outcomes.
- Evidence: real DOM/form regression submits A, edits B, resolves A successfully and retains B;
  ordinary success and rejection behavior remain covered.

### Clearing a field after success must also clear its touched state - 2026-12-05

- Subjects: Angular Signal Forms, comments, validation display; path:
  `client/src/app/events/event-actions`.
- Cause/impact: an accepted comment emptied the bound model, so `required` failed again while the
  control stayed `touched` from the submit click. The `invalid() && touched()` guard then rendered a
  red "Enter a comment." after a 200, which read as a failed save even though the row was stored and
  both roles saw it.
- Prevention: when a successful handler clears a field, call `FieldState.reset()` so touched/dirty
  drop with the value; keep the value untouched when a newer draft arrived during the request, and
  keep guarding display on `touched` so an untouched empty field stays quiet.
- Evidence: unit regressions assert an accepted submit leaves no alert and refetches the comment
  list; Playwright acceptance creates and assigns an event, submits as dispatcher and asserts an
  empty field, no `role="alert"` and the note visible to the technician.

### Idempotent replay must be re-checked when the version fence rejects a retry - 2026-11-29

- Subjects: command receipts, optimistic concurrency, idempotency; path:
  `Features/Workflow/EventCommandService`.
- Cause/impact: a replay check that runs only before the aggregate read leaves a window: a
  concurrent identical operation can commit between that check and the read, so the loser observes a
  new row version and answers with a conflict even though its own receipt exists. The workflow's
  eight-way concurrency test failed intermittently under full-suite load for exactly this reason.
- Prevention: when the version fence rejects a request, query the receipt again before returning a
  conflict - a matching receipt means the identical operation already completed and its recorded
  result is the answer. A test may reissue a fenced loser once (the documented client conflict path)
  but must keep asserting equal responses and a single receipt; never drop an invariant to get to
  green.
- Evidence: two consecutive full-suite runs and the browser suite pass after the re-check; the
  receipt's `(ActorUserId, OperationId)` primary key keeps the single-receipt assertion unbreakable.

### Numeric enums need OpenAPI enum metadata to reach the client — 2026-11-29

- Subjects: ASP.NET Core OpenAPI 10.0.15, Generator 7.27.0 typescript-angular; paths:
  `server/FieldEventManagement.Backend/Infrastructure/OpenApiEnumSchemaTransformer.cs`,
  `server/contracts/backend-openapi.json`, generated client models.
- Cause/impact: an enum serialized as a number is described as a bare `{"type": "integer"}` schema
  with no values, so the pinned generator emits an untyped `number` or `NUMBER_1` members instead of
  a typed enum. Nullable enum properties and query-only enums are the first schemas materialized for
  a type, so a transformer that only checks `JsonTypeInfo.Type.IsEnum` skips them and the component
  stays bare.
- Prevention: unwrap `Nullable<T>`, skip inline `oneOf` schemas, publish `enum` values plus
  `x-enum-varnames` (the extension the generator reads; `x-enumNames` is ignored), then re-export
  the host document and regenerate with the pinned Compose/Prettier flow. Never hand-edit generated
  output. Minimal-API enum query parameters bind the exact member name or the numeric value only:
  `sort=Title` and `sort=3` succeed while `sort=title` returns 400, and undefined numbers such as
  `status=99` still require an `Enum.IsDefined` check in the handler.
- Evidence: the exported contract carries values and names for every enum, the generated models are
  numeric with correct members, the host/exported document deep-equality test and a form-level unit
  test asserting numeric query parameters pass. See the 2026-11-29 changelog entry.

### Disabled dialog trigger prevents focus restoration — 2026-11-28

- Subjects: Angular Material 22, keyboard focus; path: event-actions assignment.
- Cause/impact: preparation state disabled the trigger until afterClosed, while Material attempted
  to return focus before that callback; Escape lost the expected keyboard position despite a
  successful dialog cancellation.
- Prevention: release preparation state through the native beforeClosed lifecycle so the trigger is
  enabled before focus restoration; retain command/HTTP guards.
- Evidence: the tablet production-browser regression failed on trigger focus, then passed after the
  lifecycle fix. [dated change record](../changelog/2026-11.md#2026-11-28).

### OIDC additional state remains URL-encoded in the pinned client — 2026-11-28

- Subjects: angular-oauth2-oidc 22.0.2, notification return navigation; path:
  `client/src/app/authentication/auth-callback/`.
- Cause/impact: `initCodeFlow` encodes additional state, and the installed library exposes it
  without decoding. Comparing `/notifications` directly left a real push recipient on the callback
  instead of opening the inbox.
- Prevention: account for the pinned library's encoded additional state only after authenticated
  initialization, and accept only an exact allowlisted local route. The event-destination change on
  3 December decodes once before validating `/events/{UUID}` or `/notifications`; malformed, foreign
  and arbitrary returned paths are rejected. Never weaken nonce checks.
- Evidence: component regressions cover authenticated/unauthenticated/foreign state; real provider
  receipt followed by actual payload-target login opens the authorized inbox. See the [dated change record](../changelog/2026-11.md#2026-11-28).

### Match notification deduplication to command actor scope — 2026-11-27

- Subjects: SQL Server, command receipts, notification uniqueness; paths: Backend workflow
  coordinator, notification mapping and Phase 5 migration.
- Cause/impact: receipts allowed the same operation UUID for different actors, but the notification
  unique index omitted actor scope. Two technicians commenting on different events with the same
  UUID caused the second command to conflict.
- Prevention: link command notifications to their unique receipt identity and enforce
  receipt/recipient/kind uniqueness. Keep ingestion/legacy deduplication in a separate filtered
  operation/recipient/kind index. Preserve the client UUID for correlation; do not assume UUID
  randomness replaces scoped uniqueness.
- Evidence: a real SQL regression failed before the migration and now passes with both actors'
  receipts/comments/notifications; same-actor replay tests remain.

### Reactive form submission requires its Angular directive — 2026-11-27

- Subjects: Angular Reactive Forms, comment submission; path: event-actions.
- Cause/impact: a bare form with standalone controls and `(ngSubmit)` lacked a FormGroupDirective.
  Native submit bypassed the command handler, so no comment HTTP request was made despite
  service-level tests passing.
- Prevention: bind a typed FormGroup with `[formGroup]` and test actual template submit events,
  including success reset and preservation after a conflict.
- Evidence: component DOM-submit regression and real two-user comment browser acceptance pass; no
  custom form event infrastructure is used.

### Refresh validation and redemption can overlap — 2026-11-27

- Subjects: OpenIddict 7.9, SQL Server, concurrent refresh; paths: Backend authentication
  registration, token endpoint and authentication protocol tests.
- Cause/impact: two requests could validate the same refresh token before either completed
  redemption, despite zero reuse leeway. A repeated real-provider test observed two successful
  responses.
- Prevention: the single-server demo uses the standard ASP.NET concurrency limiter before
  authentication, with a bounded token queue, timeout and body limit. Keep OpenIddict
  rotation/replay handling. Multiple replicas need verified shared coordination; do not infer race
  safety from sequential replay tests.
- Evidence: ten concurrent redemption pairs, replay-chain revocation and the full Phase 2 suite
  pass; [dated change record](../changelog/2026-11.md#2026-11-27).

### Angular login is an intermediate PKCE navigation — 2026-11-27

- Subjects: OIDC, Angular, session storage; path: client authentication service.
- Cause/impact: clearing redirect correlation on every startup removed nonce/ verifier when the
  issuer redirected to Angular sign-in, breaking the eventual callback even with correct
  credentials.
- Prevention: retain only the library's correlation keys through sign-in, clear them after the
  callback/cancellation and keep tokens/claims in memory. Do not solve correlation loss by
  persisting access/refresh tokens.
- Evidence: real Angular login/reload/logout, renewal, storage inspection and negative state/nonce
  browser checks pass; [dated change record](../changelog/2026-11.md#2026-11-27).

### Store entity IDs and public client IDs have different mappings — 2026-11-27

- Subjects: EF Core, OpenIddict, SQL Server; path:
  `server/FieldEventManagement.Backend/Persistence/Configurations/AgentSourceGrantConfiguration.cs`.
- Cause/impact: applying the OAuth ClientId length to an ApplicationId foreign key compiled and
  generated a migration, but SQL Server rejected it because OpenIddict's entity primary key uses a
  different provider length.
- Prevention: inspect the pinned provider's actual model and inherit the principal key mapping for
  foreign keys; do not infer it from a similarly named public identifier. Execute fresh migrations
  against the real provider.
- Evidence: corrected unapplied initial migration passed fresh SQL Server migration, repeat startup
  and all provider tests. [dated change record](../changelog/2026-11.md#2026-11-27).

### Non-root applications do not inherit write ownership of existing volumes — 2026-11-27

- Subjects: Docker, persistent storage, non-root users; paths: `compose.yaml` and both application
  Dockerfiles.
- Cause/impact: existing Agent data and Backend key volumes were root-owned; running processes with
  the image's `APP_UID` did not make those directories writable. Bootstrap liveness did not exercise
  storage writes.
- Prevention: create image directories with the app owner and use a scoped one-shot Compose
  permission initializer for existing directory roots. Keep application processes non-root; preserve
  volume contents and never reset a volume to conceal an ownership failure.
- Evidence: non-root `test -w` probes and unique Agent/key marker writes passed; markers survived
  restart and were removed afterward. SQL persistence was verified independently. See the [dated change record](../changelog/2026-11.md#2026-11-27).

### Cache-specific Nginx locations can remove inherited security headers — 2026-11-26

- Subjects: frontend, deployment, security; paths: `client/nginx.conf`,
  `client/security-headers.conf`, `client/e2e/workspace.spec.ts`.
- Cause/impact: defining a location-level `add_header Cache-Control` replaces inherited `add_header`
  directives under the pinned Nginx inheritance behavior, so update/configuration responses lose CSP
  and other security headers.
- Prevention: keep security headers in one include and include it in every location that defines its
  own headers; verify cache and security headers on actual responses. Do not assume inheritance
  features from a newer Nginx release.
- Evidence: production browser regression asserts cache-control, CSP and nosniff for manifest,
  worker and index responses. See
  [Nginx header inheritance](https://nginx.org/en/docs/http/ngx_http_headers_module.html#add_header).

### Numeric OpenAPI unions can lose generated TypeScript types — 2026-11-27

- Subjects: ASP.NET Core OpenAPI 10.0.15, Generator 7.27.0 typescript-angular; paths: Backend
  OpenAPI/HTTP JSON registration and client generated SDK.
- Cause/impact: default OpenAPI 3.1 numeric-or-string/nullable schemas generated empty interfaces
  for numeric pagination/count/coordinate fields, losing the actual contract instead of providing
  usable number types.
- Prevention for these pins: use the framework's OpenAPI 3.0 output and strict numeric JSON
  handling, then regenerate with the pinned standard tooling. Recheck when versions change; do not
  hand-edit generated types or weaken TypeScript. Keep model/number/nullability compatibility
  covered by real use.
- Evidence: strongly typed Events/Notifications clients compile under unchanged strict settings;
  exported host paths/schemas match the snapshot; two generation runs produce identical files. Phase
  4 browser flows exercise both transports.

### Reconfiguring angular-oauth2-oidc resets discovery-derived endpoints - 2026-11-30

- Subjects: angular-oauth2-oidc 22.0.2 `OAuthService.configure`, client route guards and automatic
  token renewal.
- Cause/impact: `configure()` assigns `new AuthConfig()` over the service, and `AuthConfig`
  initializes `tokenEndpoint` to null. Every later `initializeAuthentication()` call (route guards
  run on each navigation) therefore wiped the discovery document's token endpoint; the next
  `refreshToken()` threw synchronously with `'tokenEndpoint' should not be null` before issuing any
  request, so renewal silently never happened and sessions expired after the access-token lifetime.
  The failure escaped `.catch()` because the throw was synchronous, leaving the status authenticated
  and only a console error behind.
- Prevention: configure and initialize the OAuth client exactly once behind one memoized promise
  shared by the shell and all guards. Cover renewal with a test that navigates through a guard after
  login; a test that stops at the callback never exercises the post-navigation reconfiguration path,
  which is why this latent break stayed hidden while the old test passed.
- Evidence: the fake-clock renewal e2e issues a real `grant_type=refresh_token` request after direct
  workspace navigation; full e2e 19/19 and client verify green after the fix.
