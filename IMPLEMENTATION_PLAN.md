# Field Event Management System — implementation plan

**Version:** 3.1. Phases 0–8 retain dated completion records; Phase 9 links the separate full offline
implementation plan. Planned work below is separate from implemented behavior and verified acceptance.

**Documentation updated:** 4 December 2026.

**Audience:** implementers and AI coding agents.

Companion: [ARCHITECTURE.md](ARCHITECTURE.md). Source: supplied five-page Hebrew home assignment,
“Field Event Management System”. Phases 0–8 are complete; section 6.10 records Phase 6
automated/manual push evidence and section 6.11 records Phase 7 frontend integration acceptance.
Phase 8 implementation and local verification are recorded in section 6.12; hosted GitHub CI is an
optional later follow-up by user decision, and has not been run. Sections 6.2–6.12 distinguish the
original scope of each acceptance. The assignment's required flow is the first business delivery
gate; the user additionally requested working dispatcher and technician workflows.

## Current source snapshot

The November phase results below are historical acceptance records for their stated environments.
They are preserved rather than relabelled as December test runs. Current source includes Signal
Forms throughout the client, local AG Grid column filters over server pages, dispatcher technician
selection and separate full-set totals, session-owned live connections and memoized OAuth
initialization. The [current client guide](client/ANGULAR_DEVELOPMENT.md#event-paging-and-local-grid-filters)
explains the filtering boundary; the [architecture](ARCHITECTURE.md) owns decisions and the
[quality review](docs/QUALITY_REVIEW.md) owns the four original findings and their current fix status.

The [documentation ownership workflow](.github/knowledge/documentation-management.md#documentation-ownership-workflow) explains where current guides and execution records belong.

This documentation refresh does not rerun the historical SQL outage, browser, provider or physical
notification acceptance matrix. Hosted CI remains unclaimed; broker adapters remain skeletons and
offline technician sync remains design only. The subsequent event-destination change below replaces
the earlier inbox target with direct authorized event navigation. Fully exited-browser push remains
unverified.

**Documentation verification for this refresh:** Prettier formatting across 27 Markdown files; 43
SVG diagrams rendered in Edge with valid XML, accessible descriptions, no out-of-bounds text and no
external assets; local document links and headings checked; dependency inventory compared with the
pinned npm/NuGet versions without version drift. This is documentation/source verification, not a
new application build, test run, database failure exercise or delivery demonstration.

## 1. Scope, decisions and guardrails

### Configuration and literal ownership fixes — 4 December 2026

**Status: seven reviewed issues corrected; scoped checks passed.**

| Finding                                  | Implemented correction                                                                                                                                                                                   |
| ---------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Stringly typed ingestion result          | Shared explicit numeric `IngestionReceiptDisposition` and REST/gRPC adapters own the classification. REST v1's existing string tokens and schema stay compatible; unknown receipt tokens remain invalid. |
| Fixed initialization deadline            | Validated `Backend:InitializationTimeout` owns the startup budget; appsettings and Compose expose the existing one-minute default.                                                                       |
| Fixed SQL retry count                    | Validated `Backend:SqlRetryCount` owns the retry budget, read by runtime registration and the EF design-time factory; zero disables execution retries.                                                   |
| Embedded client timeouts/reconnect delay | Both Angular build environments own named logout, reconnect and push-registration timing values; services consume those settings.                                                                        |
| Duplicated metric status/priority labels | Metric cards use generated enums and the existing client label mapping.                                                                                                                                  |
| Duplicated token-recovery attempt budget | Both transports use `MachineTokenCache.MaximumAuthenticationAttempts`.                                                                                                                                   |
| Duplicated named HTTP client             | Registration and REST delivery use `AgentAuthenticationRegistration.BackendClientName`.                                                                                                                  |

Verification: the Release solution non-integration run passed **254 tests** (98 Agent, 156 Backend),
including receipt wire/round-trip/unknown-value tests and options validation. After adding the final
design-time override regression, the focused BackendOptions run passed **18 tests**, proving that
the configured value reaches the SQL execution strategy. The real-SQL `SqlPersistenceTests`
selection passed **10 tests** against disposable fixture databases. No shared service was stopped.
The first build exposed an overload ambiguity with existing target-typed constructors; the new
receipt mapping was given a distinct name instead of changing existing test expectations.

`npm run verify --prefix client` passed strict lint, typecheck, **73 tests** and production build;
final post-format lint also passed. Native `dotnet format --verify-no-changes --no-restore`, Compose
configuration, custom Compose override forwarding, Git whitespace and documentation integrity checks
passed. The latter checked 45 Markdown files, 696 local links and 94 SVGs. Existing host tests compare
emitted OpenAPI with the checked-in snapshot, confirming no REST schema/SDK regeneration is needed.
No persistence model change or migration is involved. No live browser/provider, sustained outage,
deployment or fully exited-browser acceptance was performed in this correction pass. Current guides
describe the new configuration and compatibility boundary without embedding this run history.

### Seven standards-review fixes — 3 December 2026

**Status: seven code corrections implemented; targeted regressions passed.**

| Finding                             | Correction                                                                                                                                                                                       | Scoped verification                                                                                                                                                                                                                                           |
| ----------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| QR-01 / SQL retry exhaustion        | Outbox, push-delivery and presence storage loops catch `RetryLimitExceededException` alongside SQL/update failures; unrelated exceptions remain visible and shutdown cancellation remains intact | Three `WorkerRecoveryTests` cases inject exhaustion at the native EF command boundary, then observe successful real-SQL polling while each worker stays alive                                                                                                 |
| QR-02 / enrollment-revocation race  | Revocation now uses an execution-strategy-owned serializable transaction across binding revocation, eligibility and disabling, matching enrollment isolation                                     | Controlled SQL eligibility/disable window blocks competing enrollment until cancellation; retry after cleanup restores the eligible binding. A second test lets normal simultaneous cleanup/enrollment both complete. Existing session/binding/API cases pass |
| QR-03 / dialog version and lifetime | Capture target ID/version before opening assignment/reassignment or Close/Cancel dialogs. Bind pending confirmation subscriptions to component destruction and guard submission                  | DOM component cases replace inputs during confirmation and destroy owners before resolution for all four actions; commands retain the original target/version or do not run                                                                                   |
| QR-04 / newer comment draft         | Clear a successful draft only when it still equals the submitted text                                                                                                                            | Deferred-result DOM/Signal Forms regression preserves a newer draft; ordinary success and rejected-draft checks remain passing                                                                                                                                |
| Whole-user identifier preallocation | Remove the all-users query; memoize notification/invalidation IDs on first actual recipient use in the operation-scoped `CommandIdentifiers` instance                                            | Unit test checks stable retry identities and distinct recipients/kinds; real workflow/concurrent replay tests pass                                                                                                                                            |
| Enum names in notification text     | Keep numeric `NotificationKind` as the contract vocabulary; use a generic update message instead of interpolating enum names                                                                     | Real multi-action SQL workflow asserts the generic notification message; existing client kind labels remain unchanged                                                                                                                                         |
| Implicit persisted/public enum IDs  | Explicitly assign existing member values in domain, live-message, notification/outbox, request and Agent audit vocabularies                                                                      | All **89 members across seven files** retain their committed numeric values; native EF `has-pending-model-changes` reports no changes for Backend and Agent                                                                                                   |

Commands/outcomes:

- `dotnet test FieldEventManagement.slnx -c Release --no-restore --filter 'Category!=Integration'`:
  **243 passed** (94 Agent, 149 Backend).
- SQL tests used the existing trusted `tcp:127.0.0.1,14333` connection through process environment
  and uniquely named disposable fixture databases. Worker recovery, controlled push concurrency,
  existing notification pipeline, push API and event workflow selection passed **28 tests**.
  After adding normal simultaneous enrollment and the generic-message assertion, the focused
  push-concurrency/event-workflow selection passed **11 tests**. No shared service was stopped.
- `npm test --prefix client -- --include=src/app/events/event-actions/event-actions.spec.ts`:
  **6 passed**, including final destruction/subscription checks. Client strict lint, app/tooling
  typecheck, production build and solution `dotnet format --verify-no-changes --no-restore` passed.
- Both pinned EF context model checks report **no pending model changes**. No migration or generated
  client modification is required because numeric contracts and schema did not change.
- Final documentation checks passed: Prettier across nine owning Markdown files, 224 local links
  and anchors, balanced fences and Git whitespace. All five edited SVGs rendered in headless Edge
  without external assets or out-of-canvas text; their rendered layouts were visually inspected.

The first full client run reported **75 passed, 1 failed** in the user's concurrently edited
`push-preferences.spec.ts` (`turns push off through the store and follows the settled state`:
expected `aria-checked=true`, received `false`). That unrelated UI/test work was preserved; a fully
green client suite is not claimed. An early SQL test expectation was corrected after SqlClient
surfaced cancellation during SaveChanges as `DbUpdateException` wrapping `SqlException`; the test
still requires deadline cancellation and verifies the protected window and recovery. A concurrent
test build hit a Windows testhost file lock; rerunning sequentially with `--no-build` passed.

Verification does not establish sustained external SQL/host outage recovery, real native browser
unsubscribe races, physical notification delivery or every live interleaving. No new production
browser acceptance or deployment was performed. Existing user push-preferences/e2e changes remain
outside these corrections. The quality illustrations were initially labelled as historical failure paths; the documentation
separation pass below replaces them with current application flows.

### Documentation ownership separation — 3 December 2026

Guides, architecture and SVGs now describe current behavior/instructions rather than ongoing fixes.
The four quality illustrations show current worker recovery, serializable push coordination, reviewed
dialog targets and draft preservation; their editable Mermaid moves to architecture. The process
illustration belongs to documentation management. Original findings and verification remain in
`docs/QUALITY_REVIEW.md` and the fix section above; reusable lessons remain in error memory. Removed
guide links/narration duplicated those records, so no unique acceptance evidence was discarded.
Agent guidance explicitly enforces the same separation for future updates. This is documentation-only
work and does not establish additional application acceptance.

Verification: Prettier passed for 16 owning Markdown files; all 399 local links/anchors and code
fences passed. Five current-flow Mermaid sources rendered with the installed Mermaid CLI; their
SVGs passed XML, source/owner correspondence, text-bound and external-asset checks and visual Edge
inspection. The 92-SVG library scan found no stale pre-fix/open-finding labels. Git whitespace checks
passed. Application code and runtime state were not changed; application tests were not rerun.

### Whole-library documentation ownership audit — 3 December 2026

**Scope:** all 29 first-party guide/instruction Markdown files, all 92 SVGs and the five existing
history Markdown files. This includes root/client guides, architecture, database documentation,
the reusable QA plan, agent profiles, standards, adapters, checklists and every diagram gallery.
Dependency/build/generated test artifacts are outside the maintained documentation inventory.

The audit found two remaining stale claims: the `PushSessionBindings` explanation in
`docs/DATABASE.md` and its table SVG described the enrollment/logout race as open. Current
`PushSubscriptions` source uses execution-strategy-owned serializable transactions. Both
explanations now describe that coordination and the committed-snapshot limit on unsubscribe
decisions. The original race, fix evidence and prevention lesson already exist in the quality
review, the seven-fix record above and error memory; they were not duplicated or discarded.

The SQL examples' earlier statement that they had not been executed as acceptance checks is retained
in this record. Their guide text now explains purpose and read-only operating permissions. No SQL
example was executed during this audit. Runtime logging configuration and diagnostic commands,
business audit history, migration history, current support limits and clearly labelled conceptual
alternatives/future designs remain in guides because they explain the application and its operation.

Validation: all 573 local links/anchors and Markdown fences passed across all 34 Markdown files;
all 92 SVGs passed XML, accessible-title/description, external-asset and misplaced-history-marker
checks. Prettier passed for all 34 Markdown files after formatting the client diagram gallery and
the current changelog. The changed table SVG rendered in headless Edge with no out-of-canvas text;
its caption and source footer remain separated, and its screenshot passed visual inspection. Git
whitespace checks passed. No remaining misplaced fix/run history was found in the audited guides
and SVGs. This is a documentation ownership/content audit, not a fresh code correctness audit or
runtime acceptance run; no application tests were rerun.

### Reusable project skills — 3 December 2026

Added six instruction-only skills under `.agents/skills`: `helmas-docs-sync`, `helmas-api-contract`,
`helmas-ef-change`, `helmas-durable-flow`, `helmas-playwright-qa` and `helmas-push-diagnostics`.
Selection follows recurring project workflows and existing failure-prevention lessons. Broad
language tutorials and a second standards-review procedure were omitted because canonical standards
and reviewer profiles already own that guidance. AGENTS.md owns the invocation catalog and links
the official OpenAI, VS Code and Agent Skills authoring references.

The bundled initializer produced standard SKILL.md files and `agents/openai.yaml` UI metadata.
Descriptions distinguish concrete triggers from unrelated work; skill bodies load existing owners
and native tooling rather than duplicate policy, case matrices or custom runners. Default implicit
selection remains enabled. No agents were spawned, and no application QA, schema migration,
contract generation or provider-delivery workflow was executed by creating these skills.

Verification: all six skills passed the bundled `quick_validate.py`; name/folder matching, UI
metadata, default invocation policy, all 61 local links/anchors, fences and Prettier checks passed.
Descriptions were reviewed for positive task routing and exclusions such as styling-only changes,
database reads without schema changes and baseline QA without fault/provider expansion. This is
authoring/structural validation, not an independent agent execution of each workflow. The system
Python lacked PyYAML, so the validator dependency was installed only under ignored
`artifacts/skill-validation/python`; application manifests and global Python packages were unchanged.

Skill-to-agent integration: all eight `.github/agents/*.agent.md` profiles now link only relevant
skills at their task boundaries. Review roles use analysis portions, QA Planner uses planning and
tester handoff portions, and documentation/testing roles use the corresponding authorized workflow.
AGENTS.md explains role precedence and non-recursive references. All 92 local links across the eight
profiles and AGENTS.md passed; selectable-profile YAML, tool lists and the updater delegation
allowlist are unchanged. Prettier and Git whitespace checks passed. No agents or live workflows were
launched to make these instruction changes.

### Offline bonus documentation — 3 December 2026

**Status: theoretical design expanded; offline runtime remains unimplemented.**

The [owning architecture section](ARCHITECTURE.md#offline-technician-synchronization--future-design)
now names the exact assigned-event summaries/details, downloaded history/comments, reference labels
and synchronization metadata proposed for local storage. It separates snapshots from pending
overlays, limits the initial offline actions to current technician permissions, and explains
dependency ordering and unchanged replay after an uncertain result. Privacy, reauthentication,
partial coverage, storage failures, explicit conflicts/access loss and future acceptance cases are
documented as proposed behavior. The SVG and editable Mermaid source describe the same future flow.
This documentation change adds no IndexedDB store, action queue, synchronization code or runtime
acceptance claim.

Verification for this documentation change: cached fields were checked against generated contracts
and offline action eligibility against current domain permissions; Markdown formatting, local
links/anchors and fences passed. The replacement SVG passed XML/text-bound/external-asset checks and
was rendered in Edge for visual review. Application tests were not needed or rerun for this
documentation-only change; none of these checks establishes offline runtime acceptance.

The technical follow-up adds two companion SVGs under the same architecture owner: pinned
package/code ownership and command/recovery integration through the generated SDK, OIDC, command
service and SQL receipt/commit path. Dashed panels mark proposed browser persistence and sync work;
the Agent is explicitly ingestion-only. Both editable Mermaid sources rendered successfully with
the cached official CLI **12.2.0**. The native SVGs passed XML, text-bound and external-asset checks
and were visually reviewed in Edge; diagram indexes now cover **92 SVGs**, including **22** in the
architecture group. This follow-up changes documentation/assets only.

### Technician dashboard event rows — 3 December 2026

**Status: implemented; row interaction and live assignment changes verified.**

The dispatcher Technicians page now exposes **Show events / Hide events** in each technician row.
One row expands at a time into an active-assignment list with event-detail links, status, priority,
empty/loading/error states, retry and bounded server paging. The child reuses `EventStore` with the
generated `EventStatusFilter.Active` and the technician ID, matching the non-terminal workload scope.
No Backend endpoint, contract, schema or authorization change was needed. Collapsing, switching
technicians and changing technician pages destroy the child and cancel its pending reads; live
invalidations reconcile both counts and assignments.

`npm test --prefix client` passed **67 tests across 20 files**, including four new dashboard tests
covering lazy scoped loading, navigation links, paging, live invalidation/session cleanup,
switch/collapse cancellation and error recovery. A paging regression exposed an input effect tracking
internal store reads; the fix uses Angular `untracked` around the store call so pagination cannot
reset the input filter. Strict lint and app/tooling typecheck passed. `docker compose build client`
passed against the workspace after the user's stylesheet became available; their event-history work
was not edited.

`technician-dashboard.spec.ts --workers=1` passed **1 production browser test** against the existing
local stack: expand the row, open its event detail, reconcile reassignment out of the old row and into
the new one, render at a 390-pixel viewport, remove the cancelled event through live invalidation,
and collapse the row. The first browser attempt stopped at an ambiguous test-only technician name
substring selector; using an exact name prefix resolved it without changing application behavior.
Desktop/mobile visual review then found cramped narrow-screen column wrapping. The final CSS keeps
table columns readable inside horizontal scrolling and removes inherited bold weight from the
expanded panel. The mobile shell's flex child now fills its available width so the scrollable table
cannot expand the whole page. The production build, lint and browser test passed again after these
corrections; final mobile geometry measured a 390-pixel document within a 390-pixel viewport.

### Event-specific notification destinations — 3 December 2026

**Status: implemented; event destination verified through real provider receipt and browser login.**

The push sender now takes the recipient notification's event ID from durable storage and targets
`/events/{eventId}`. The public landing route preserves that exact local UUID path through validated
OIDC state, then selects the signed-in user's dispatcher/technician detail route. Event access is
checked by the existing Backend reads. Notifications with no event ID retain `/notifications` and
the role inbox fallback; no schema change is required.

Verification: `PushPolicyTests` passed **29 tests** and SQL-backed `NotificationPipelineTests` passed
**12 tests**, covering ACK suppression, retries, revocation and lease recovery. The first SQL invocation
using `localhost` timed out during connection setup; rerunning with the documented
`tcp:127.0.0.1,14333` endpoint passed without weakening TLS. Client component tests passed **60 tests across
18 files**, including allowlisted/malformed/foreign callback state and signed-out/role-specific
landing behavior. Client lint passed. The production browser command
`notifications.spec.ts --grep 'event notification destinations|@provider' --workers=1` passed
**2 tests**: a fresh signed-out dispatcher reached the exact event after login, a technician without
access saw the unavailable message without event content, and an actual encrypted provider
notification's payload target led through login to its matching event detail. The provider case
retained a blank Edge tab and does not establish physical OS clicks or fully exited-browser delivery.

The full workspace production build/typecheck encountered the user's unfinished, unrelated
`event-history` component referencing a missing stylesheet. At the user's request that work was left
untouched. An ignored snapshot of committed client source plus only this task's changes passed strict
app/tooling typecheck and the production Docker build; browser verification used that snapshot and
the rebuilt Backend on the existing local test stack.

The manual closed-browser test now asks the user to confirm the related event detail after a real
notification click. That physical-click/closed-browser acceptance was not rerun for this change.

### Fully exited Edge acceptance — 3 December 2026

The event-destination change above updates future physical-click gates to require the related
event detail. The failed run recorded here used the earlier inbox destination and reached neither
destination because no Windows notification was observed.

**Status: test implemented; latest enrolled run failed Windows receipt; click acceptance remains unverified.**

The separate [closed-browser test](client/e2e/closed-browser-push.spec.ts) uses a retained isolated
profile, real foreground permission setup, process inventory before launch and before source
dispatch, a fresh event identity, and explicit human Windows-toast/click confirmations. Only after
those confirmations does it require the correlated inbox ACK and an authorized event read. The
existing [closed-tab provider test](client/e2e/notifications.spec.ts) keeps its distinct evidence
scope; shared login/source helpers were moved without changing their behavior.

The user closed Edge normally and process inspection confirmed **zero Edge processes and windows**.
Three desktop attempts reached the real permission/enrollment setup but could not proceed:
notification permission remained `default`, and no Backend subscription enrollment was observed. The
final attempt waited for the foreground user gesture rather than making the click through
automation. No fresh source event, Windows receipt or physical-click gate was reached in these
attempts. These are failed/pending acceptance attempts, not successful delivery evidence.

A later attempt exposed a real `denied` permission. The user changed this site's Notifications
setting to Allow in Edge; the next run observed persisted **`granted`** permission and successfully
enrolled with the Windows push provider. Run `c5cf458d-a031-4163-8298-285a25946ee9` recorded zero Edge
processes immediately before dispatch at **15:45:56.990 UTC / 17:45:56.990 Israel time** on
3 December 2026. Its fresh event was `01a23c95-7389-7fe1-93fc-3bd8cc85a60e`, with inbox notification
`01a23c95-738b-7d9e-aaf2-7e10cec8e814`.

Read-only SQL inspection found the isolated test subscription's delivery marked `Sent`, one
attempt, no error, at **15:46:00.762 UTC**. This records provider acceptance only. The user reported
no new toast and no entry in Windows Notification Center. The receipt gate timed out without a
confirmation marker, the inbox remained unacknowledged, and the physical-click gate was not reached.
Cleanup revoked only the test subscription (HTTP 200). This is a failed receipt test, not successful
fully exited-browser acceptance.

Read-only Windows checks found the system/user push services running, global `ToastEnabled=1`,
and no configured Edge `ForceBuiltInPushMessagingClient` policy. The enabled
`Microsoft-Windows-PushNotification-Platform/Operational` and `Microsoft-Windows-TWinUI/Operational`
logs contained no event attributable to this notification in the send/observation window. These
checks do not establish effective site presentation settings or a platform root cause. A comparison
using a normal Edge launch without Playwright is still needed to distinguish the retained automation
profile/launch from Windows delivery or activation behavior; no application fix is established yet.

Strict lint/type checks and client unit/component tests passed during implementation; the client
suite reported **48 tests across 17 files**. Test discovery includes the new manual case and the
three existing notification cases. The
[Application setup procedure](APPLICATION_SETUP.md#fully-exited-edge-acceptance-on-windows) describes how to perform the
permission and human-observation steps. Runtime push policy, the five-minute TTL and session
eligibility were not changed. The only browser setting changed was the site's notification permission,
which the user explicitly set to Allow; no Windows policy or user data was changed.

The existing real-provider closed-tab case was rerun separately with the extracted helpers:
`notifications.spec.ts --grep '@provider' --workers=1` passed **1 test**. It still keeps a blank
Edge tab alive, so this verifies transport/helper regression only and does not close the fully
exited-browser acceptance gap.

The retained profile remains ignored/local. Final test metadata uses Playwright's normal output
directory and excludes bearer tokens, credentials and endpoint capabilities. No force-kill,
background-mode policy change, commit or deployment was performed.

Post-implementation follow-up: [quality review — four deferred findings](docs/QUALITY_REVIEW.md).
The later fix pass above records their current corrections; prior phase results remain historical evidence.

| ID  | Decision                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| --- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| D01 | .NET 10 LTS / C# 14, Carter 10 family on native Minimal APIs, one backend assembly with vertical slices; no generic Core, Clean Architecture project hierarchy, MediatR, generic repositories or custom Unit of Work.                                                                                                                                                                                                                               |
| D02 | SQL Server, EF Core 10, direct scoped DbContext in handlers; FluentValidation for input and pure domain invariants for business rules.                                                                                                                                                                                                                                                                                                              |
| D03 | Demo: standard checked-in EF migrations, applied at startup when explicitly enabled; no separate migrator project. Production: reviewed SQL or EF migration bundle. This intentionally simplifies the previously selected separate executable.                                                                                                                                                                                                      |
| D04 | Independent .NET Agent, REST external ingress implemented; MQTT and RabbitMQ ingress skeletons only. SQLite durable queue; bounded Channel wakeups, hosted delivery worker, bounded parallelism.                                                                                                                                                                                                                                                    |
| D05 | Both unary gRPC and REST internal transports implemented; select one per deployment by configuration. Same normalized contract, common backend handler, stable identity and outcome semantics. No automatic dual publishing or transport-dependent business logic.                                                                                                                                                                                  |
| D06 | Retry with backoff/jitter, durable dead letters and authenticated manual replay. At-least-once delivery and idempotent persistence.                                                                                                                                                                                                                                                                                                                 |
| D07 | ASP.NET Core Identity + embedded OpenIddict issue real JWT access tokens through authorization code + PKCE, rotating refresh tokens and Agent client credentials. No additional identity service.                                                                                                                                                                                                                                                   |
| D08 | Stateless state machine; explicit triggers, synchronous domain rules, SQL rowversion, transactional audit history and outbox.                                                                                                                                                                                                                                                                                                                       |
| D09 | SignalR for connected users, persistent inbox, acknowledgement-based Web Push fallback, Angular service worker; presence registry in memory for a single API instance.                                                                                                                                                                                                                                                                              |
| D10 | Angular 22; Angular Material/CDK 22, Bootstrap grid-only layout, AG Grid Community, native signals + RxJS and Signal Forms throughout the application. Grid filters/sorting operate on loaded server pages. English, light/dark, responsive design.                                                                                                                                                                                                 |
| D11 | Docker Compose and native debug; RabbitMQ and Mosquitto as optional future-adapter profile, not runtime dependencies of working flow. ILogger structured logging and health checks.                                                                                                                                                                                                                                                                 |
| D12 | Unit + real SQL Server/SQLite integration + Playwright E2E + restart/retry/security tests. No offline technician implementation; high-level design only.                                                                                                                                                                                                                                                                                            |
| D13 | Two application projects under `server/`: `FieldEventManagement.Backend` and `FieldEventManagement.Agent`. Independent root `client/` Angular SPA named `field-event-management-client`, with no .NET project or solution membership. Separate HTTPS static web server (Nginx in Compose), direct REST Web API and SignalR calls to Backend with configured API origin; OIDC on Backend. Git, guidance and repository-wide metadata remain at root. |
| D14 | One fixed public issuer identifier (`https://localhost:5001/` for demo), with explicit public/native and internal HTTPS endpoint routes to the same Backend. Container localhost is not the host API. Agent uses its configured internal Backend endpoint; actual Phase 2 issuance/validation must preserve the public issuer. Architecture decision 17 records the routing correction and alternatives.                                            |

**Implemented scope decisions beyond the assignment minimum:** OpenIddict in the API; Angular
sign-in and header sign-out backed by Identity account APIs; 10-minute access tokens, 7-day absolute
session; two initial technician accounts; minimal available-event summaries, dispatcher approval of
claims; reassignment preserves lifecycle state; dispatcher alone closes/cancels; event comments are
append-only. The architecture owns the exact policy and limitations.

**Implementation priorities:** P0 mandatory flow; P1 selected reliability/security and complete
workflows; P2 polish, documentation and optional adapter skeletons. P0 must remain demonstrable even
if a later feature is unfinished. Do not invent external broker implementations or offline
functionality. Do not mark a feature complete based only on stubs, compilation or mocked delivery.

### Implementation status

**Legend:** ✅ implemented and checked in the stated scope; ❌ pending or only partially
implemented; ◇ optional/deferred follow-up, not a completion blocker. A whole phase/gate stays ❌
until every required part passes. Selected design decisions below are targets, not completion
evidence.

| Status | Capability                                                             | Evidence / remaining scope                                                                                                                                                                                                 |
| ------ | ---------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| ✅     | Repository layout, global .NET 10 SDK pin and independent hosts/client | Two application projects under server/, Angular under client/; build metadata and Git/guidance remain at root                                                                                                              |
| ✅     | Roslyn checks run directly in normal project builds                    | SDK analyzers, code style and warnings-as-errors inherited from Directory.Build.props; no PowerShell lint runner                                                                                                           |
| ✅     | Strict Angular lint/type checks and CI configuration                   | Normal npm lint/typecheck/test/build commands; no standalone lint-probe script; remote CI execution is not claimed                                                                                                         |
| ✅     | Development/production configuration files                             | Angular typed environments/file replacements; both .NET hosts have appsettings.json plus Development/Production overrides; secrets stay external                                                                           |
| ✅     | TLS Compose infrastructure and approved local CA trust                 | Browser/SQL HTTPS checks verified; native host and later identity/hub paths remain separate gates                                                                                                                          |
| ✅     | Unit tests and real bootstrap transport/configuration checks           | .NET test projects own backend/Agent integration checks; Angular unit tests and Playwright own client/browser checks                                                                                                       |
| ✅     | Service-worker updates and cache headers                               | User-confirmed reload, real two-version browser test, no private API data cache, no-store manifest/worker/index responses                                                                                                  |
| ✅     | Phase 0 task 2 package compatibility checks                            | Real OpenIddict discovery/issuance/validation, Carter HTTP validation, Stateless graph and generated Angular SDK compilation/HTTP/reproducibility checks; details in section 6.3                                           |
| ✅     | Phase 0 environment, diagnostics and configuration acceptance          | Clean-source Windows/Linux checks, native and Compose TLS, expired/wrong-host/untrusted rejection, SQL/volume persistence, non-root ownership, startup failures, correlation/redaction and outage diagnostics; section 6.4 |
| ✅     | Domain persistence, migrations and event state machine                 | Phase 1 SQL/SQLite migrations, safe startup/seeding, domain matrix and real provider tests; section 6.5                                                                                                                    |
| ✅     | Human/machine/source authentication and authorization                  | Phase 2 issuer, Angular UI, session, source and live transport verification; section 6.6                                                                                                                                   |
| ✅     | Durable Agent ingestion, retries and delivery                          | Phase 3; scoped evidence in section 6.7                                                                                                                                                                                    |
| ✅     | Backend ingestion and required live event flow                         | Phase 4; scoped evidence in section 6.8                                                                                                                                                                                    |
| ✅     | Dispatcher/technician business workflows                               | Phase 5; verification in section 6.9                                                                                                                                                                                       |
| ✅     | Durable ACK/push delivery and multi-tab presence code                  | Phase 6 implementation and scoped verification in section 6.10; dispatcher and technician Windows receipt/click ✅                                                                                                         |
| ✅     | Complete feature UI, failure matrix and final handoff                  | Phases 7–8 complete; scoped production, clean-checkout, failure and handoff evidence in sections 6.11–6.12                                                                                                                 |
| ❌     | Offline application runtime                                            | Phase 9 is proposed and not started; IndexedDB snapshots, local actions and foreground synchronization are not implemented. See the [dedicated plan](OFFLINE_IMPLEMENTATION_PLAN.md).                                      |
| ◇      | Hosted GitHub CI execution                                             | Optional later by user decision; workflow validated locally, no remote configured, no hosted execution claimed                                                                                                             |

### Review fixes and owning phases

| Finding                                               | Priority | Required correction / owner                                                                                                                  |
| ----------------------------------------------------- | -------- | -------------------------------------------------------------------------------------------------------------------------------------------- |
| Uncertain business-command commits and lost responses | High     | Phase 1 receipt schema; Phase 5 operation-ID replay and commit verification; A23                                                             |
| Phase gates require later functionality               | High     | Phase 0 is connectivity/spikes only; Phase 2 owns auth acceptance; Phase 4 owns minimum reads/client generation/SignalR before P0 acceptance |
| ACK can race send bookkeeping                         | High     | Phase 6 commits ACK eligibility before send and preserves early ACK; A24                                                                     |
| Payload canonicalization underspecified               | Medium   | Phase 3 implements architecture v1 rules and shared REST/protobuf test vectors; A25                                                          |
| Available lists can retain assigned/cancelled items   | Medium   | Phase 5 implements generic membership/summary invalidation and tests; A26                                                                    |
| Push logout has no session binding contract           | Medium   | Phases 1–2 define schema and validated session identity; Phase 6 implements lifecycle; A27                                                   |
| Dashboard totals could use only one page              | Medium   | Phase 5 implements server aggregates with explicit filter/snapshot semantics; A28                                                            |
| Capacity and retention boundaries are untestable      | Medium   | Phase 0 selects validated options; Phase 3 implements atomic admission and retained dedup receipts; A29                                      |

The architecture owns the detailed contracts. This table tracks execution rather than duplicating
those policies. These are the original phase-planning corrections; scoped implementation evidence
appears in sections 6.2–6.12. They are separate from the later quality review and its fix verification.

## 2. Execution protocol for coding agents

- Read both documents and the original assignment before changing code. Treat the architecture as
  the business/technical contract; record any conflict or proposed change as an ADR, do not silently
  reinterpret it.
- Work one phase at a time. Begin by inspecting the repository and installed SDKs; preserve existing
  user files and changes. Use stable packages only, no speculative APIs, no unnecessary dependency.
  Pin exact versions in `global.json`, `Directory.Packages.props`, tool manifest,
  `package-lock.json` and container tags/digests as practical.
- Before introducing a package, verify official compatibility, license, stable version and minimal
  real integration. Use known library APIs, not generated guesses. In particular, verify
  Carter/FluentValidation integration, OpenIddict token rotation and signal forms with Material, Web
  Push package, and OpenAPI generator release (not just main branch).
- Keep endpoints thin and feature-local; DTOs separate from EF entities; no direct persistence calls
  from hubs or transports. Use `CancellationToken` throughout supported I/O, `TimeProvider`, typed
  results, standardized ProblemDetails. Map REST and gRPC errors explicitly. Synchronous pure rules
  stay synchronous.
- Never parallelize access to one DbContext. Every concurrent message owns a scope/context. No
  `.Result`, `.Wait()`, `async void` (except unavoidable framework event handlers), fire-and-forget
  I/O, unbounded Task.WhenAll or Task.Run wrappers around database/network calls.
- Use `BackgroundService`, `PeriodicTimer`/cancellable delays and bounded channels. Observe worker
  failures, handle cancellation, use small transactions and no network calls inside transactions.
  SQLite provider calls are synchronous underneath; do not pretend otherwise.
- Tests use real DB providers for transactions, unique indexes, migrations and concurrency. No EF
  InMemory as a substitute. Inject time/transport failure, not database invariants. Keep tests
  deterministic; avoid arbitrary sleeps in assertions.
- Do not expose secrets, tokens, push endpoint capability URLs, or user event contents in logs.
  Never bypass TLS validation for convenience; local certificate setup is explicit. No production
  secrets or real personal information in fixtures.
- After each phase: build affected projects, execute relevant tests, record commands/results and
  limitations in a progress file, review diff for architecture/security regressions, update
  README/ADR. Make small logical commits only when authorized. Do not claim tests ran unless
  executed. Keep a record of AI suggestions adopted/changed/rejected and human review.

## 3. Repository layout

```text
Helmas/
├── server/
│   ├── FieldEventManagement.Backend/
│   │   ├── Authentication/          Identity, OIDC, session and policy owners
│   │   ├── Domain/Events/           Lifecycle, history and comments
│   │   ├── Features/                Events, Workflow, Ingestion, Outbox, Push, Realtime, Health
│   │   ├── Infrastructure/          Options, OpenAPI, health and safe errors
│   │   └── Persistence/             SQL context, entities, configurations, migrations and seeding
│   ├── FieldEventManagement.Agent/
│   │   ├── Authentication/          Source keys and machine credentials
│   │   ├── Sources/Rest/            Authenticated event admission endpoints
│   │   ├── Sources/Brokers/         Mapping/options skeletons only
│   │   ├── Ingestion/               Canonical durable admission and capacity
│   │   ├── Delivery/                Selected REST/gRPC, retry and forwarding worker
│   │   ├── Persistence/             SQLite queue, receipts, leases and migrations
│   │   └── Operations/              Queue diagnostics, cleanup and replay
│   └── contracts/                   Linked DTO/canonicalizer source, protobuf and OpenAPI
├── client/                          Independent Angular CLI/npm workspace
│   ├── src/app/
│   │   ├── api/generated/           Generated REST client
│   │   ├── authentication/          Account UI, guards, OAuth and memory storage
│   │   ├── events/                  Role routes, grids, stores, details and workflow UI
│   │   ├── notifications/           Push preferences and notification landing
│   │   └── infrastructure/          Shared client limits, theme and app updates
│   └── e2e/                         Production-stack Playwright scenarios
├── tests/                           Independent Backend and Agent test projects
├── docs/                            Dependency inventory, open quality review and SVG diagrams
├── scripts/                         Existing source-event simulator
├── brokers/                         Optional broker configuration
├── .github/                         Standards, review guides, memory, CI and changelog
├── FieldEventManagement.slnx         .NET application and test projects
├── ARCHITECTURE.md                   Canonical design and decisions
├── IMPLEMENTATION_PLAN.md            Execution records and current follow-up status
├── APPLICATION_SETUP.md                         Setup, commands and operational acceptance
└── compose.yaml                     Standard local service orchestration
```

**Project boundaries:** root `FieldEventManagement.slnx` contains the two application projects and
host-specific .NET test projects.
`server/FieldEventManagement.Backend/FieldEventManagement.Backend.csproj` and
`server/FieldEventManagement.Agent/FieldEventManagement.Agent.csproj` are separate executables, each
with its own Program.cs, configuration, launch settings, Dockerfile and process/container. Neither
references the other. `server/contracts/` owns shared wire DTO/canonicalizer source and protobuf
definitions, explicitly linked/generated into both hosts; it has no `.csproj` and is not a third
application project. Keep Backend/Agent tests in separate host-specific projects under root
`tests/`, each referencing only its own host.

The root `client/` is an independent Angular CLI/npm workspace named `field-event-management-client`
(both angular.json project ID and package.json name), displayed as **Field Event Management**, with
application code directly at `client/src/app/`. It has its own build, tests, dependency lock and
deployment. No `.esproj`, MSBuild SPA integration, `SpaProxy`, `ClientApp`, backend static Angular
hosting or copy of Angular dist into API publish output. Build and start independently; the SPA uses
only network contracts, not .NET project references.

**Root ownership:** keep `.git/`, `.github/`, `.codex/`, AGENTS.md, the existing assignment/planning
documents, solution/build metadata, Compose, repository scripts, tests and supplementary docs at
root. No file moves or application scaffolding are part of this documentation update. Server Docker
builds use root context and the relevant `server/.../Dockerfile`; client Docker builds use `client/`
context. Update CI, scripts, OpenAPI export, migration commands and documentation consistently with
these paths.

A slice normally contains `Endpoint.cs`, `Request.cs`, `Response.cs`, `Validator.cs`, `Handler.cs`;
omit empty or redundant files. Simple reads may query directly in endpoints. Create reusable
interfaces for external I/O or genuinely variable transports, not every class. `server/contracts/`
contains integration source and protobuf definitions only, not a shared domain/Core layer; frontend
client generation is independent.

**Native command paths (run hosts in separate terminals after setup):**

```powershell
# From repository root: build the .NET solution.
dotnet build FieldEventManagement.slnx

# From repository root, in the Backend terminal.
dotnet run --project server/FieldEventManagement.Backend/FieldEventManagement.Backend.csproj

# From repository root, in the Agent terminal.
dotnet run --project server/FieldEventManagement.Agent/FieldEventManagement.Agent.csproj

# From repository root, in the Angular terminal.
cd client
npm ci
npm start
```

Phase 0 verifies the two application project paths, independent launches, Angular project/package
name, root-owned metadata and absence of frontend solution/MSBuild integration. Test projects are
verification infrastructure, not extra application projects. Commands above are targets for
implementation, not executed evidence.

## 4. Package and infrastructure checklist

| Layer         | Starting candidates / compatibility gate                                                                                                                                                                                                                                                                    |
| ------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| API           | Carter 10.x; FluentValidation + DI extensions; EF Core 10 SQL Server/Design; Identity EF; Stateless; Grpc.AspNetCore; native OpenAPI, Scalar optional; OpenIddict ASP.NET Core/EF Core 7.x compatible with .NET 10.                                                                                         |
| Agent         | Carter; EF Core 10 Sqlite/Design; Grpc.Net.ClientFactory; Google.Protobuf / Grpc.Tools; Microsoft.Extensions.Http.Resilience (explicit retry policy, avoid retry multiplication); no broker packages required for stubs.                                                                                    |
| Push          | Established Web Push .NET sender library (candidate `WebPush`); verify license, maintained release, VAPID, encryption, cancellation/timeout and HTTP response handling. If inadequate, select verified maintained alternative and document. Do not implement cryptography.                                  |
| Angular       | Angular CLI/core/forms/router/service-worker/material/CDK 22.x aligned; RxJS supported by Angular; @microsoft/signalr; ag-grid-angular + ag-grid-community aligned; Bootstrap 5; angular-oauth2-oidc 22.x candidate; stable OpenAPI Generator TypeScript Angular release supporting 22; Vitest, Playwright. |
| Tests         | xUnit, ASP.NET Core WebApplicationFactory or real Kestrel as needed, Testcontainers SQL Server, temp SQLite files, Playwright via npm.                                                                                                                                                                      |
| ✅ Containers | SQL Server Developer edition for demo/test (license/host compatibility check), API, Agent, independent `client` static web server. Optional Compose profile `future-brokers`: RabbitMQ, Mosquitto. Named SQL and SQLite volumes.                                                                            |

Use official docs linked in the companion document. Exact resolved versions and actual build
compatibility must be recorded during Phase 0; no unverified package is an established dependency
yet.

## 5. Ordered implementation phases

### ✅ Phase 0 — Bootstrap and compatibility gate (P0)

This phase proves package compatibility and infrastructure connectivity, not working application
authentication, domain reads or business notifications. Use disposable spike endpoints/fixtures
where needed; label their results separately from functional acceptance and remove them after
verification. Later phases must pass their own real application gates.

**Tasks**

1. ✅ Create root `FieldEventManagement.slnx` with exactly two application projects at
   `server/FieldEventManagement.Backend/` and `server/FieldEventManagement.Agent/`, plus
   host-specific test projects under root `tests/` covering unit/integration suites. Add shared
   linked wire source/protobuf at `server/contracts/`, without a Contracts project. Independently
   scaffold the Angular standalone workspace directly in root `client/`, with project/package name
   `field-event-management-client` and display title Field Event Management (not added to the .NET
   solution). Keep root metadata/guidance in place. Add central version management and
   lockfiles/tool manifest; enable nullable, analyzers, warnings policy and strict
   TypeScript/templates.
2. ✅ Verify package versions and licenses; compile small Carter, gRPC, Stateless, OpenIddict,
   Material + Signal Forms, AG Grid, generated client and service worker spikes. Remove spike code
   once verified. Use native Signal Forms and verify Material control compatibility against the
   pinned packages. Completed for the currently selected bootstrap surfaces; disposable generated
   source/test removed, reusable .NET compatibility regression tests retained (section 6.3). Later
   business schemas and additional controls need their own verification.
3. ✅ Create Compose for SQL Server, Agent, API and separate `client` Nginx static web server. Use
   independent HTTPS origins, e.g. `https://localhost:4200` (SPA), `https://localhost:5001`
   (API/OIDC), `https://localhost:5002` (Agent external REST). Configure API base URL, hub URL and
   OIDC authority in public client environment configuration (no secrets); use one fixed public
   issuer identifier with explicit public/internal HTTPS endpoint routing and validated
   DNS/certificate SANs (D14, architecture decision 17). Nginx serves only Angular assets and
   deep-link fallback, not API reverse proxying. Native debug: run API and Agent via separate
   `dotnet run --project` commands, and `cd client && npm ci && npm start` with trusted HTTPS
   Angular dev server. Generate trusted development certificates for browser/Agent/container
   hostnames, mount read-only; persist data and auth keys outside images. Provide `.env.example`,
   secret setup and native-debug launch profiles. Keep brokers in opt-in profile with TLS/ACL
   configuration documented.
4. ✅ Scaffold `/health/live` (process), `/health/ready` and Agent backlog/dependency diagnostics;
   prove database connectivity here and complete schema/backlog readiness when Phases 1 and 3
   provide those dependencies. Backend unavailable does not make durable Agent ingestion unready
   while local queue remains writable and within capacity. Add request/message correlation,
   structured logs and redaction. Select and record the required capacity/retention option values
   and units from the architecture; bind and validate them at startup without hidden fallback
   limits.
5. ✅ Prepare CI restore/build/test/lint and documented one-command demo target; avoid hardcoded
   credentials.

**Gate: ✅ Phase 0 foundation passed on 27 November 2026 (section 6.4)**
`dotnet build FieldEventManagement.slnx` and independent `cd client && npm ci && npm run build`
succeed; API, Agent and SPA start independently; browser direct HTTPS probe and CORS allow/deny
checks pass; SQL connectivity and mounted-volume persistence are verified using explicit fixtures;
trusted TLS REST and HTTP/2 gRPC probes connect; selected package spikes compile/run with recorded
scope; optional brokers are not needed; baseline CI green. Record package versions, validated
capacity settings and open issues. Real OIDC login/token lifecycle belongs to Phase 2, real event
SignalR delivery and domain-data restart recovery to Phase 4, and full notification fallback to
Phase 6.

**Required verification:** V00–V02 in section 6.1, with acceptance A30–A32. Dependency or
TLS/configuration failures stop work that relies on the failing prerequisite; independent tasks may
continue. No compatibility assumption is accepted solely because restore succeeded.

### ✅ Phase 1 — Persistence, migrations and domain (P0)

**Tasks**

1. ✅ Implement `AppDbContext : IdentityDbContext<...>` with Identity and OpenIddict schema plus
   event, history, comments, assignment requests, notification inbox, delivery/outbox,
   subscriptions, PushSessionBindings, CommandReceipts and source grants; use
   `IEntityTypeConfiguration<T>` per entity. Enforce the architecture's operation-receipt and
   binding uniqueness/ownership constraints. Receipt/result storage is minimal and does not bypass
   resource authorization.
2. ✅ Implement `AgentDbContext` separately using SQLite, local queue and unique source/external ID;
   no shared ORM entities. Include stored payload-byte count and retained deduplication
   receipt/tombstone data for admission and cleanup. Persist UTC timestamps consistently; use SQL
   Server `rowversion` on Events and concurrency controls for claims/leases. Match case-sensitive
   identifier comparison semantics across SQL Server and SQLite and test IDs differing only by case.
3. ✅ Add initial EF migrations in each owning project; review generated changes. Add design-time
   factories if startup needs config unavailable to CLI. Explicitly configure max lengths, FK delete
   restrictions, enum persistence and query indexes from architecture. Never mix `EnsureCreated` and
   migrations on the same DB.
4. ✅ Apply migrations before serving/starting workers in demo config; bounded readiness retry only
   for transient SQL connectivity; fail with clear error on migration/schema errors. Seed roles,
   users, OAuth clients, source grants and demo config idempotently using secrets. Never reset
   existing data at startup.
5. ✅ Implement `FieldEvent` and Stateless factory with explicit triggers, private setters,
   assignment/reassignment invariants, append-only history. Expose allowed triggers for UI after
   resource/role filtering. Keep state machine synchronous and free of network/persistence actions.
6. ✅ Unit tests for every state/trigger pair; role/ownership rules, reassignment invariants and
   timestamps. Integration tests for fresh migration, repeated startup, uniqueness, rowversion and
   atomic rollback. Generate Mermaid state graph from configuration and verify matches docs.

**Migration workflow (illustrative commands; paths/contexts must match actual repo):**

```bash
dotnet tool restore
dotnet ef migrations add InitialDomain --project server/FieldEventManagement.Backend --startup-project server/FieldEventManagement.Backend --context AppDbContext
dotnet ef migrations add InitialAgentPersistence --project server/FieldEventManagement.Agent --startup-project server/FieldEventManagement.Agent --context AgentDbContext
# Optional manual apply, rather than startup apply:
dotnet ef database update --project server/FieldEventManagement.Backend --context AppDbContext
```

Default `Database:ApplyMigrationsOnStartup=false`; enable only demo/development Compose and local
debug. Existing DBs must not be deleted to fix a failed migration. When disabled, provide manual CLI
instructions; readiness/startup reports schema mismatch. Agent local SQLite migration can remain a
startup responsibility when deployed independently, with backup/upgrade policy beyond demo. Future
SQL Server bundle:
`dotnet ef migrations bundle --project server/FieldEventManagement.Backend --context AppDbContext --output artifacts/field-events-migrate`
(platform-specific output). No custom migration tables or engine.

**Gate: ✅ passed Phase 1 acceptance** both DBs initialize/reinitialize correctly; legal transitions
and invalid transitions are tested; application starts only after usable schema; no production auto
migration by default.

### ✅ Phase 2 — Authentication and authorization (P0)

1. ✅ Configure Identity roles Dispatcher and Technician; disable public registration; seed demo
   accounts from secrets. Use Identity password hashing, lockout and a secure HttpOnly cookie for
   authorization-server login only. Angular owns sign-in and sign-out views; use CSRF-protected
   account APIs and OpenIddict authorization/token/end-session endpoints in the API host. No Razor
   pages or server-rendered UI. Passwords are submitted only to the Identity login API; no OAuth
   password grant.
2. ✅ Register SPA public OAuth client with exact client-origin redirect and post-logout URIs (e.g.
   `https://localhost:4200/auth/callback`), API-origin issuer, authorization code + PKCE (S256),
   state/nonce, offline_access/refresh permission. Issue signed JWT access token for API audience
   and opaque or protected refresh token handled by library; retain token storage, verify rolling
   rotation, replay behavior and absolute session limits. No password grant or custom JWT
   minting/rotation logic. Set short lifetimes and explicit claims destinations. Persist signing
   keys and Data Protection keys securely.
3. ✅ Register confidential Agent machine client, client credentials only with `events.ingest`
   scope; no human roles or refresh token. Fetch/cache token, renew before expiry; one refresh/token
   fetch in flight; authenticate both REST and gRPC. Source grant limits accepted SourceIds. Use
   proper issuer/audience/lifetime/signature validation. Standard JwtBearer or OpenIddict local
   validation, one consistent configuration; choose local validation if token format requires it.
   Signed JWT access token (not default Identity proprietary bearer token); document encryption
   choice.
4. ✅ Angular auth uses established OIDC library; keep access/refresh tokens in memory; use scoped
   temporary storage for redirect correlation only; on reload reestablish session via authorization
   redirect/SSO or prompt login. If compatibility needs a storage adapter, verify it; do not
   silently fall back to persistent token storage. Serialize refresh, reauthenticate if
   expired/reused. Restrict bearer interceptor to own API and hub; no tokens in logs or URLs except
   SignalR browser transport's required path-scoped query parameter. Logout clears stores, closes
   hub, revokes session/refresh token and unregisters local push subscription (best effort,
   server-side session cleanup). Short-lived access token revocation semantics documented.
5. ✅ External REST source authentication: provision high entropy per-source API key, store only
   digest, compare in constant time, derive SourceId from authenticated identity, check enabled
   state; rate/body-size limits. Future MQTT/AMQP credentials and broker ACLs map to same source
   identity model; stubs do not authenticate/receive live data.
6. ✅ Configure exact SPA-origin CORS on API REST, OpenID discovery/token endpoints as needed by the
   OIDC client, and SignalR negotiation; allow required methods and headers (Authorization,
   Content-Type) and credentials only where needed (SignalR transport/sticky-session configuration).
   Never wildcard origins with credentials. Check WebSocket Origin separately because CORS does not
   protect WebSocket upgrades. Angular hosts the account UI; OIDC authorization/end-session use
   top-level API navigation and credentialed account calls use CSRF validation. Restrict CSP
   connect-src to API HTTPS/WSS and other strictly required endpoints; do not use a dev proxy to
   hide CORS errors. Policies: default deny, human vs machine scopes, dispatcher vs technician,
   resource ownership checks in handlers, same for list/detail/history/comments/notification access.
   Authenticated but unrelated technician receives 404 for private event. Explicit minimal available
   summary exception. Hub joins groups by server-validated identity, no arbitrary group join.
   Restrict Swagger/Scalar to demo/development.

7. ✅ Establish the framework-backed human session/authorization identity used for
   PushSessionBindings. Verify claim provenance, refresh/reload behavior, absolute expiry and
   single-session revocation; never trust a client-provided session/device ID as authority. Build
   session eligibility/revocation integration here; actual subscription enrollment and push delivery
   remain Phase 6. Protected test endpoints verify role/resource policies before business endpoints
   exist.

**Gate: ✅ passed Phase 2 acceptance** valid human login, rotation and logout; expired/wrong
audience/wrong signature tokens rejected; source cannot spoof another ID; machine cannot use
protected human policy probes; ownership policy probes reject unrelated technicians; test refresh
reuse and validated session eligibility/revocation according to chosen library behavior. Real
business-endpoint and hub rejection tests run in Phases 4–6 when those surfaces exist.

**Required verification:** V03–V05 and A33–A36. Complete real identity-server/protected-probe tests
now; defer only the explicitly identified business/hub/push integrations to their owning phases.
Record the selected refresh-reuse behavior, absolute-session enforcement, session identity mapping
and access-token revocation limit before consumers depend on them.

### ✅ Phase 3 — Agent ingestion and durable forwarding (P0)

1. ✅ `POST /api/v1/source/events` with `X-Api-Key` and normalized request fields. Validate
   lengths/type/priority/location/UTC time, require stable external event ID. Implement the
   architecture's canonical payload v1 once in `server/contracts/`, including fixed JSON
   order/nulls, exact string/identifier semantics, accepted timestamp/coordinate precision and
   schema version. Select protobuf fields preserving the accepted decimal domain; verify shared
   positive/negative REST/protobuf hash vectors. Derive SourceId; persist generated UUIDv7 MessageId
   and payload in SQLite **before** returning HTTP 202. Same key+same fingerprint returns same
   receipt; same key+different payload -> 409. Resolve existing identities before capacity
   rejection, including retained tombstones. If DB/full/backlog limit -> 503, never false
   acknowledgement.
2. ✅ Queue row includes `Pending/Processing/Delivered/DeadLetter`, attempt count,
   `NextAttemptAtUtc`, lease owner/expiry, last error code, created/delivered timestamps, message ID
   and fingerprint. Use WAL, short transactions, busy timeout; claim a bounded batch atomically with
   conditional updates/transaction. Recover expired leases on restart. Do not hold SQLite
   transaction while calling backend.
3. ✅ Channel capacity 1 (coalescing wakeup); nonblocking TryWrite after commit; worker startup scan
   and periodic bounded fallback (e.g. 1s) and retry scheduling. Limit delivery parallelism (default
   4); each delivery context isolated. Worker claims only capacity it can process; deadlines shorter
   than lease, or renew lease. Conditional updates fence expired lease owners. Graceful cancellation
   leaves item recoverable. SQLite synchronous I/O caveat documented.
4. ✅ Implement `IEventTransport.DeliverAsync(envelope, ct)` in `GrpcEventTransport` and
   `RestEventTransport`. Select keyed DI/config `Grpc|Rest` at startup; invalid config fails fast.
   gRPC unary, deadline e.g. 5s; REST HttpClientFactory, equivalent timeout, both use same machine
   token provider. No dual sending and no automatic cross-transport fallback. Stable identity
   survives transport change on restart. Single durable retry layer; disable stacked automatic
   message retry.
5. ✅ Classify timeout/unavailable/429/5xx and temporary SQL failures as retryable; respect
   Retry-After where supplied; invalid input/conflicting payload permanent; auth/config errors pause
   or dead-letter with clear diagnostics, refresh once for expired machine token. Exponential
   backoff with jitter (e.g. base 1s cap 60s, max 20 attempts configurable). Dead-letter persists
   original data; authenticated operator replay resets scheduling and attempt budget, retains
   ID/fingerprint/history. No discard on exhaustion. Define finite capacity/backpressure and manual
   retention; preserve pending/dead-letter items.
6. ✅ Implement operations endpoints/CLI restricted to separate operator identity: queue summary,
   dead-letter listing (redacted), replay. Audit manual replay. Do not expose public unauthenticated
   admin endpoint. Implement atomic outstanding-count/payload-byte admission with insertion in one
   short SQLite write transaction, plus physical-storage/free-space watermarks. Include
   Pending/Processing/DeadLetter in outstanding capacity; expose measured counts/bytes and rejection
   reason. Cleanup only eligible delivered payload and retain identity/hash/original receipt
   tombstones for the demo lifetime; never delete outstanding work or assume deletion shrinks files.
   Replay/recovery moves existing work without adding another payload. Test configured boundaries
   with controlled capacities and injected storage failures.
7. ✅ Implement MQTT/AMQP skeletons: config types, mapping sample, documented ACK/QoS/ACL strategy,
   explicit not-implemented registration disabled; no pretend listener. Future brokers in optional
   profile; adapter tests verify mapping and no accidental startup.

**Gate: ✅ passed Phase 3 scoped acceptance (section 6.7)** against a controlled transport fixture,
source receives durable 202; reopen/restart Agent with queued work; recover leases; verify both
transport adapters' serialization/outcome mapping; duplicate sends retain one queue identity;
permanent invalid item dead-letters; replay retains ID; temporary failure retries; max concurrency
and atomic capacity boundaries enforced; canonical vectors pass; cleanup preserves duplicate
receipts. These are Agent/contract checks, not proof of real backend persistence. Real backend
restart/deduplication and both complete transport paths are Phase 4 acceptance once ingestion
exists.

### ✅ Phase 4 — Backend ingestion and mandatory live flow (P0)

1. ✅ Implement `EventIngestionService` accepting normalized internal contract, authenticated Agent
   identity and `CancellationToken`. REST `POST /api/v1/ingestion/events`; gRPC
   `Ingestion.SubmitEvent`. Both use same FluentValidation validator, source grant check, mapping,
   service result. No feature logic in protocol adapters.
2. ✅ Use unique `(SourceId, ExternalEventId)` and unique MessageId. Persist Event with New status,
   initial audit row (machine actor), inbox rows for active dispatchers, and outbox work atomically
   with single `SaveChangesAsync` when possible. On unique violation, use new clean context/read
   existing row and compare canonical fingerprint; return original event receipt on identical
   duplicate, conflict otherwise. Do not generate duplicate history or notifications. Only ACK after
   commit.
3. ✅ Implement authenticated SignalR `/hubs/events`, typed event messages and server-managed
   recipients. Minimal outbox worker claim/send/record with durable retry for NotificationDelivery
   and separate LiveInvalidation work; establish both work kinds now so Phase 5 mutations can update
   UIs even without a personal notification. Deliver dispatcher `EventCreated` update, persistent
   inbox entry and correlation ID. Complete ACK fallback, presence and per-subscription work in
   Phase 6; design tables now.
4. ✅ Implement the minimal authenticated dispatcher list/detail/history read endpoints required for
   this phase, including stable ordering, bounded paging and server authorization. Create the real
   OpenAPI export and pinned Angular client-generation pipeline now, with reproducibility check;
   Phase 7 extends and hardens it rather than introducing this prerequisite. Build Angular login and
   dispatcher shell; generated list client, EventStore signal, AG Grid Community with stable row ID,
   real-time connection and authoritative fetch/reconciliation; Material snackbar. No polling-only
   imitation of real-time. Basic event detail and New state history. Verify unauthorized
   hub/business requests and cross-origin real OIDC/SignalR behavior here.
5. ✅ Add source simulator script (`curl` or PowerShell) with stable ID, random title fixture and
   secret read from environment. Demonstrate REST external -> Agent SQLite -> selected gRPC/REST ->
   SQL -> dispatcher grid/snackbar without reload.

**Gate: ✅ passed scoped Phase 4 acceptance (section 6.8)** Playwright authenticates dispatcher and
sends event through external Agent endpoint, sees row and notification without manual refresh,
asserts SQL via API/integration; repeat using both internal transports, verify duplicate and outage
recovery. P0 checkpoint recorded in section 6.8; Git commit/tag remains user-controlled. No later
phase may regress it.

### ✅ Phase 5 — Complete dispatcher and technician workflows (P1)

1. ✅ Extend Phase 4 list/detail/history with role-specific filters, sort allowlist, paging and
   projection (`AsNoTracking`). Dispatcher can view all active/closed events and technician list
   with current assigned workload; technician lists/details only own events. Separate minimal
   available summary listing for claim requests. Implement dispatcher `GET /api/v1/events/summary`
   with server-computed aggregates and `asOfUtc` under the architecture's filter/snapshot contract;
   never derive global counts from one page. Return base64 rowversion/version;
   status/assign/priority operations use concurrency token. Server validates authorization and
   domain invariants, conflict -> 409 and UI refresh. Full live presence is Phase 6; use explicit
   unavailable state until then, not fabricated online/offline values.
2. ✅ Implement assign/reassign, status start/wait/resume/close/cancel, priority change and comment
   slices. Dispatcher assigns any enabled technician regardless of connection, reassigns active
   event preserving state, closes from InProgress, cancels any active state. Technician
   starts/waits/resumes own assigned event and comments; dispatcher can also operate active
   workflow. Use domain methods; persist event, history, notifications and outbox together.
   Reassignment sends generic removal notice to old tech and assignment notice to new tech; old tech
   loses access immediately. Comments are immutable, append-only. Every mutation checks current
   ownership, including concurrency races.
3. ✅ Implement claim request lifecycle Pending/Approved/Rejected/Withdrawn; unassigned New only,
   unique pending per technician+event; dispatcher approves atomically with assignment and rejects
   other pending requests; direct assignment also rejects pending requests; cancellation resolves
   requests. Recheck New state/rowversion in transaction. No double winner in race. Technician can
   withdraw own pending request. Avoid exposing description/location/other tech identities to
   available summary users.
4. ✅ Implement notification audience matrix in architecture, including generic available-list
   invalidation on assignment/approved claim, New-event cancellation and shareable summary changes
   for all authorized technicians. Persist history with actor, time, action, previous/next state,
   old/new assignee/priority where appropriate. Use consistent authorization on each path, including
   notification deep links. Carry client OperationId through each business command and implement
   CommandReceipts atomically with its history/inbox/outbox. Reuse the operation identity on retry,
   return the original safe authorized result, reject changed-input reuse and verify uncertain
   commits using a fresh context. Generate IDs outside retry delegates; do not emit duplicate
   notifications or reapply stale-version checks to completed replays. Retain receipts for the demo
   lifetime and test concurrent identical operations and loss of the successful response.
5. ✅ Implement dispatcher pages: metrics from the server summary contract (refresh with the grid,
   with explicit cross-request snapshot semantics), active events grid with sort/filter/page, event
   detail/history/comments, assignment dialog (online status informational once Phase 6 supplies
   presence), priority actions, requests panel, technicians list and workload. Technician:
   mobile-first assigned cards, details/history, permitted status actions, comments, available
   summary and requests, notification inbox. No mock business screens in final.
6. ✅ Implement route-level lazy loading, auth/role guards, route resolver or store loading/error
   states, confirmed dangerous actions and accessible controls. Use backend allowed actions for UX
   only; server remains authoritative. Version conflicts show error and refresh, no silent
   overwrite.

**Gate: ✅ passed — 27 November 2026; evidence in section 6.9.** two roles and at least two
technicians participate in real assignment -> work -> wait/resume -> comment -> reassign -> close;
old tech cannot access after reassignment; assignment to a disconnected technician succeeds; request
approval race yields one winner; history and UI update without manual reload, including changes with
no personal notification recipients and removal from other technicians' available lists. Include
cancel, priority and request reject/withdraw tests, mutation lost-response/uncertain-commit
recovery, operation-key conflict and aggregates across multiple pages/filters. Actual presence
reporting and disconnected-user push acceptance are Phase 6.

### ✅ Phase 6 — Notification delivery, presence and Web Push (P1)

1. ✅ Extend the Phase 4–5 inbox/outbox delivery pipeline with ACK/push scheduling and
   per-subscription delivery rows for independent retries. Preserve notification IDs unique per
   business operation/recipient, leases, attempts and `NextAttemptAt`. Fan-out and initial work
   remain in the business transaction. Verify the existing separate durable LiveInvalidation work
   for every relevant operation (even if no personal inbox recipient); target authorized
   groups/users without ACK or push. Do not send external side effects from state machine or
   transaction.
2. ✅ Presence tracks connection IDs per authenticated user, handles multiple tabs,
   connect/disconnect/timeouts, publishes changes to dispatchers; single instance only. SignalR
   automatic reconnect + initial connect retry, close on auth expiration, resubscribe server groups,
   fetch snapshot on reconnect. Presence is not proof of delivery.
3. ✅ Before attempting SignalR, commit durable ACK-eligible state and its deadline (default 5s);
   then send outside the transaction without blocking the worker until ACK. Accept authenticated ACK
   by user+notification ID regardless of whether send-completion bookkeeping has run. Use fenced
   conditional completion updates that never overwrite an existing ACK or regress a completed stage.
   Client ACK after merging inbox/UI or authoritative fetch; repeated ACK is idempotent. If no
   connection, schedule push immediately; if connected but no ACK, schedule after deadline. Check
   durable ACK before starting push; race may still yield duplicate, use notification ID/tag and
   idempotent client merge. ACK differs from read marker. Push provider acceptance is not a human
   receipt. Test ACK arriving before send returns, crash after eligibility commit/before send, and
   crash after send/before bookkeeping.
4. ✅ Push subscription UI requires explicit user gesture and permission; Angular `SwPush` and
   generated subscription endpoints register endpoint/p256dh/auth for current user + device.
   Uniqueness prevents same subscription bound to two users; transfer/revoke only with authenticated
   ownership checks; unregister/logout and handle changes/expiration. Validate endpoint HTTPS,
   restrict trusted push provider hosts/config, block private/internal addresses and redirects
   (SSRF), do not log endpoints/keys. Store keys securely, VAPID configured from secret, persist
   across restarts. Use mature sender with cancellation/timeout.
5. ✅ Angular service worker is registered on the separate SPA origin, uses app-shell asset cache
   only, excludes cross-origin API, token/login and authenticated data; configure
   `notification.data.onActionClick.default` with supported open/focus action and same-origin deep
   link to inbox/event. Notification generic title/body; never include sensitive event details. On
   click, login if needed then re-authorize detail, show inbox if reassigned. No open redirect. Use
   supported secure-context browser for demo. Push 404/410 disables subscription; 429/5xx retry
   independently; invalid config/permission handled without blocking workflow. No subscription ->
   inbox remains available.
6. ✅ Implement the architecture's PushSessionBindings lifecycle using the validated identity
   established in Phase 2: bind enrollment to a server-validated session, revoke its binding during
   local logout even when browser unsubscribe fails, preserve other active devices/sessions and
   recheck binding eligibility at send time. Handle expired/revoked sessions and safe new-user
   browser re-enrollment without endpoint reassignment by device ID. Report offline logout's
   unconfirmed remote revocation; never imply unsent logout can instantly revoke server state.
7. ✅ **Automated suites, real-provider receipt/routed login and user-confirmed
   dispatcher/technician Windows notification receipt/click pass, including technician
   assignment/reassignment and old-owner access denial (section 6.10).** Tests with fake sender for
   deterministic fallback and real VAPID push manual acceptance on supported OS/browser; test two
   tabs, no ACK, ACK before deadline/send bookkeeping, reconnect, crashes around send/record, dead
   subscription, no subscription, provider failure, expired session, one-device logout, failed
   unsubscribe, offline logout and a different user signing into the same browser. Record real test
   environment and browser limitations.

**Gate: ✅ passed on 28 November 2026; automated/provider and manual dispatcher/technician
acceptance in section 6.10.** dispatcher new-event push when disconnected; technician
assignment/reassignment push when disconnected; connected user receives SignalR and ACK suppresses
planned push; missing ACK leads to fallback; inbox survives restarts; notification click opens
authorized route. Full browser-exit delivery depends on OS/browser and push service; do not claim
universal guarantees. Real browser test may be blocked by external network/permissions; report
explicitly.

### ✅ Phase 7 — Frontend quality and integration (P1)

1. ✅ Extend and verify the Phase 4 OpenAPI/client-generation pipeline for all Phase 5–6 contracts
   with stable operation IDs, typed schemas, enums, errors and OperationId fields. Pin generator
   version and configuration, use Angular 22 setting, commit generated code/spec or regenerate
   deterministically in CI; no manual edits. Generated SDK uses configured absolute API base URL;
   SignalR uses configured API hub URL and current JWT. OIDC endpoints handled by auth library, gRPC
   not exposed to Angular. Verify generator release compatibility; use supported stable alternative
   if needed, document decision.
2. ✅ Standalone components, inject(), signal input/output, @if/@for/@switch, zoneless, OnPush where
   suitable; use signal/computed for UI state, RxJS for cancelable HTTP and SignalR streams
   (`takeUntilDestroyed`). No effect-based propagation loops; no NgRx. Use feature stores with
   private writable signals and readonly view; HTTP request state explicit. Use Signal Forms with
   schema-owned rules and explicit enum conversion at API boundaries.
3. ✅ Configure Material themes/tokens and AG Grid Community theme light/dark, user theme preference
   (non-sensitive local storage), Bootstrap grid/spacing only (avoid global reset/component JS
   conflicts). Use Community modules only; no paid grid features. Dispatcher desktop/tablet and
   technician mobile layout. Keyboard navigation, focus, labels, visible status not color-only,
   contrast, empty/loading/error/retry states.
4. ✅ Realtime store strategy: connect/register listeners before snapshot; buffer messages during
   snapshot, reconcile by IDs and version; event notifications as invalidations rather than full
   unauthorized payloads; re-fetch authoritative data; dedupe notification IDs; stale results cannot
   overwrite newer data. Refresh on reconnect, focus and relevant mutation; clear per-user state on
   logout. Server-side filter/sort/page used with Community grid, external pager if needed.
5. ✅ Add Vitest for stores, reconnect, filters, error handling, token lifecycle; Playwright for
   responsive layout, keyboard basics, theme and workflows. Verify actual production service worker
   build, not just ng serve.

**Gate: ✅ passed on 28 November 2026; evidence in section 6.11.** from `client/`, `npm ci`, build,
typecheck/lint/test pass; generated client reproducible; no paid components, no manual API DTO
drift, no critical accessibility/console errors in tested screens.

### ✅ Phase 8 — Failure verification, documentation and demo (P2)

1. ✅ **Local full matrix passed and hosted workflow validated; ◇ hosted execution is optional later
   by user decision (section 6.12).** Run the full local CI-equivalent and real integration matrix
   (below). Record actual commands, test counts, results and environmental limitations. Use SQL
   Server Testcontainers or supplied external SQL Server when Docker unavailable; gRPC test with
   real HTTP/2 Kestrel when in-memory server not sufficient. SQLite file tests with actual
   process/restart or reopen. Test restart behavior with named volumes.
2. ✅ Implement `APPLICATION_SETUP.md` prerequisites, cert/secret setup, one-command Compose startup, separate
   .NET and `client/` native run/build commands, origins/CORS/OIDC configuration, demo identities
   (generated or environment provided), native debug, migration commands, transport switch, tests,
   troubleshooting, demo reset explicitly destructive, and optional broker profile. Provide safe
   PowerShell and shell equivalents where appropriate.
3. ✅ Produce final architecture document and diagrams, ADRs for decisions and alternatives, exact
   package versions, scope mapping and offline bonus. Reconcile actual implemented code with design;
   remove outdated claims and include known limitations. Include AI assistance disclosure and human
   critical review log; candidate must be able to defend every decision.
4. ✅ Record demo sequence and sample fixtures: new event live; disconnect backend then accept
   queued source event; restart and recover; switch transport and verify duplicate; assign
   disconnected tech; sign in and see inbox; work and reassign; old access denied; close;
   closed-browser push click on supported setup. Keep screenshots optional and free of credentials.

**Gate: ✅ passed for the user-approved scope: local clean-checkout, both transport matrices and
handoff checks (section 6.12). Hosted GitHub CI is ◇ optional later.** clean clone runs by
documented steps, both transports verified, all selected workflows pass, unit/integration/E2E
evidence available, remaining stubs explicit, manual Web Push result honest. No claim of production
readiness or untested guarantees.

### Phase 9 — Offline application implementation plan

**Status:** proposed, not started. The dedicated [offline implementation plan](OFFLINE_IMPLEMENTATION_PLAN.md)
owns detailed delivery steps, policy/security decisions, dependencies and acceptance for the full
feature: technician and dispatcher offline views/actions, request and notification synchronization,
offline unlock, and Windows background synchronization with the browser fully closed.

Implement read-only snapshots first, then durable writes/replay, then the full-feature extensions.
The narrower [theoretical architecture](ARCHITECTURE.md#offline-technician-synchronization--future-design)
remains a description of future work. No runtime implementation or acceptance is claimed here.

### Phase 10 — OpenTelemetry observability and structured log export (P2)

**Status:** proposed, not started. The user requested OpenTelemetry and proper logs for both server
hosts on 5 December 2026. Confirmed scope decisions: OTLP export is opt-in through the standard
`OTEL_EXPORTER_OTLP_ENDPOINT` environment variable, with the official console exporter in
Development; all three signals (traces, metrics, logs) are in scope; telemetry is server-side only —
the Angular client is explicitly out of scope. Without the environment variable, both hosts must
behave exactly as they do today. This phase changes no business behavior and no API contract.

#### Packages and version pins

Add to `Directory.Packages.props` (central package management; host projects reference packages
without versions, matching the existing pattern). OpenTelemetry .NET **1.21.0** is the current
stable line (11 November 2026), targets `net10.0` natively and matches the pinned SDK; 1.21.0
dropped `net8.0`/`net9.0`, which this repository does not use.

| Package                                        | Version | Hosts          | Purpose                                                                                                                                                                             |
| ---------------------------------------------- | ------- | -------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `OpenTelemetry.Extensions.Hosting`             | 1.21.0  | Backend, Agent | `AddOpenTelemetry()` host lifecycle; seeds `service.name` and `deployment.environment.name` from host defaults                                                                      |
| `OpenTelemetry.Exporter.OpenTelemetryProtocol` | 1.21.0  | Backend, Agent | OTLP export for all signals when an endpoint is configured                                                                                                                          |
| `OpenTelemetry.Exporter.Console`               | 1.21.0  | Backend, Agent | Development-only spans/metrics output                                                                                                                                               |
| `OpenTelemetry.Instrumentation.AspNetCore`     | 1.21.0  | Backend, Agent | Inbound HTTP request spans and built-in ASP.NET Core metrics                                                                                                                        |
| `OpenTelemetry.Instrumentation.Http`           | 1.21.0  | Backend, Agent | Outbound `HttpClient` spans/metrics (push provider calls, Agent REST delivery) and W3C context propagation                                                                          |
| `OpenTelemetry.Instrumentation.GrpcNetClient`  | 1.21.0  | Agent          | RPC attributes for the durable gRPC ingestion client; verify its current stability status at implementation and fall back to HTTP-only instrumentation if it is not release-quality |

The core `OpenTelemetry` package arrives transitively with the hosting package. Verify every API
against the pinned 1.21.0 documentation during implementation instead of assuming later-version
examples; if the cross-signal `UseOtlpExporter()` extension is not stable in 1.21.0, register the
per-signal `AddOtlpExporter()` alternatives.

#### Registration design

Both hosts already duplicate hosting infrastructure per process (`RequestDiagnosticsRegistration`,
`UnexpectedExceptionHandler`); follow that pattern with one new `TelemetryRegistration` class per
host rather than introducing a shared hosting project.

| Concern    | Design                                                                                                                                                                                                                                                                                                                                                                        |
| ---------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Activation | `builder.AddOpenTelemetry()`; exporters registered conditionally — console exporter when `IsDevelopment()`, OTLP exporter only when `OTEL_EXPORTER_OTLP_ENDPOINT` is present. No new `appsettings` keys; standard `OTEL_*` environment variables are the only configuration surface.                                                                                          |
| Resource   | Hosting defaults (`service.name` = `FieldEventManagement.Backend` / `FieldEventManagement.Agent`), overridable through standard `OTEL_SERVICE_NAME` / `OTEL_RESOURCE_ATTRIBUTES`.                                                                                                                                                                                             |
| Traces     | `AddAspNetCoreInstrumentation()`, `AddHttpClientInstrumentation()`, `AddSource()` for each host's own `ActivitySource`s. Filter `/health/*` probe requests from span export (probes poll frequently and add noise; keep their metrics).                                                                                                                                       |
| Metrics    | ASP.NET Core and HttpClient built-in metrics (enabled by the instrumentation packages on .NET 10) plus `AddMeter("System.Runtime")` for runtime health.                                                                                                                                                                                                                       |
| Logs       | Keep the existing JSON console provider unchanged — it feeds `docker compose logs`. Add the OpenTelemetry logger provider with `IncludeScopes = true` **only when an OTLP endpoint is configured**, so all three signals reach one backend without double console output. Trace/Span IDs attach from the existing `Activity` correlation in `RequestDiagnosticsRegistration`. |
| Sampling   | Framework defaults for now; production tuning uses the standard `OTEL_TRACES_SAMPLER` environment variables (documented, not implemented here).                                                                                                                                                                                                                               |

#### Application telemetry (proposed additions)

- **Worker spans:** one `ActivitySource` per host (`FieldEventManagement.Backend`,
  `FieldEventManagement.Agent`) around durable work that today only logs — queue forwarding, outbox
  dispatch, push delivery, workflow command handling — so a trace connects an inbound request to its
  asynchronous follow-up.
- **Domain meters:** one `System.Diagnostics.Metrics.Meter` per host, with low-cardinality tags
  only (outcome, transport, attempt bucket — never event IDs, user IDs or payload data):
  - Backend: outbox backlog, push delivery attempts/outcomes/duration, workflow command outcomes.
  - Agent: queue backlog, forwarding attempts/outcomes, dead-letter count.
- **Log gap audit:** review silent rejection/failure paths (source-key authentication rejections,
  ingestion refusals, command conflicts) and add `[LoggerMessage]` partial methods where an operator
  currently gets no line, following the existing pattern and the `.NET standards` rule: structured
  messages, correlation IDs, no secrets or private payloads.

#### Verification gates

| Gate                       | Content                                                                                                                                                           | Evidence                                                                                                                                                                                                |
| -------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| A — no-op parity           | Packages pinned; registration compiles; with no `OTEL_*` variables both hosts start and behave exactly as before, JSON console logs unchanged                     | `dotnet build FieldEventManagement.slnx --no-restore`; existing host smoke tests                                                                                                                        |
| B — telemetry emitted      | Development console shows request spans and metrics while JSON logs stay unchanged; registration tests assert OTLP absent without the env var and present with it | `TestType=Unit` and `TestType=Component` runs per [testing guide](tests/TESTING_GUIDE.md), asserting through framework `ActivityListener`/`MeterListener` — no new test packages, no collector required |
| C — application telemetry  | Worker spans and domain meters verified through the same listeners; log-audit additions covered                                                                   | Focused unit/component tests; `git diff --check`                                                                                                                                                        |
| D — documentation          | Architecture, setup and open-source guides describe the implemented behavior; changelog entry written; links verified                                             | Link/anchor check and Markdown format check on changed files                                                                                                                                            |
| E — live export (optional) | OTLP export to a collector the user provides                                                                                                                      | Only if the user runs a backend; recorded as user-confirmed delivery. Not required to complete gates A–D                                                                                                |

#### Documentation after implementation

- [Architecture](ARCHITECTURE.md): extend the existing structured-logging/health paragraph with the
  telemetry flow (signals, opt-in OTLP, resource identity).
- [Application setup](APPLICATION_SETUP.md): how to point a host at an OTLP endpoint, what
  Development prints, and the TLS/egress caveat for remote collectors.
- [Open-source solutions](docs/OPEN_SOURCE_SOLUTIONS.md): package rows for the OpenTelemetry
  components.
- `.github/changelog/YYYY-MM.md`: substantive-change entry when implemented (plan drafting alone
  needs none).
- Optional: a small observability-flow diagram under `docs/diagrams/` — decide at implementation,
  only if it answers a concrete question the prose does not.

#### Risks and mitigations

| Risk                                                                       | Mitigation                                                                                   |
| -------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------- |
| Semantic-convention attribute names can change between minors              | Pin exact versions centrally; treat span/metric attribute names as non-contractual in tests  |
| Always-on OTLP without a collector would retry and flood logs              | OTLP is registered only when the endpoint variable is set                                    |
| Remote OTLP endpoints may hit this machine's known TLS 1.3 egress failures | Prefer a local collector over HTTP/protobuf; treat as environment risk, not a product defect |
| Double sink (JSON console + OTLP) costs extra work                         | Acceptable at current volumes; console stays the docker-log source of truth                  |
| Health-probe noise in traces                                               | `/health/*` span filter (proposed above)                                                     |

#### Explicitly out of scope

Angular/browser RUM; a collector or Jaeger service in `compose.yaml` (possible follow-up profile);
log aggregation, alerting and retention backends; dashboards; production sampling policy; W3C
context propagation into the Angular client.

## 6. Acceptance test matrix

| ID  | Status                                                                                                                                   | Scenario                                                                                                                                            | Expected / evidence                                                                                                                                                                                                                                                   |
| --- | ---------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| A01 | ✅ Passed Phase 4                                                                                                                        | Valid external REST event, gRPC mode                                                                                                                | 202 only after local commit, one SQL event, initial history/inbox, live dispatcher row without reload                                                                                                                                                                 |
| A02 | ✅ Passed Phase 4                                                                                                                        | Same flow, REST mode                                                                                                                                | Same receipt semantics and DB/notification behavior                                                                                                                                                                                                                   |
| A03 | ✅ Passed Phase 4                                                                                                                        | Repeat same ID/payload including concurrent retry and transport switch                                                                              | One event, one initial history, one notification per recipient                                                                                                                                                                                                        |
| A04 | ✅ Passed Phase 4                                                                                                                        | Same ID/different payload                                                                                                                           | 409 / AlreadyExists conflict; no overwrite                                                                                                                                                                                                                            |
| A05 | ✅ Passed Phase 4                                                                                                                        | Agent/backend restart or lost backend ACK                                                                                                           | Durable queue survives and retries; backend dedupes                                                                                                                                                                                                                   |
| A06 | ✅ Passed Phases 3–4                                                                                                                     | Backend/SQL unavailable; Agent storage full                                                                                                         | 202 only if locally durable; backlog retained; storage full rejects safely                                                                                                                                                                                            |
| A07 | ✅ Passed Phase 3                                                                                                                        | Permanent failure, retry exhaustion, operator replay                                                                                                | Dead letter persisted; same ID on replay; restricted operation audited                                                                                                                                                                                                |
| A08 | ✅ Passed Phases 2–4                                                                                                                     | Invalid source credential, spoofed source ID, unauthorized Agent                                                                                    | Reject before acceptance; no event created                                                                                                                                                                                                                            |
| A09 | ✅ Phases 2/8 real JWT/refresh/logout                                                                                                    | JWT expiry, refresh rotation/reuse, logout                                                                                                          | Library-defined secure lifecycle, invalid JWT denied; no silent reuse of old token                                                                                                                                                                                    |
| A10 | ✅ Phases 5/6 REST/hub/push access boundaries                                                                                            | Technician queries other event or notification, old assignee after reassign                                                                         | No private data leak through REST, hub or push payload                                                                                                                                                                                                                |
| A11 | ✅ Passed Phase 5                                                                                                                        | Assign disconnected tech, start/wait/resume, comments, priority, reassign, close/cancel                                                             | Correct allowed triggers, role checks, audit history and live updates                                                                                                                                                                                                 |
| A12 | ✅ Passed Phase 5                                                                                                                        | Concurrent assignment/status update or claim approval                                                                                               | One winner, conflict returned; no inconsistent history/outbox                                                                                                                                                                                                         |
| A13 | ✅ Passed Phases 4–5                                                                                                                     | DB transaction fails before commit                                                                                                                  | No partial event/history/notification/outbox; retry safe                                                                                                                                                                                                              |
| A14 | ✅ Phases 4/6 fenced work, ACK crash recovery and client dedup                                                                           | Outbox restart after send-before-record                                                                                                             | At-least-once delivery; client ID dedupe; inbox durable                                                                                                                                                                                                               |
| A15 | ✅ Phases 6/8 durable ACK/fallback                                                                                                       | Connected with ACK / no ACK / disconnected                                                                                                          | Suppress planned push / fallback / immediate push attempt, respectively                                                                                                                                                                                               |
| A16 | ✅ Phases 4/6                                                                                                                            | Two browser tabs, disconnect/reconnect                                                                                                              | Presence accurate within timeout, reconnect snapshot catches missed updates                                                                                                                                                                                           |
| A17 | ✅ Phase 6 deterministic checks                                                                                                          | Push denied/expired/invalid/unreachable                                                                                                             | Inbox works; subscription removal/retry correct; no retry forever                                                                                                                                                                                                     |
| A18 | ✅ real provider, user-confirmed closed-tab Windows receipt/physical click and automated target login; fully exited browser not verified | Real supported browser closed-tab/exit + click                                                                                                      | OS notification and authenticated deep link, documented exact browser conditions                                                                                                                                                                                      |
| A19 | ✅ Phases 1/5/8 fresh/migration/restart preservation                                                                                     | Clean setup, migration applied twice, schema evolution                                                                                              | Both DBs initialize without reset; data preserved                                                                                                                                                                                                                     |
| A20 | ✅ Phase 7 scoped production checks                                                                                                      | UI build, dark/light, mobile, auth guards, generated client                                                                                         | Strict build/tests pass; server still enforces policies                                                                                                                                                                                                               |
| A21 | ✅ Phases 3/8 actual-process skeleton rejection                                                                                          | MQTT/AMQP skeleton enabled unexpectedly                                                                                                             | Clear unsupported error; no false ingestion/ACK; default disabled                                                                                                                                                                                                     |
| A22 | ✅ Phases 1/8 exhaustive state/trigger matrix                                                                                            | Invalid transition matrix                                                                                                                           | Every state × trigger checked; terminal states immutable                                                                                                                                                                                                              |
| A23 | ✅ Passed Phase 5                                                                                                                        | Business command commits but response/commit acknowledgement is lost; identical concurrent retry; changed payload; caller subsequently loses access | One command/history/notification outcome and original authorized result on identical replay; changed-input key reuse conflicts; receipt never bypasses current access; stable IDs and committed-receipt verification                                                  |
| A24 | ✅ Phases 6/8 early ACK and crash fencing                                                                                                | ACK arrives before SignalR send returns/bookkeeping; worker crashes before send or after send                                                       | Eligibility already durable; early ACK preserved; fenced bookkeeping cannot regress completion; restart recovers and does not schedule push after committed ACK                                                                                                       |
| A25 | ✅ Passed Phase 3 contracts                                                                                                              | Canonical vectors through REST and protobuf, including omission/null, Unicode, case and time/coordinate precision                                   | Equal accepted business payloads hash equally; defined differences conflict; unsupported schema/precision rejected; edited event state does not change original fingerprint                                                                                           |
| A26 | ✅ Passed Phase 5                                                                                                                        | Multiple technician available lists open; assignment, approved claim, cancellation and shareable summary update                                     | Every affected available list refreshes without reload or private event-data exposure; no personal push solely for list invalidation                                                                                                                                  |
| A27 | ✅ Phase 6 scoped server/client checks                                                                                                   | Single-session logout, failed browser unsubscribe, expiration/revocation, offline logout, other device active, new user in same browser             | Server-confirmed logout revokes that binding; other sessions remain eligible; expired/revoked bindings cannot send; no endpoint transfer/leak; offline remote revocation reported honestly                                                                            |
| A28 | ✅ Passed Phase 5                                                                                                                        | More matching events than one page; change page/filter while mutations arrive                                                                       | Server totals cover complete authorized filtered set independent of paging; asOfUtc/snapshot limits explicit; stale responses cannot overwrite current filter results                                                                                                 |
| A29 | ✅ Passed Phase 3                                                                                                                        | Concurrent new ingress at row/byte limits; storage watermark/write failure; duplicates while full; cleanup then duplicate; replay existing work     | Atomic admission never exceeds logical limits; failed commit never yields 202; matching duplicate returns original receipt, conflict remains 409; outstanding work preserved; tombstone prevents re-ingestion after payload cleanup                                   |
| A30 | ✅ Implemented                                                                                                                           | Clean locked restore and minimal real integration of selected package combinations                                                                  | Exact SDK/package/tool/image versions and licenses recorded; API/Agent and production Angular build pass; Carter/validation, gRPC, Stateless, OpenIddict, forms/UI and generated-client checks use released APIs                                                      |
| A31 | ✅ Phases 0/4/8 trusted TLS/CORS/hub boundaries                                                                                          | Native and Compose trusted TLS paths; deliberately invalid certificates, CORS and WebSocket Origin                                                  | Correct SAN/chain/expiry and HTTP/2 succeed; untrusted/expired/wrong-host certificates fail; SQL encryption validates certificate; unapproved browser origins cannot read responses or open authorized WebSockets                                                     |
| A32 | ✅ Phase 8 unit and actual-process configuration checks                                                                                  | Missing/malformed/unsafe configuration and valid boundary settings                                                                                  | Required settings fail startup before serving/processing work with safe diagnostics; valid override precedence/units honored; no secret in public config/logs/images; invalid limits and inconsistent timeout/lease settings rejected                                 |
| A33 | ✅ Passed Phase 2                                                                                                                        | Real authorization-code/PKCE flow and invalid protocol/token inputs                                                                                 | Correct code exchange succeeds; missing/wrong PKCE, replayed code, wrong redirect, mismatched state/nonce and invalid issuer/audience/signature/expiry are rejected at the responsible server/client boundary                                                         |
| A34 | ✅ Passed Phase 2                                                                                                                        | Refresh rotation/reuse, concurrent requests and absolute session deadline                                                                           | Client serializes renewal; old-token reuse follows documented bounded library policy; revoked/expired session cannot refresh; repeated rotation does not extend absolute sign-in deadline; no persistent browser tokens                                               |
| A35 | ✅ Phases 2/4/8 real session/key/hub consumers                                                                                           | Session identity, reload, logout, persistent keys and expired hub connection                                                                        | Session binding derives from validated framework identity; reload reauthorizes without stored tokens; one-session revocation preserves another; restart preserves key/token state; later hub tests prove expiration closes connection and fresh-token reconnect works |
| A36 | ✅ Phase 8 real issuer/cache renewal and REST/gRPC ingestion consumers                                                                   | Machine-token renewal under concurrent Agent deliveries, failed issuer and invalid grants                                                           | One token fetch in flight, cached token renewed safely, bounded failure/recovery, no refresh token or human privilege; real REST and gRPC later reject wrong scope/source grant and accept renewed token                                                              |
| A37 | ✅ Implemented                                                                                                                           | Real two-version static deployment, update readiness/failure/recovery and HTTP cache headers                                                        | Old tab remains on its version until user-confirmed reload; new document then loads; injector teardown releases listeners; manifest/worker/index are not HTTP cached and preserve CSP/nosniff; no private API worker cache                                            |
| A38 | ✅ Implemented                                                                                                                           | Project-integrated Roslyn and strict Angular linting                                                                                                | Normal dotnet build enforces configured Roslyn diagnostics/warnings-as-errors; ordinary npm lint/typecheck and formatting checks pass; CI invokes these standard commands without auxiliary probe scripts                                                             |

### 6.1 Verification gates and test suites

All gates below started **pending / not executed**; section 6.2 records current scoped progress.
Passing requires implemented checks and recorded evidence, not this plan text. A skipped or
environment-blocked required check remains pending; report its impact and continue only work
independent of it. Phase 8 cannot claim full selected-scope acceptance while a required gate remains
pending. The existing per-phase business gates and A01–A29 remain mandatory; this catalog makes the
bootstrap/authentication uncertainties explicit.

| Gate                                               | Status                                                                    | Owner / acceptance                                                            | Required tests and pass conditions                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                               |
| -------------------------------------------------- | ------------------------------------------------------------------------- | ----------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| V00 — Dependency compatibility                     | ✅ Phase 0 passed                                                         | Phase 0; A30                                                                  | Clean-checkout locked restore/build for .NET and Angular; resolve all versions and licenses. Execute Carter endpoint with valid/invalid FluentValidation input, real TLS unary gRPC request, Stateless transition/graph test and OpenIddict discovery/token-validation spike. Compile and interact with chosen Material form controls, Community grid, generated Angular client and production service-worker registration. Verify Signal Forms control integration and schema validation through actual DOM events. Record actual public APIs; spikes are not application acceptance.                                                                                                                                                                                           |
| V01 — Certificates and network boundaries          | ✅ Phases 0/4/8 native/container TLS and actual consumers                 | Phase 0 infrastructure, repeated against real surfaces in Phases 2/4/6; A31   | Exercise browser-to-SPA/API, source-to-Agent, Agent-to-issuer/API REST and gRPC, and API-to-SQL in native and Compose profiles. Verify hostname/SAN, trusted chain, validity, fixed issuer identity and explicit public/internal endpoint routing, ALPN HTTP/2, SQL `Encrypt=True` and `TrustServerCertificate=False` (or equivalent strict mode). Negative tests substitute untrusted, expired and wrong-host certificates; connection must fail without validation bypass. Browser tests distinguish CORS response visibility from server authentication: allowed origin works, foreign origin has no readable authorized response; actual hub upgrade rejects foreign Origin in Phase 4. Direct deep links return SPA shell.                                                  |
| V02 — Configuration and fail-fast behavior         | ✅ Phase 8 validators plus actual-process later-feature startup rejection | Phase 0 binding; repeat Phase 1/3/6 feature settings; A32/A29                 | Parameterized options tests cover missing required values, malformed URLs, invalid transport enum, wrong units, zero/negative/overflow limits, body budget exceeding queue-byte budget, and a delivery deadline not shorter than lease unless tested renewal is configured. Process-start tests confirm invalid configuration prevents serving/starting workers, diagnostics name fields without values/secrets, and valid environment overrides bind correctly. Check exact origins/redirects, public environment config secret exclusion, queue/retention values and later VAPID/key requirements. Missing unused optional-broker secrets must not block the default profile.                                                                                                  |
| V03 — Human protocol and authorization             | ✅ Phases 2/4/5/8 real protocol and business consumers                    | Phase 2 real issuer + protected probes; Phase 4/5 real endpoints; A33/A08/A10 | Browser completes code+PKCE and calls a real protected endpoint. Test missing/wrong verifier, single-use authorization code, unregistered redirect, state/nonce mismatch, unsigned/tampered/expired token and wrong issuer/audience. Test denied human/machine/role/resource combinations, cookie login/logout CSRF and bearer attachment limited to the configured API origin. Apply endpoint rejection tests to REST/hub/business routes when they exist. No forged valid principal or mocked token endpoint establishes this gate.                                                                                                                                                                                                                                            |
| V04 — Token rotation and absolute session lifetime | ✅ Phase 2 passed                                                         | Phase 2; A34/A09                                                              | Real issuer integration tests rotate refresh tokens, retry a consumed token outside any configured overlap/grace, attempt parallel redemption, and verify the library's documented rejection/revocation outcome. Client tests prove one renewal in flight and defined recovery from issuer outage/reuse. Anchor absolute expiry to the authenticated sign-in session; repeated refresh or silent reauthorization must not reset it without the chosen fresh-authentication policy. Advance an actually supported clock or use bounded short-lived test settings and condition-based waits; no multi-day sleeps or fabricated issuer responses. Inspect browser storage after login/refresh/reload/logout: no access/refresh token in local/session storage, IndexedDB or caches. |
| V05 — Session, keys and machine lifecycle          | ✅ Phases 2/4/6 scoped consumers                                          | Phase 2 foundation; Phases 4/6 consumers; A35/A36/A27                         | Real Identity/OpenIddict stores prove validated session identity remains correctly mapped across refresh/reload and rejects caller-supplied session spoofing. Separate-device sessions demonstrate scoped revocation and documented residual access-token lifetime. Restart API with persisted signing/encryption/Data Protection keys and database: expected tokens/hosted login session still validate within policy, revoked state stays revoked. Agent concurrency tests prove one token fetch and recovery after expiry/outage, with no human credentials/refresh token. Phase 4 adds both real ingestion transports and hub expiration/reconnect; Phase 6 adds push-binding eligibility/logout tests. Do not mark consumer portions passed from foundation probes.         |
| V06 — Regression and handoff                       | ✅ complete local evidence/handoff; ◇ optional hosted CI                  | Every affected phase; Phase 8 final                                           | Run the owning automated suites and the phase gate; rerun affected compatibility/security checks after package, certificate, origin, issuer or auth-policy changes. Final clean setup passes A01–A38 and the documented native/Compose run paths, with real push A18 evidence recorded separately. Builds, mock delivery tests and browser push acceptance retain separate outcomes.                                                                                                                                                                                                                                                                                                                                                                                             |

**Test placement and runners:** keep pure canonicalization, state, options and client-renewal logic
tests in the normal unit suites; put actual SQL/SQLite, Kestrel/TLS, issuer/token/session,
transaction and restart tests in integration suites with explicit fixtures and isolated keys/data.
Put real redirects, storage inspection, CORS, SPA deep links and SignalR reconnection in Playwright.
Establish named suite/filter commands during Phase 0 in `.NET` test traits and
`client/package.json`; document the exact commands in README and run them in CI at the owning phase.
Use the existing `dotnet build`, `dotnet test`, `npm ci`, build/lint/typecheck/unit and Playwright
runners; do not list an uncreated script as executed. Deterministic fake push tests run in CI;
supported-browser provider delivery remains a separately recorded real test.

**Evidence record:** for each gate record status (`pending`, `passed`, `failed`, or
`blocked by environment`), phase, code revision/diff identity, actual command, timestamp,
SDK/package/browser/OS versions, profile/endpoints without secrets, fixture type, expected/observed
result, exit status and passed/failed/skipped counts. Store concise evidence in the owning phase
record with links to retained CI/test artifacts; record manual push conditions explicitly. Redact
tokens, API keys, private payloads and push endpoints. Scoped bootstrap evidence follows; no full
business acceptance is claimed.

### 6.2 Bootstrap execution evidence — 26 November 2026

Implementation uses the globally installed SDK **10.0.404**, .NET runtime 10.0.15, Node 24.21.0, npm
11.19.0 and Angular 22.3.0 on Windows 11 x64 with Docker Desktop Linux containers; browser
verification uses Microsoft Edge 158.0.4370.45. A workspace-local SDK installed before the user's
correction was removed, together with its installer; no local SDK is retained. Source baseline for
the latest checks: `beaea07` plus this task's working-tree changes. Resolved direct-package versions
and declared licenses are recorded in
[`docs/dependency-inventory.json`](docs/dependency-inventory.json); that inventory is metadata
review, not a full transitive dependency/security audit.

| Check                             | Command / observed outcome                                                                                                                                                                                                                                                                                                                                                                                                          |
| --------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| ✅ .NET build                     | `dotnet build FieldEventManagement.slnx`: passed, zero warnings/errors; two application hosts and separate host-specific tests                                                                                                                                                                                                                                                                                                      |
| ✅ Locked dependencies            | `dotnet restore FieldEventManagement.slnx --locked-mode` and `dotnet tool restore`: passed; EF tool 10.0.15                                                                                                                                                                                                                                                                                                                         |
| .NET verification                 | ✅ `dotnet test FieldEventManagement.slnx --no-build -c Release --filter "Category!=Integration"`: 36 passed (Backend 25, Agent 11), zero skipped. `dotnet test tests/FieldEventManagement.Backend.Tests --no-build -c Release --settings .runsettings --filter "Category=Integration"`: 9 deployment checks passed, zero skipped; 45 total. Standard xUnit fixtures/traits replace custom attributes and enable flags              |
| Frontend verification             | ✅ `npm run verify --prefix client`: strict lint/typecheck, 9 tests in 3 files and production build; Material/Signal Forms, Community grid, connection behavior and update lifecycle/teardown tested; bundle 454.29 kB raw. Development build passes. Eight tests for the removed runtime environment wrapper were retired; CLI environment files are compile-time inputs                                                           |
| ✅ Containers                     | `docker compose config --quiet` and `docker compose up --build -d`: passed after configuring client port 4300 in ignored `.env` because 4200 was in use; all three application images built and all four runtime services started                                                                                                                                                                                                   |
| ✅ Real encrypted bootstrap       | Backend.Tests/Integration/DeploymentTests.cs owns cross-service deployment checks with IClassFixture, ordinary Fact/Theory attributes and Category=Integration; endpoints use VSTest .runsettings and the public CA uses a standard MSBuild test-output item. Covers Backend/Agent readiness, client deep links/manifest, CORS and untrusted/wrong-host TLS rejection, without repository-root searches or standalone probe runners |
| ✅ Browser trust and verification | User explicitly approved importing `certs/ca.crt` into CurrentUser Root; import completed, thumbprint `C7B340DD5CE4F333C047F4C9328805EE39E43F41`. `npm run test:browser --prefix client`: 5 passed, normal Edge TLS validation; includes actual worker two-version rollout and HTTP cache/security headers. Native ASP.NET certificate trust remains separate and unverified                                                        |
| ✅ Strict lint enforcement        | `dotnet build FieldEventManagement.slnx --no-restore -c Release` and `dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore`: SDK Roslyn recommended/style/disposal/cancellation/security checks and warnings-as-errors; Angular uses normal npm lint/typecheck. Auxiliary PowerShell/MJS lint probes and their CI steps are removed; rules remain enabled                                                       |

**Latest gate status:** Phase 0 foundation is complete (27 November, section 6.4). V00 and the Phase
0 portions of V01/V02 pass. Later identity, hub, schema and queue consumer repetitions remain in
their owning phases; A31/A32 therefore retain pending overall acceptance. A30/A37/A38 pass for
bootstrap. No business flow, real application authentication or notification acceptance is claimed.

**Framework-convention audit:** ✅ completed for the current bootstrap. Angular uses the CLI
application/unit-test builders, default production `environment.ts` and development file
replacement, direct imports and colocated `.spec.ts` files. Service-worker options use Angular's
documented DI token and provider factory, with its default registration strategy; no application
options subclass is needed. Both server projects declare ordinary `Protobuf` items referencing the
single contract source; the custom `Contracts.props` import/property is removed. SDK Roslyn, central
package management, environment appsettings, xUnit and Playwright keep their existing standard
runners/configuration formats. All three Docker images build successfully after this audit; both
.NET Docker builds copy the root `.editorconfig` before publishing, preserving the same diagnostic
severities as local builds. Running containers were not replaced. `tsconfig.tooling.json` is an
ordinary TypeScript project needed to isolate Node tooling types from browser code. The custom TLS
initializer is removed; README documents standard OpenSSL commands for container DNS certificates,
SDK `dotnet dev-certs` for native ASP.NET HTTPS, Windows certificate trust/ACL tools and Compose's
`.env` setup. SQL/Nginx configuration and the two-release browser fixture remain to implement/test
actual deployment requirements. ✅ Replacement setup verification: executed README's OpenSSL 3.5.9
generation, signing, chain/server-purpose verification and Windows ACL commands in an isolated
artifacts directory. Verified every documented DNS name and application loopback IP; cleanup left
exactly the five expected certificate/key files. `docker compose config --quiet` and
`dotnet dev-certs https --check` passed. Existing certificates, user trust, `.env`, running services
and data volumes were preserved; no new native trust or fresh SQL provisioning is claimed. The
dependency inventory remains license-review evidence, not a configuration loader or
dependency-version authority; standard lockfiles own resolved versions.

**Current behavior limits:** Backend readiness probes `master` connectivity only, not a migrated
domain schema; Agent has no durable ingestion and deliberately reports unready. Real gRPC tests host
a transport-only fixture, not business ingestion. OpenIddict issues and validates real machine JWTs
only inside its isolated compatibility fixture; application identity/login/token endpoints are not
implemented. The Angular shell checks Backend liveness, not event delivery. No databases/volumes
were reset, no broker is running, and no remote publication or agent-initiated Git commit was
performed.

### 6.3 Phase 0 task 2 — package compatibility completion

✅ Verified on 26 November 2026 using the section 6.2 pinned toolchain. No production authentication
endpoints, business schema or generated SDK were added.

- `OpenIddictCompatibilityTests` uses ASP.NET TestServer, real OpenIddict 7.9.0 server/local
  validation and EF Core 10.0.15 SQLite stores. Five tests verify discovery/JWKS without private key
  exposure, real signed JWT issuance and successful protected access, rejection of tampered/missing
  tokens, invalid client credentials and unknown scopes, and no machine refresh token. The secret is
  generated per fixture; signing/encryption keys and database are disposable. This is virtual HTTPS
  middleware coverage, not network TLS or Phase 2 human/session/SQL Server acceptance. Removed the
  obsolete API-only configuration assertion. Added the already-pinned SQLite provider to the Backend
  test project and reviewed its updated lockfile.
- `CarterValidationCompatibilityTests` runs valid/invalid requests through a real Carter endpoint
  and FluentValidation; failures return ValidationProblem JSON. The Stateless regression also
  verifies its DOT graph API. Existing real gRPC TLS, Material/Signal Forms, Community grid and
  worker checks retain their previously recorded scope.
- OpenAPI Generator **7.27.0**, Apache-2.0, Docker image digest
  `sha256:949efd0d5cf3c093ef169887b2ebe0879ee2e8074b6476264232ce4fd8ef46d0`, generated Angular
  22.3.0 code from Backend's actual OpenAPI 3.1.1 document. Upstream output initially failed
  `noUnusedLocals`. The selected reproducible pipeline uses pinned MIT
  `prettier-plugin-organize-imports` **4.3.0** and existing Prettier/TypeScript tools to organize
  imports, followed by all current strict TypeScript checks (README has exact commands). No
  application rule was disabled and no custom generator template or runner was created.
- Two generation/format runs produced identical SHA-256 hashes for all **13** TypeScript files. A
  disposable Angular TestBed/HttpTestingController test verified the generated provider, configured
  absolute API origin, GET/Accept contract and typed response; the normal CLI suite passed **10**
  tests with the spike. Generated trees and the temporary test were then removed. Normal `npm ci`
  and `npm run verify` passed: **9** retained tests, strict lint/types, production bundle **454.29
  kB**. Generated SDK integration remains Phase 4.
- Evaluated `ng-openapi-gen` 1.1.0 as an alternative; its untouched output failed
  `exactOptionalPropertyTypes` against Angular 22 request options, so it was not adopted or added to
  package dependencies. OpenAPI Generator labels its 3.1 support beta; future business schemas
  remain an explicit compatibility gate. Upstream generated annotations are not owned
  application-code policy.

Task 2 verification on 26 November: **36** ordinary tests plus **9** live deployment tests, zero
failed/skipped; Release build has zero warnings/errors and standard format verification passes. The
.NET CI job already runs the retained checks; remote CI execution is not claimed. This historical
task-2 record is superseded by the Phase 0 completion evidence in section 6.4; Phases 1–8 remain
pending.

### 6.4 Phase 0 completion — 27 November 2026

✅ Phase 0 foundation is complete. Source baseline: `be825ca` plus this task's working-tree changes.
Toolchain remains global SDK 10.0.404/runtime 10.0.15, Angular 22.3.0/TypeScript 6.0.3, Node
24.21.0/npm 11.19.0, Windows 11 x64 and the official Linux SDK image. No workspace SDK, custom
runner or custom configuration schema was introduced. Hosted GitHub Actions execution is not
claimed; its commands passed on isolated source snapshots locally.

| Verification                          | Actual command / result                                                                                                                                                                                                                                          |
| ------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| ✅ Windows clean-source CI equivalent | Source copied without ignored build output, node_modules, `.env` or certificates; `dotnet restore --locked-mode`, Release build, format verify and ordinary test filter passed: Backend **45**, Agent **32**, zero failed/skipped and zero build warnings/errors |
| ✅ Linux CI equivalent                | Same commands in official `mcr.microsoft.com/dotnet/sdk:10.0.404`, mounting only a secret-free source snapshot: **77** tests passed, zero warnings/errors                                                                                                        |
| ✅ Angular clean install/build        | Source-only client `npm ci` and `npm run verify`: strict lint/type checks, **9** retained unit tests and production build; no rule exceptions                                                                                                                    |
| ✅ Compose deployment                 | `docker compose config --quiet` and `docker compose up --build -d` passed; SQL encrypted health, non-root volume permission initializer and all four runtime services work                                                                                       |
| ✅ Container integration              | Standard `.runsettings`/`Category=Integration`: **12** passed, including actual manifest JSON/deep links, SQL readiness, Agent dependency separation, CORS/preflight and TLS rejection                                                                           |
| ✅ Native hosts                       | Actual `dotnet run` launch profiles with existing approved CA files and environment overrides; **10** service checks passed against native Backend/Agent, including SQL readiness and real Agent-to-Backend HTTPS                                                |
| ✅ Native browser                     | Angular CLI HTTPS dev server on 4500, direct API on 5001, normal Edge trust: existing connection/deep-link/keyboard checks **2** passed                                                                                                                          |
| ✅ Production browser                 | Existing Playwright suite **5** passed, including real two-version service-worker updates and cache/security headers                                                                                                                                             |
| ✅ Invalid certificates               | Real Kestrel HTTPS/HTTP2 fixtures cover trusted, untrusted, expired and wrong-host certificates for both HTTPS and unary gRPC: **8** cases; built-in `CertificateChainPolicy`, no permissive validation callback                                                 |
| ✅ SQL encryption/persistence         | Standard sqlcmd with encryption/certificate validation reports `encrypt_option=TRUE`; uniquely named scratch database row survived SQL restart, then only that verified scratch database was dropped                                                             |
| ✅ Application-volume persistence     | Non-root Agent/key-directory write probes and unique marker files survived restart; only task-created markers removed. Existing volume contents preserved                                                                                                        |
| ✅ Failure/observability              | Real native Backend outage leaves Agent live, dependency probe 503 and uninitialized ingestion unready; recovery verified. Real query/body/bearer/API-key markers absent from logs while response and JSON logs preserve W3C trace IDs                           |
| ✅ Secret/mount boundary              | Actual SQL password absent from client JS/JSON/HTML and image environment metadata; certificate bind mounts verified read-only                                                                                                                                   |

Final retained evidence uses standard outputs: TRX files in each test project's `TestResults/` and
`client/playwright-report/index.html`. They are Git-ignored local artifacts. Final root run: **77**
ordinary plus **12** live .NET tests (**89** distinct checks), zero failed/skipped. The native
profile repeats ten applicable deployment checks; it is not counted as ten additional distinct
tests. Temporary source snapshots are removed after verification.

**Implemented foundation:** standard `IValidateOptions` validators report field names without secret
values. Actual child-process tests reject missing/insecure URLs/connections, unknown transport,
nonpositive capacities, numeric overflow, body/queue/storage conflicts and invalid
deadline/lease/timer relationships before listening. Unit/host checks cover valid overrides,
diagnostics guarded by Development, correlated ProblemDetails and safe error fallback. JSON console
and built-in HTTP logging exclude payload/query/credential fields. Message IDs and durable queue
measurements will be attached when Phases 1/3 create those records; bootstrap diagnostics do not
invent counts or claim ingestion readiness.

| Selected Delivery setting  | Demo value / unit              |
| -------------------------- | ------------------------------ |
| Transport / concurrency    | Grpc / 4 concurrent deliveries |
| Timeout / lease            | 5 seconds / 30 seconds         |
| MaxOutstandingItems        | 10,000 rows                    |
| MaxOutstandingPayloadBytes | 67,108,864 bytes (64 MiB)      |
| MaxStorageBytes            | 536,870,912 bytes (512 MiB)    |
| MinFreeDiskBytes           | 134,217,728 bytes (128 MiB)    |
| MaxBodyBytes               | 32,768 bytes (32 KiB)          |
| DeliveredPayloadRetention  | 7 days                         |
| CleanupInterval            | 5 minutes                      |

Values live in Agent `appsettings.json`; no hidden fallbacks. HTTP timeouts and timer-backed
intervals respect framework ranges. Admission/cleanup enforcement and real backlog/schema readiness
remain Phases 1/3 as originally scoped.

**Corrections verified:** native SQL uses `tcp:127.0.0.1,14333`, matching the published IPv4 port;
the previous implicit localhost connection failed native readiness. Existing named volumes were
unwritable by non-root processes; image directory ownership plus a scoped Compose initializer fixed
this without a reset. SQL health uses encrypted sqlcmd before Backend startup. Native SDK
certificate trust was not changed: explicit Kestrel paths reused the already approved CA
certificates. Native test processes were stopped and Compose restored.

**Routing decision:** D14/architecture decision 17 replaces the overstrong assumption that container
localhost reaches the host. Public issuer identity stays `https://localhost:5001/`; internal machine
endpoints use the same Backend's TLS alias. The real OpenIddict fixture now additionally proves
tokens issued through an internal host alias retain that issuer and pass validation. Actual identity
endpoints/discovery, signing-key persistence and token lifecycle remain Phase 2; this correction
does not claim they exist in the application.

**Scope of signoff:** V00/A30 pass. Phase 0 portions of V01/V02 pass; A31/A32 retain later
auth/hub/queue/schema consumer checks. A37/A38 remain implemented. V03–V06 and the assignment
business flow are still pending in their owning phases. Optional brokers are not required or
enabled; introduce only through an explicit opt-in configuration when their future adapters are
developed. No existing database, storage volume, key or credential was reset. Next: Phase 1.

### 6.5 Phase 1 persistence and domain evidence — 27 November 2026

**Status: ✅ Phase 1 passed.** Source identity: Phase 1 domain/persistence implementation through
`4b20c69` plus the accompanying final working-tree changes. Global SDK 10.0.404, runtime/EF Core
10.0.15 and OpenIddict 7.9.0; Windows 11 native tests and the existing SQL Server 2022 CU28 Linux
Compose instance. Both application images also build/publish under the pinned official Linux SDK
image and run as the existing non-root user.

- Backend: Identity/OpenIddict core stores and all planned business entities, entity configurations,
  unique receipts/claims, same-owner composite FKs, query indexes and SQL rowversion. Agent:
  independent SQLite queue/immutable receipts, UTF-8 byte-count constraint, case-sensitive identity,
  UTC-tick conversion and application-managed concurrency token.
- Normal EF CLI generated and reviewed `20261127110400_InitialDomain` and
  `20261127105558_InitialAgentPersistence`, including snapshots. Initial `Up` creates schema without
  dropping data; domain deletes are restricted while framework relationships retain their
  conventions. Generated array syntax was modernized to collection expressions for the strict SDK
  analyzers.
- Awaited hosted initialization checks connectivity/migration state and probes tables before
  serving. Migration opt-in defaults false; Compose explicitly enables it. Backend rejects system
  catalogs, gives initialization a one-minute cancellation budget and uses three provider-managed
  transient retries. Demo secrets stay in the ignored `.env` or standard user-secret/environment
  configuration. Seeding preserves password hashes, disabled users and existing client secrets;
  mismatched client secrets fail safely. No existing database/volume was reset.
- Domain tests cover all 36 state/trigger pairs, current ownership, disabled actors,
  state-preserving reassignment, terminal read-only behavior, immutable comments, UTC audit and
  revision advancement even at a fixed timestamp. Stateless generates Mermaid; a test compares all
  nine transition edges with the architecture diagram.
- Real SQLite file tests cover fresh migration, repeated startup, missing schema with migration
  disabled, identity case sensitivity/uniqueness, retained receipts after payload cleanup, stale
  claims, rollback, UTC sorting, invalid byte counts/identity FKs and receipt immutability. Real SQL
  tests use a unique fixture-owned database and cover migration/reinitialization, seed preservation,
  source/external and message uniqueness, rowversion/audit rollback, whole
  event/history/inbox/outbox/receipt transaction rollback, append-only history/ comments, ownership
  FKs, filtered pending-claim and operation-receipt keys, missing schema/system-catalog rejection
  and client-secret mismatch.
- Native hosts were checked on temporary HTTPS ports 5003/5004 with the approved CA and normal
  certificate validation: Backend 200 against `FieldEvents` with migration disabled; Agent 503 with
  `storeInitialized=true`, zero actual backlog and a Healthy Backend dependency. Temporary native
  processes and their isolated SQLite files were removed afterward. Compose Backend/Agent
  initialized the retained volumes and restarted successfully; SQL and its existing credentials were
  preserved.

**Commands and results:** `dotnet build FieldEventManagement.slnx -c Release --no-restore` passed
with zero warnings/errors;
`dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore` passed. Ordinary
`dotnet test` with `Category!=Integration` passed **133** checks (Backend 95, Agent 38). SQL-only
checks passed **9**. The full `Category=Integration` suite with `.runsettings` passed **21** checks
(9 SQL + 12 HTTPS deployment): no failed or skipped tests. Thus **154 distinct .NET checks** are
covered. Standard TRX reports remain under each test project's `TestResults/`.
`docker compose config --quiet`, `docker compose up --build -d backend agent` and restart passed.
Final
`dotnet test FieldEventManagement.slnx -c Release --no-build --settings .runsettings --logger trx`
passed all **154** checks together (Backend 116, Agent 38), with no failures/skips. Standard
`dotnet ef migrations has-pending-model-changes` with `--configuration Release --no-build` reported
no model/snapshot drift for either owning project. Frontend source/packages are unchanged; existing
deployment tests still verify the served client. Hosted CI and later business acceptance are not
claimed.

**Remaining gates:** Phase 2 owns real login/token endpoints and protection. Phase 3 owns
authenticated admission, canonicalization, forwarding, retries and retention. Phase 4/5 own
ingestion/business APIs, transaction orchestration and UI. Phase 6 owns actual notifications. Agent
readiness intentionally remains 503 until durable admission is implemented; initialized tables are
not an implemented delivery pipeline. Next: Phase 2.

### 6.6 Phase 2 authentication evidence — 27 November 2026

**Status: ✅ Phase 2 passed.** Source: `08333c6` plus this completion diff. Global SDK 10.0.404,
.NET/EF 10.0.15, OpenIddict 7.9.0, Angular 22.3.0, Node 24.21.0 and the existing SQL Server 2022
CU28 Compose instance. No local SDK installation, database reset, certificate-trust bypass or
publication.

Implemented and verified:

- Angular-only sign-in/sign-out, standard Identity password hashing/lockout, secure SSO cookie and
  antiforgery account APIs. No Razor pages, public registration or OAuth password grant. Root/client
  agent guidance, generator defaults and the installed ESLint rule enforce separate TS/HTML/SCSS
  files, including component test fixtures.
- Real code + S256 PKCE, exact registered redirects, signed API-audience JWTs, encrypted framework
  refresh/code tokens, explicit claim destinations, local token/authorization-entry validation and
  human/machine/role/resource probes. Invalid issuer/audience/signature/expiry, unsigned tokens,
  wrong/missing PKCE, plain PKCE, code replay, disabled users and unregistered redirects are
  rejected.
- Permanent OpenIddict authorization per fresh sign-in anchors validated session identity and the
  absolute deadline. Refresh and SSO retain it; clock advancement proves they cannot reset seven
  days. Logout revokes the current authorization and its push bindings, while another browser
  session stays valid. New host instances accept the original cookie/access/refresh tokens with
  persisted keys.
- Zero-leeway rolling refresh rejects consumed-token reuse and revokes its chain. A real SQL race
  exposed overlapping validation/redemption; the standard single-server concurrency limiter now
  covers the whole protocol request with a bounded queue, timeout and body size. The race test
  repeats ten concurrent redemption pairs. No custom token issuance/rotation implementation was
  added.
- The pinned Angular OIDC library stores tokens/claims in memory; its normal storage extension
  retains only nonce/PKCE correlation across navigation. Real browser checks verify Angular login,
  reload SSO, CSRF logout, storage/cache exclusion, automatic renewal against the real issuer using
  Playwright's clock, and rejected state/nonce responses. Fault-injection tests disable service
  workers to intercept protocol traffic; normal authentication tests retain them. Authentication
  traces/screenshots/video are disabled to avoid retaining secrets.
- Agent's official OpenIddict client and cache share one fetch across 20 callers, authenticate
  actual REST/gRPC probes, renew before expiry, reject bad secrets, prevent foreign-origin
  credential forwarding and recover after a bounded injected transport stall followed by a real
  issuer response. Library-wrapped cancellation is propagated as cancellation. Linux SDK checks
  repeat these tests through `https://backend:5001` while keeping the public issuer unchanged.
- Demo source caller credentials are provisioned in ignored operator input; Agent receives only
  SHA-256 digests. Real source checks prove payload SourceId spoofing fails, disabled/wrong/multiple
  keys fail, rate/body budgets apply and oversized chunked Kestrel requests return 413 with safe
  details. The source authentication probe does not acknowledge an event into the durable queue.

**Final commands/results:** locked `dotnet restore`, zero-warning Release build and
`dotnet format --verify-no-changes --no-restore` passed. Full
`dotnet test FieldEventManagement.slnx -c Release --settings .runsettings --logger trx` passed
**198** checks (Backend **149**, Agent **49**), zero failures/skips. Of these, **151** are ordinary
CI checks and **47** require provider/live services. The official Linux SDK image additionally
passed **3** real Agent lifecycle checks on the internal Compose route with strict TLS and only
required source/ public-CA mounts. Private keys and operator `.env` were not mounted for that run.

`npm run verify --prefix client` passed lint/type checks, **12** unit tests and production build.
Initial assets are **425.80 kB**, below the unchanged 500 kB warning budget, using standard lazy
routes and removing duplicated Bootstrap utilities already supplied by its grid bundle. Production
Edge checks passed **9/9** with Node's standard `--use-system-ca`; certificate validation stayed on.
Standard TRX reports are under each test project's `TestResults/`; the current HTML report is
`client/playwright-report/index.html` (generated with the standard `--reporter=list,html` option).

Compose build/start/config validation passed. A real JWT obtained before Backend restart still
returned **204** afterward, and public signing keys were unchanged. Both key directories are mode
**700**, owned by the non-root app UID **1654**. Existing SQL/SQLite/key volumes and prior
credentials were preserved. Optional one-off probe tooling was not used as a substitute for the
passing application provider/transport suites. Hosted GitHub Actions execution is not claimed.

**Scoped signoff:** A33/A34 and V04 pass for identity/session behavior. Phase 2 portions of V03/V05
and A35/A36 pass; actual ingestion, business, hub expiration/ origin/group behavior and push
delivery remain their explicit Phase 3–6 gates. No hub or push client exists to
disconnect/unsubscribe yet. At that checkpoint Agent readiness remained 503 until durable admission;
Phase 3 completion is recorded below.

### 6.7 Phase 3 implementation and verification — 27 November 2026

**✅ Implemented:** authenticated `POST /api/v1/source/events`, shared canonical payload v1 and
REST/protobuf mappings; durable UUIDv7 receipts; atomic logical capacity/storage-watermark
admission; bounded channel wakeup and hosted delivery lanes; fenced leases, recovery,
retries/Retry-After and persisted dead letters; configuration-selected REST/gRPC adapters with
shared machine tokens and one unauthorized-token renewal; separate operator summary/list/replay with
append-only audit; bounded Delivered-only cleanup preserving receipts/history. Broker mapping and
named options are skeletons: enabling either listener fails startup. The `future-brokers` Compose
profile has standard TLS/ACL configuration and no host ports; no broker listener or live broker
integration is claimed.

The shared JSON contract contains `DeliveryEnvelope(messageId, payload, payloadHash)` for REST;
protobuf carries the equivalent flattened business fields and scaled integer coordinates. Backend
must independently validate/hash either contract in Phase 4. Canonical JSON uses fixed order,
explicit nulls, default Utf8JsonWriter escaping, invariant decimal numbers without insignificant
zeroes, and UTC millisecond timestamps. It excludes message/receipt metadata. Shared
positive/negative vectors run independently in both host test projects.

**✅ Automated evidence:** the full .NET suite passes against the running trusted HTTPS stack and
SQL Server: **246 passed** (Agent 96, Backend 150), zero failures/skips. Agent tests cover
concurrent duplicate and distinct-key admission, count/byte boundaries, disk/storage rejection,
injected write/commit failure with no receipt, cleanup/reopen/tombstones, expired leases/stale
owners, permanent poison/retry exhaustion/Retry-After, audited replay, startup scanning/fallback
retry, bounded parallelism and cancellation recovery. Standard process-start tests also reject
invalid retry/scan/operator settings and enabling Mqtt/Amqp. REST adapters use a controlled
HttpMessageHandler through the real HttpClientFactory/bearer pipeline; gRPC
outcome/deadline/cancellation tests use a controlled CallInvoker, with actual protobuf serialization
checked by the shared vectors. These are scoped adapter checks, not Backend ingestion acceptance.

**✅ Local deployment evidence:** Compose builds, normal/optional-profile config validation and
non-root Agent startup pass. Existing volume/schema upgraded via `DurableQueueAudit`; no data or
volume reset. Readiness is now **200** when local admission is usable. With Backend stopped, source
intake returned **202**; after Agent restart the same request returned **202** with the identical
MessageId and original accepted timestamp. The outstanding payload remained measurable. Backend was
restored afterward. Switching the selected transport to REST, replaying the same dead letter and
returning to gRPC preserved its identity. Current Backend intentionally returns `grpc-Unimplemented`
/ `http-404` because ingestion was then scheduled for Phase 4; the queue retained those failures and
audit. This is historical Phase 3 evidence; section 6.8 records successful real Backend persistence
after Phase 4 implementation.

**✅ Tooling:** locked restore, strict Release build/Roslyn, standard `dotnet format` verification
and EF's Release `has-pending-model-changes` check pass. No new runtime/test package, SDK
installation, lint suppression, custom runner or TLS bypass was introduced. Operator secret was
generated only in ignored `.env`; Compose passes only its SHA-256 digest and ID to Agent. Default
operations access is disabled when its digest is absent.

**Scoped signoff:** Phase 3 and A07/A25/A29 pass. A03–A06 have passing Agent portions; full
SQL/business/dual-transport/live-client acceptance remains Phase 4. Outstanding work and dedup
receipts are preserved indefinitely for the demo; audit and tombstone growth can halt admission at
storage watermarks. SQLite I/O is synchronous even via async APIs, so transactions stay short with a
bounded busy timeout. Cleanup deletes at most 1,000 eligible payloads per interval and does not
promise immediate file shrinkage. Optional brokers were not started. At this historical checkpoint
Phase 4 was next; its completed gate is recorded in section 6.8.

### 6.8 Phase 4 mandatory live flow — 27 November 2026

**✅ P0 checkpoint:** external authenticated REST source → Agent SQLite → selected real gRPC/REST
adapter → Backend SQL transaction → dispatcher SignalR invalidation, generated-client grid refresh,
inbox and Material snackbar. All five Phase 4 implementation items and their scoped gate pass. No
mock business page or polling substitute is used. Workflow mutations remain **❌ Phase 5**;
ACK/presence/push remain **❌ Phase 6**. Git commit/tag and hosted CI execution are not claimed.

**Implementation:** `EventIngestionService` validates both protocols with the shared canonical
contract, derives the Agent from its JWT and verifies an enabled source grant. One SaveChanges
transaction persists New event/machine history, active dispatcher inbox and separate
NotificationDelivery/LiveInvalidation work. Unique source/external and MessageId constraints resolve
retries in a fresh context without duplicate side effects; transient/uncertain outcomes can retry
using the durable envelope identity. A matching duplicate acknowledges the incoming envelope ID
while returning the original EventId/stored receive time, including a retry through a fresh Agent
store. gRPC metadata timestamps preserve stored precision (round-trip format); canonical business
time remains millisecond precision. SQL failures map to retryable transport failures; gRPC Unknown
is conservatively retryable within the finite Agent budget.

The typed `/hubs/events` surface authorizes dispatchers, checks browser Origin and closes on
authentication expiry. Server-managed connection recipients recheck session eligibility before
sends. SQL rowversion/owner/expiry fence outbox claims and completion, recover expired claims and
retain exhausted work. Input bounds, scan/send/lease/retry settings use validated normal
appsettings. Current outbox completion records a SignalR attempt, not client ACK or push success.
The inbox survives missed sends and reconnect fetches current authorized state.

Angular retains the auth shell and lazily loads dispatcher grid/detail. Shared OIDC initialization
is awaited by the role guard. Generated Events/Notifications clients use the configured HTTPS API
origin. The signal store cancels stale reads, reconciles invalidations/reconnect, bounds
notification dedup history and clears private state on session end. Components keep named folders
and separate TS/HTML/SCSS. AG Grid uses stable IDs, keyboard Enter opens details, and paging is
server-bounded; server sorting/filtering is still Phase 5.

**✅ Automated evidence:** **257 .NET checks pass** (Agent 97, Backend 160), including real SQL
concurrency/uniqueness, conflicting identities, grant enforcement, machine/human/hub authorization,
established WebSocket closure on real JWT expiry, bounded reads, original duplicate receipts, lost
successful response, and mid-SaveChanges rollback of event/history/inbox/ outbox. The rollback test
forces one-command batches so earlier inserts execute before the injected outbox failure. Outbox
tests cover expiry recovery, stale owners, scheduled retries and exhaustion without deleting
payload. API host tests compare real OpenAPI paths/schemas to the exported snapshot. Both contexts
report no pending model changes; no schema migration was required for the existing tables.

**✅ Angular:** strict lint/type checking, **16 unit tests** and production build pass. Initial
assets are **454.48 kB**, within the unchanged 500 kB warning budget; AG Grid/SignalR feature code
is lazy. Store tests cover stale-read cancellation, notification deduplication, safe retry and
session-end cleanup.

**✅ Real browser evidence:** the full production Edge suite passes **12/12** in gRPC mode,
including prior authentication/renewal/state/nonce, trusted TLS, service-worker cache headers and
real two-version update regression. Phase 4 acceptance passes **3/3 again in REST mode**: source
event reaches SQL/grid/inbox/ snackbar without reload; Agent and Backend restart preserve the
original source receipt and deliver queued work on reconnect; SQL shutdown still permits durable
202/local readiness and the same event appears once after SQL recovery. Grid keyboard detail
navigation and initial Created → New history pass. Both transport modes were explicitly verified
from the running Agent configuration. Trace/video/ screenshots are disabled for credential-bearing
browser checks; TLS validation remains enabled. Tests restore stopped services and the original gRPC
profile.

**✅ Generated contract/tooling:** checked-in OpenAPI 3.0 and 32 generated SDK files, Generator
7.27.0 image digest, standard generator/Compose configuration, standard Prettier organize-imports
plugin and compiler checks. Repeated generation is byte-identical. OpenAPI 3.0 plus strict numeric
JSON avoid empty numeric-union models from this generator's 3.1 handling. A separate tool-only
Compose file avoids runtime secrets/dependencies and mounts only public inputs/output; CI uses host
UID/GID for build-artifact ownership and checks regeneration with git diff. No custom templates,
handwritten generated code, runner or analyzer suppression. The repeatable PowerShell source
simulator preserves its public JSON fixture and reads the API key only from caller environment. No
volumes/data were reset.

Phase 4 handoff target was Phase 5; completion is recorded in section 6.9.

### 6.9 Phase 5 role workflows and verification — 27 November 2026

**Status: ✅ implemented and gate passed.** Canonical behavior and the updated HTTP surface are in
[architecture](ARCHITECTURE.md#workflow-command-contract).

Completed role-filtered reads, bounded search/sort/paging, server dashboard aggregates, readable
audit/comment authors, enabled technician workloads, assignment/reassignment, all permitted state
transitions, priority and immutable comments. Request create/approve/reject/withdraw is
transactional; direct assignment and cancellation resolve pending requests. Technician available
summaries and request lists expose only their approved limited/own fields. Presence explicitly
reports unavailable; real presence/ACK/push remain Phase 6.

Angular has lazy role workspaces, mobile technician cards, dispatcher grid/totals, shared
details/history/comments, paged named technician selection for assignment and filtering,
available-title search, request decisions and persistent inbox reads. Standard typed Reactive Forms,
Material dialogs, generated API services, external component HTML/SCSS, aliases, cancellable reads
and server allowed actions are used. Conflicts refresh authoritative data and retain a comment draft
after a successful read; unknown command outcomes block new actions and retry the original operation
ID/input. Private client state and pending commands stay in memory and clear on session end. Browser
reload does not persist a pending command queue.

Command receipts commit with history/comments/requests, inbox and separate live outbox work.
Completed replays precede stale-version checks and recheck access. IDs are allocated before EF
retries. The standard EF migration `20261127203700_ScopeWorkflowNotificationsToCommandReceipts`
preserves existing rows, adds receipt identity/FK scope for notification deduplication and keeps the
ingestion/legacy filtered index. A real SQL regression first demonstrated a false conflict when two
actors reused one UUID; both now succeed independently. The migration upgrade test starts at the
actual preceding schema with stored receipts, inbox and accounts and verifies preservation and
repeat startup. Reversion limits for the former global index are documented in the architecture; no
data is deleted to make migration or initialization succeed.

| Verification gate                    | Result / evidence                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| ------------------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Native .NET build, Roslyn and format | ✅ Release build/test has no compiler/analyzer warnings or errors; `dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore` passes                                                                                                                                                                                                                                                                                                                                                                         |
| .NET suites                          | ✅ `dotnet test FieldEventManagement.slnx -c Release --settings .runsettings --no-restore --logger trx`: **269 passed**, Agent 97 + Backend 172; no skips                                                                                                                                                                                                                                                                                                                                                                    |
| Angular strict gates                 | ✅ `npm run verify --prefix client`: lint, application/tooling types, **21 unit/component tests** and production build pass under existing budgets                                                                                                                                                                                                                                                                                                                                                                           |
| SQL atomicity/concurrency            | ✅ Assignment/work/wait/resume/comment/reassignment/closure; approval-vs-approval and approval-vs-direct-assignment yield one winner; withdrawal/rejection/cancellation, stale tokens, rollback before commit and immutable comments verified against SQL Server                                                                                                                                                                                                                                                             |
| Operation recovery                   | ✅ Eight concurrent identical commands return one original outcome; changed-input reuse conflicts; non-transient lost commit response replays from a fresh context; a post-commit timeout triggers the real SQL execution strategy and resolves the committed receipt without duplicate history/inbox; old-owner replay is denied                                                                                                                                                                                            |
| Resource reads and aggregates        | ✅ Real JWT HTTP tests deny unassigned/old-owner detail/history/comments, redact obsolete inbox links, limit available/own-request fields, and verify workload/presence. A 31-event filtered set returns 10 page rows with full 31/11-critical/20-normal aggregates; invalid filters/sorts/pages are rejected                                                                                                                                                                                                                |
| Production browser, gRPC Agent       | ✅ **14 tests pass** in Microsoft Edge with trusted HTTPS, including existing auth/SW/cache checks, source ingestion, restart/reconnect, SQL outage and both Phase 5 workflows                                                                                                                                                                                                                                                                                                                                               |
| Production browser, REST Agent       | ✅ **5 event/workflow tests pass again** with REST selected; same business outcomes and durable/live behavior                                                                                                                                                                                                                                                                                                                                                                                                                |
| Real multi-user workflow             | ✅ Separate dispatcher and two technician contexts, mobile technician viewport; assignment before technician login, lost HTTP response with original-key retry, work/wait/resume/comment, readable author, live reassign/access removal, priority, close, named technician filter, totals and workloads; request withdraw/reject/approve, available removal for another technician, cancellation and unassigned priority refresh without a personal inbox recipient. No manual page reload used for workflow synchronization |
| Model and SDK drift                  | ✅ Both EF contexts report no pending model changes. Host OpenAPI paths/schemas match the snapshot; standard pinned generator regeneration is byte-identical across **47 files**                                                                                                                                                                                                                                                                                                                                             |

The public OpenAPI snapshot and generated Angular client include Phase 5 commands, request/version
fields, summaries, allowed actions, author names and available search. Migration designer/snapshot
output remains framework-generated; owned migration code follows enforced formatting/analyzers
without new suppressions. Runtime settings, package locks, framework versions and repository tooling
remain with their existing standard owners. No SDK install, custom runner/configuration, credential
output, TLS bypass, data/volume reset, staging, commit or publication. Local services are restored
with **gRPC** selected. These are local Windows/SQL/ Linux-container/Edge results; hosted CI and
independent human review are not claimed.

Next after this historical Phase 5 checkpoint: Phase 6; see current section 6.10.

### 6.10 Phase 6 notifications, presence and push — 28 November 2026

**Status: ✅ Phase 6 implemented and acceptance passed.** Automated/provider verification and
user-confirmed Windows dispatcher/technician notification receipt/physical-click routing passed,
including technician assignment/reassignment and old-owner access denial. Fully exited browser
behavior remains unverified; no universal guarantee is claimed. The delivery/security contract is
owned by [architecture section 8](ARCHITECTURE.md#8-notification-architecture).

Implemented durable ACK eligibility/deadline before SignalR, nonblocking fallback, fenced worker
completion and unique independent per-subscription work. ACK and read are separate owned endpoints;
late/duplicate ACK cannot regress completion. Multi-tab presence rechecks real session/user/token
eligibility. Push enrollment uses explicit SwPush permission, authenticated real authorization
bindings, protected endpoint/key storage, public-DNS/provider allowlisting and TLS socket pinning.
Native library VAPID/AES128GCM handles encoding. Logout revokes its server binding independently of
browser cleanup; other sessions remain eligible. Offline logout reports unconfirmed revocation;
account changes cannot transfer endpoints.

Angular has named external-template/style push preferences and public notification landing
components, cancellable private stores and generated APIs. The actual received notification has only
generic text, UUID tag and, at that time, a `/notifications` target; validated OIDC state returned that allowed target
to the role inbox. A real-provider navigation check exposed URL-encoded additional state from the
pinned OIDC library; the callback now compares its encoded known target, with authenticated/denied/
foreign-state regression coverage. No arbitrary redirect is accepted.

The normal EF migration adds nullable durable ACK fields and widens columns for Data Protection
ciphertext. Existing SQL migration/repeat-initialization tests continue to verify preservation.
Normal startup retains VAPID and persisted key state; no data resets, SDK installation, analyzer
suppression, custom test runner or secret-bearing source/configuration was introduced.

| Gate                                            | Result / exact scope                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                     |
| ----------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| .NET                                            | ✅ `dotnet test FieldEventManagement.slnx -c Release --settings .runsettings --no-restore --logger trx`: **313 tests** (Agent 97, Backend 216), no skips; real SQL/SQLite/authentication/TLS integration plus deterministic provider boundary tests                                                                                                                                                                                                                                                                      |
| Angular                                         | ✅ `npm run verify --prefix client`: strict zero-warning lint, application/tooling types, **33 unit tests**, production build                                                                                                                                                                                                                                                                                                                                                                                            |
| Native style/analyzers                          | ✅ Normal Release build enforces Roslyn; `dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore` passes                                                                                                                                                                                                                                                                                                                                                                                               |
| SQL models and generated contract               | ✅ Both contexts' `dotnet ef migrations has-pending-model-changes --configuration Release --no-build` report no changes; pinned `npm run generate:api --prefix client` is byte-identical across **52 files**; host OpenAPI tests match exported contract                                                                                                                                                                                                                                                                 |
| Deterministic notification checks               | ✅ ACK before SignalR returns; crashes before send/after send before bookkeeping; no subscription; connected no ACK; two independent device retries/Retry-After; 404/410; stale leases; late ACK suppression; SSRF/DNS rebinding; standard library encryption/status handling; own-user ACK/read; session expiration/revocation/other session preservation; explicit permission, failed unsubscribe, offline logout and stale asynchronous completion                                                                    |
| Production browser regression                   | ✅ `npm run test:browser --prefix client -- --grep-invert '@provider' --workers=1`: **16 tests**, trusted Edge/HTTPS, gRPC Agent, real auth/SW/cache/restarts/SQL-outage/workflows plus multi-session presence and ACK/read separation                                                                                                                                                                                                                                                                                   |
| Real external provider                          | ✅ `npm run test:browser --prefix client -- notifications.spec.ts --grep '@provider' --workers=1`: **1 test**, Microsoft Edge on Windows, isolated persistent profile, real Windows push provider, valid VAPID, permission granted; all app tabs closed, blank tab keeps browser running; actual encrypted notification read via native service-worker notification API; actual payload target then login opens inbox; no fake push or injected push event                                                               |
| Windows notification receipt, regular Edge      | ✅ User confirmed receipt on 28 November 2026 after enabling push in their regular Edge profile, closing the application tabs and keeping Edge open on a new tab. A fresh source event returned HTTP 202; SQL showed no inbox ACK, five subscription deliveries and five provider acceptances without errors. Confirmation is manual user evidence of Windows presentation, distinct from automated browser receipt                                                                                                      |
| Physical Windows notification click, dispatcher | ✅ User clicked the actual notification and reported final URL `https://localhost:4300/dispatcher/events` on 28 November 2026. The fresh source event returned HTTP 202; all five delivery rows were provider-accepted and the inbox was subsequently ACKed. This is user-confirmed physical click/navigation, separate from automated target/login coverage; no new manual login challenge was established                                                                                                              |
| Technician assignment, Windows receipt/click    | ✅ Dedicated source fixture returned HTTP 202; dispatcher assignment returned HTTP 200 with Assign → Assigned history. One subscription delivery was provider-accepted without error. User clicked the Windows notification and confirmed they could see/open the assigned event                                                                                                                                                                                                                                         |
| Technician reassignment and authorization       | ✅ Dispatcher reassigned the fixture to technician 2 (HTTP 200). Separate real sign-ins proved technician 1 direct detail GET returns HTTP 404 with assignment link absent, while technician 2 can open detail. Dispatcher then waited for technician 1's authoritative Offline presence and reassigned it back (HTTP 200); one new push delivery was provider-accepted without error. User confirmed opening the reassignment notification and event again. The fixture currently belongs to technician 1 intentionally |
| Environment limitations                         | Fully terminated browser delivery was not tested and remains browser/OS dependent. Physical clicks were performed and confirmed by the user in regular Edge; `node_repl` was unavailable for desktop automation. These limitations do not negate the passed closed-tab/manual scenarios                                                                                                                                                                                                                                  |

Local ignored evidence is in `artifacts/phase6-*.log` and normal per-project TRX outputs. Runtime
profile: Windows host, SQL Server 2022/Linux Compose, .NET SDK 10.0.404 / EF 10.0.15, Angular 22.3,
Playwright 1.65.1 Edge channel; client `https://localhost:4300`, Backend `https://localhost:5001`,
Agent `https://localhost:5002`; system-trusted CA with certificate checks enabled. Observed
browser/OS: Edge **158.0.4370.45**, Windows NT **10.0.26300.0**; Playwright persistent context uses
the configured default headless mode with background networking enabled. Real provider enrollment
returned HTTP 200 against a `notify.windows.com` host. No endpoint capability, key, credential or
token is retained in this document.

Verification sequencing correction: a .NET rerun initially overlapped the browser SQL-outage
scenario and failed on intentionally closed shared SQL connections. The final SQL test run executes
after browser outage/restart scenarios. The expanded browser suite also reached the real per-IP
login limit; its new login helper retries only HTTP 429 within a bounded window and fails other
login errors, without changing server limits. Two import ordering findings were fixed through native
`dotnet format`; no checks weakened. Hosted CI and independent human review remain unclaimed. Local
services retain **gRPC** transport. Git staging/commit/tag/publication remains user-controlled.

Next after this Phase 6 checkpoint: Phase 7; current completion evidence is in section 6.11. Phase 6
acceptance remains passed in the recorded environment.

### 6.11 Phase 7 frontend quality and integration — 28 November 2026

**Status: ✅ implemented and Phase 7 acceptance passed.** Existing Phase 4–6 behavior and the
user-confirmed Phase 6 Windows notification checks remain separate evidence.

The pinned Generator 7.27.0/Angular 22.3 configuration and normal CI generation/diff steps are
retained. Native ASP.NET endpoint metadata now documents shared auth, read, workflow, push
enrollment and ACK/read ProblemDetails responses. A host test checks unique/nonempty business
operation IDs, stable command/enrollment IDs, UUID operation IDs, command enums, inbox ACK booleans
and typed error content. The actual host OpenAPI snapshot was exported and its SDK regenerated
without manual output edits; a second generation is byte-identical across 52 files.

`ThemePreference` owns light/dark user preference only. It applies Material's supported color-scheme
tokens and AG Grid's native `data-ag-theme-mode`, follows system preference until explicitly chosen
and tolerates blocked localStorage. The only stored value is non-sensitive `field-events-theme`;
credentials and private queues remain unpersisted. Material surface/text/outline tokens replace
fixed feature colors. Existing Bootstrap grid-only import and Community grid modules remain; no paid
grid modules, global Bootstrap reset or JavaScript added.

Native skip-link focus, routed workspace focus, active navigation semantics, wrapping toolbars/cards
and bounded grid/table layout support keyboard/mobile/ tablet use. Real browser checks found that an
assignment trigger remained disabled when Material restored focus after cancellation; the native
`beforeClosed` event now releases preparation state before closing finishes. The error/retry check
blocks workers in its test context so native Playwright routing receives the injected fault.
Separate production-worker/update/provider suites still verify the actual Angular service worker;
this is not mocked worker acceptance.

`EventConnection` refreshes authorized snapshots on window focus and tears down its listener with
the workspace. Its unit suite covers initial failure/retry, listener registration before start,
reconnect reconciliation, malformed hints, logout and retry cancellation. Existing switchMap
snapshots cancel stale requests when live invalidations arrive during a fetch; no private entity
payload buffer or second policy store was introduced. A new store regression proves invalidation
cancels the older snapshot and logout cancels its replacement. Inbox UUID merge, ACK/read separation
and server-side paging/filtering remain unchanged. Auth status and message signals now expose
readonly views with private writable owners.

Available-title search uses the pinned stable Signal Forms `FormField`/`FormRoot` and schema-owned
maximum length; DOM submission/invalid-input coverage verifies native navigation prevention,
filtering and bounds. Existing typed Reactive Forms retain coherent command, authentication and
Material selection behavior; no unrelated form rewrite or custom directive/submit wrapper was
introduced.

| Gate                                  | Evidence                                                                                                                                                                                                                                                                                                                                                           |
| ------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Clean client restore                  | ✅ `npm ci --prefix client` with unchanged package/lock pins                                                                                                                                                                                                                                                                                                       |
| Client verification                   | ✅ `npm run verify --prefix client`: zero-warning lint, strict application/tooling types, **40 unit/component tests**, production build under existing budgets                                                                                                                                                                                                     |
| .NET / contract regression            | ✅ `dotnet test FieldEventManagement.slnx -c Release --settings .runsettings --no-restore --logger trx`: **314 passed** (Agent 97, Backend 217), no skips; standard build has zero warnings/errors                                                                                                                                                                 |
| Generated API                         | ✅ Export from actual updated Backend, native host path/schema equality and targeted contract test; `npm run generate:api --prefix client` repeated with hashes identical across **52 files**; unchanged pinned CI regeneration/diff steps                                                                                                                         |
| Formatting / models                   | ✅ Native `dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore`; both EF contexts report no pending model changes                                                                                                                                                                                                                             |
| New frontend browser checks           | ✅ **3 tests** against production output: 390px mobile and 768px tablet; body text contrast at least 4.5:1 in both themes, persisted theme, live AG Grid color change, skip link, Enter-to-detail, route focus, dialog Escape/focus return, injected API 503/retry, native search and focus-triggered refresh; no page exceptions observed in authenticated checks |
| Broader browser regression / provider | ✅ `npm run test:browser --prefix client -- --grep-invert '@provider' --workers=1`: **19 passed**, including all prior auth/SW/cache/restart/SQL-outage/workflow/presence/inbox scenarios. Separate `notifications.spec.ts --grep '@provider' --workers=1`: **1 passed**, real provider receipt with app tabs closed plus actual target/login/inbox navigation     |

Local evidence: ignored `artifacts/phase7-*.log`, per-project TRX outputs and the normal Playwright
test-results directory. Environment and TLS remain the same as section 6.10. A local test restart
was initially rejected as deployment; read-only inspection proved existing services bind to loopback
only, and approval review then accepted the reversible refresh of those Backend/client test
containers. No volume/data reset, SDK installation, dependency upgrade, new runner/config schema,
stage, commit, remote deployment or hosted-CI execution is claimed. Accessibility checks cover the
recorded paths and body contrast, not an exhaustive screen-reader/WCAG certification. Fully exited
browser push remains unverified.

Next after this Phase 7 checkpoint: Phase 8; current local handoff and remaining hosted-CI status
are recorded in section 6.12.

### 6.12 Phase 8 failure matrix, handoff and demo — 28 November 2026

**Status: ✅ Phase 8 complete for the user-approved scope.** Local clean-checkout, transport,
failure and handoff checks passed. **◇ Hosted GitHub Actions execution is optional later**,
explicitly deferred by the user on 28 November 2026; it is not a required Phase 8 gate. `git remote`
returns no configured remotes and no hosted run is claimed. No commit, push, external repository
creation or workflow dispatch was performed. Fully exited browser push and independent candidate
certification remain explicitly unclaimed limitations, not substitutes for the user-confirmed
supported-browser scenarios.

Changes: the existing GitHub workflow retains fast .NET/Angular gates and adds isolated Grpc/Rest
integration jobs. Each generates and masks runner-only secrets, uses standard Compose .env and
native Node env-file handling, generates/trusts runner-only TLS, grants the framework-provided
non-root runtime group read access to its server key, starts SQL/Agent/Backend/client and runs all
.NET then browser failure suites sequentially. Standard TRX artifacts are retained; keys/.env are
excluded. External provider/physical Windows checks remain separate. No custom config schema, test
runner, environment loader or setup wrapper was introduced. The workflow passed actionlint 1.7.12
including its shell checks; validation is not a claim that GitHub executed it.

Actual-process Backend startup coverage now includes invalid issuer/SPA origin,
access-token/exchange timeout, ACK deadline, lease duration, attempts, presence interval and
enabled-but-invalid push settings. Options fail before database/key or listener startup without
printing secret markers. New machine integration uses the real issuer and HTTPS REST/HTTP2 gRPC
ingestion: after controlled cache clock advancement, a renewed token persists a new event and
accepts the same envelope through both transports without duplicates; two token requests total.

A separate local clone was made from `bdb8927` plus the task working-tree changes. It began without
bin/obj/node_modules or .env/private keys. Only the public test CA was supplied for integration
requests; operator test credentials were passed in the process environment to the already-running
local SQL/Compose stack. Locked restore, generated SDK/no-diff, strict Angular build and every .NET
suite passed from this checkout. This proves fresh source/tooling and fresh isolated fixture DBs,
while preserving existing user volumes; it does not claim a new machine's trust setup or a hosted
runner execution. Logs are ignored local evidence.

| Check                                     | Actual result / evidence                                                                                                                                                                                                                                                             |
| ----------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Clean .NET restore/build/full suites      | ✅ `dotnet restore ... --locked-mode`; `dotnet test FieldEventManagement.slnx -c Release --settings .runsettings --no-restore --logger trx` from the fresh clone: **324 passed**, Agent 98 + Backend 226, no skips; real SQL/SQLite/issuer/TLS plus deterministic failure boundaries |
| Later-feature startup / renewed consumers | ✅ Backend StartupValidationTests **19 passed** (including 9 added cases); renewed actual REST/gRPC consumer case passed; these are included in the full count, not additional suites counted twice                                                                                  |
| Clean client / generated API              | ✅ `npm ci --prefix client`, pinned generator plus `git diff --exit-code -- client/src/app/api/generated`, `npm run verify --prefix client`: **40 tests**, strict lint/types and production build; 52 generated files remain deterministic                                           |
| gRPC production browsers                  | ✅ **19 passed** using the actual Agent gRPC selection, covering auth/SW/update/cache, restart/SQL outage recovery, workflows, mobile/tablet/themes/focus, presence and ACK/read                                                                                                     |
| Actual external provider                  | ✅ **1 passed** again with real encrypted provider receipt after app tabs close plus payload-target/login/inbox navigation; earlier user-performed dispatcher/technician Windows clicks remain in section 6.10                                                                       |
| REST selection and full matrix            | ✅ **324 .NET tests passed** again with REST selected; **19 production browser tests passed** in REST mode as well                                                                                                                                                                   |
| Cross-transport identity                  | ✅ The saved source fixture accepted in gRPC mode returned the identical original source receipt after Agent was recreated with REST; the renewed-machine integration separately exercises the same envelope across actual Backend REST/gRPC                                         |
| Format/model and final service checks     | ✅ Native format gate passes; both EF contexts report no pending model changes. Agent restored to **Grpc**, Backend/Agent readiness and client respond HTTP 200; the stable cross-transport fixture has exactly **one SQL event**                                                    |
| CI definition                             | ✅ Existing workflow plus Grpc/Rest jobs passed actionlint/ShellCheck; ◇ hosted execution optional later by user decision; no remote configured or hosted run claimed                                                                                                                |
| Requirements/docs/review                  | ✅ README setup, native/Compose/migrations, shell equivalents, troubleshooting, explicit destructive-reset procedure (not run), demo sequence, package/decision references and human/AI review record reconciled; architecture keeps broker/offline limitations explicit             |

The final local .NET/browser matrix runs sequentially around database outages. No
credentials/private keys were copied into the fresh checkout, logs, sources or reports.
Runtime/software/profile versions remain those in section 6.10. Exact run outputs are in
`artifacts/phase8-*.log`, native TRX and standard Playwright results; this record distinguishes
implementation review, local commands, real provider receipt and user-performed Windows clicks.
Hosted CI remains optional and unexecuted; it cannot be marked passed from those local results. No
repository data/volume reset was performed.

## 7. Definition of done and handoff

A task is done only when code exists, relevant tests execute successfully, error/authorization paths
are handled, docs match behavior and any limitation is explicit. Mandatory assignment flow is a hard
gate; full role workflows, real Web Push demonstration and dual internal transport are selected
extra scope. Offline sync and external MQTT/AMQP remain design/skeleton. The repository contains the
application projects, README, architecture decisions, tests and scoped evidence. AGENTS.md owns
repository guidance; avoid duplicating canonical business rules across documents. Later open quality
findings remain tracked independently of the recorded phase completion.

## 8. Human review and AI assistance record

### Review participation

| Review / participation                      | Recorded scope                                                                                                                                                                                                    |
| ------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| User implementation review                  | Requested native framework tooling/configuration, global SDK, direct Roslyn checks, normal EF migrations and Angular external files/component folders/aliases; implementation was corrected to those requirements |
| User runtime verification, 28 November 2026 | Confirmed actual dispatcher and technician assignment/reassignment Windows notification receipt/click and opening the authorized event                                                                            |
| Codex critical checks                       | Reviewed authorization, retries/fences, idempotency, migrations, generated contracts, focus/cleanup, secret boundaries and recorded test outcomes; this is AI-assisted review                                     |
| Independent candidate code review           | Not certified by these tests or AI assistance; the submitting candidate must understand and defend the code/design and review final changes                                                                       |

### Assistance and evidence boundaries

Codex assisted with planning, scaffolding, package compatibility checks and test implementation.
Initial dependency pins were checked against actual restore constraints; the protobuf pin was
corrected after a reported downgrade. Strict lint findings were fixed without suppressions.
Container startup, production frontend build and SQL TLS connectivity were verified separately from
business acceptance. Authentication and the initial event business flow have passing evidence; Phase
5 workflows and Phase 6 automated/provider verification are recorded separately from user-confirmed
dispatcher and technician Windows receipt/click acceptance. Phase 6 is passed in the documented
browser-running environment. Phase 8 records final clean-checkout, transport, CI-configuration and
handoff evidence separately; hosted GitHub execution is optional later, and independent human
certification is not inferred from local checks.
