# Application QA test plan

This is the canonical coverage and execution plan for **QA Planner** and **Playwright QA Tester**.
It plans checks; it does not declare the application passed. Durable acceptance evidence belongs
in [quality review](QUALITY_REVIEW.md) and the changelog; local implementation plans are optional.
Product behavior and theoretical features remain
owned by [docs/ARCHITECTURE.md](ARCHITECTURE.md); setup remains owned by
[Application verification](APPLICATION_SETUP.md#verification).

Agent profiles: [QA Planner](../.github/agents/qa-planner.agent.md) maintains cases and gaps;
[Playwright QA Tester](../.github/agents/playwright-qa-tester.agent.md) executes selected cases and
reports defects. Neither profile runs automatically. The tester may add missing automation when
explicitly asked to implement a plan; production fixes remain a separate task.

## Scope and prerequisites

- Use the pinned `@playwright/test` runner, existing [configuration](../client/playwright.config.ts)
  and [specs](../client/e2e/). The current default is Microsoft Edge at
  `https://localhost:4300`; resolve `FIELD_EVENTS_CLIENT_URL` against the actual target first.
  Desktop, tablet and 390-pixel mobile checks are selected by the relevant specs; do not assume
  cross-browser coverage or accessibility certification from an Edge run.
- Record source revision **and dirty working-tree scope**, actual served build and browser/OS.
  Build success does not prove that the running server serves that build. Preserve concurrent user
  work, or use an explicitly recorded task-only build when it blocks verification.
- Use the production HTTPS client/Backend/Agent with trusted certificates and ready services. Follow
  root setup instructions; never disable TLS checks. A dev server is insufficient for worker/cache
  acceptance. `application-update.spec.ts` additionally needs the native production output from
  `npm run build --prefix client`, because its isolated HTTPS fixture reads `client/dist/`.
- Supply dispatcher, technician and second-technician demo email/password variables, source API key
  and `FIELD_EVENTS_AGENT_URL` as required by the selected specs. See
  [setup verification](APPLICATION_SETUP.md#verification) for environment setup. Do not print secrets or save
  login state/token exchanges to reports. `npm` does not automatically load the root `.env`; Node's
  native `--env-file=.env` alternative is shown below.
- Running business tests creates demo events, comments, requests and sessions. Use the authorized
  local/test environment. Service/SQL outage groups require an isolated stack or existing explicit
  authorization for that impact; they must not overlap .NET integration suites or other QA runs.
- Reuse fixture-generated unique IDs and supported scoped cleanup. Never reset shared databases or
  volumes to make a run repeatable. Record remaining fixtures when a safe deletion API is absent.
- Before execution, review relevant [error-memory lessons](../.github/memory/errors.md) and actual
  fixture cleanup. Resolve reversible local prerequisites within the authorized scope; missing
  information/impact authorization blocks dependent tests, not independent groups.

## Case inventory and expected results

Case IDs are planning/report references, not custom test attributes or a second test runner.
Recheck each mapping against source when a spec changes. **Existing automation** below means the
test exists; the run status starts **Not run** until current execution establishes an outcome.

| ID    | Area / role                       | Setup and action                                                                                                              | Expected observable result                                                                                                          | Existing automation / evidence boundary                                                                                                                                                                                           |
| ----- | --------------------------------- | ----------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| QA-01 | Public bootstrap                  | Open production client with Backend ready; follow a deep link and keyboard skip link                                          | Connection is reported accurately; SPA route loads; keyboard focus reaches main content                                             | [workspace.spec.ts](../client/e2e/workspace.spec.ts); browser/hosting evidence                                                                                                                                                    |
| QA-02 | Hosting / worker                  | Inspect manifest/worker/entry responses and service-worker registration                                                       | Worker registers on the client origin; cache/security headers match policy                                                          | [workspace.spec.ts](../client/e2e/workspace.spec.ts); actual production hosting                                                                                                                                                   |
| QA-03 | Dispatcher authentication         | Sign in, reload through SSO, inspect browser storage, then sign out                                                           | Correct workspace and session; tokens stay out of persistent storage; server logout/CSRF flow succeeds                              | [authentication.spec.ts](../client/e2e/authentication.spec.ts); authentication traces/screenshots/video stay off                                                                                                                  |
| QA-04 | Renewal and negative OIDC         | Exercise real renewal after navigation; inject mismatched redirect state/nonce                                                | Renewal uses the issuer; invalid responses are rejected rather than creating a session                                              | [authentication.spec.ts](../client/e2e/authentication.spec.ts); real issuer plus explicitly controlled negative responses                                                                                                         |
| QA-05 | Source → dispatcher               | Submit a unique source report, repeat it and submit changed conflicting content                                               | Accepted report reaches grid/inbox/snackbar without reload; replay creates no duplicate; changed content conflicts                  | [event-ingestion.spec.ts](../client/e2e/event-ingestion.spec.ts), `external source reaches SQL` case; real Agent/Backend flow                                                                                                     |
| QA-06 | Dispatcher + two technicians      | Assign without technician presence, start/wait/resume/comment, reassign, change priority and close                            | All valid actions reconcile live; old assignee loses private access; current assignee sees authorized data                          | [event-workflow.spec.ts](../client/e2e/event-workflow.spec.ts); offline assignment means absent presence, not offline business sync                                                                                               |
| QA-07 | Uncertain command outcome         | Lose the first command response, then retry the original action                                                               | Original operation identity recovers the result; no duplicate business action/history                                               | [event-workflow.spec.ts](../client/e2e/event-workflow.spec.ts); controlled response loss with real command execution                                                                                                              |
| QA-08 | Requests / availability           | Withdraw, reject and approve requests across two technicians; cancel the event                                                | Decisions respect current versions; available lists and authorized roles reconcile without reload                                   | [event-workflow.spec.ts](../client/e2e/event-workflow.spec.ts); multi-context UI checks                                                                                                                                           |
| QA-09 | Technician dashboard              | Expand assigned-event row, follow detail link, reassign and cancel while monitoring dashboard                                 | Correct scoped active list, status/priority and links; live removal/addition; collapse removes child; mobile page does not overflow | [technician-dashboard.spec.ts](../client/e2e/technician-dashboard.spec.ts); bounded UI list. Row paging, cancellation and read retries also have component coverage; do not claim browser paging was tested unless added/executed |
| QA-10 | Notification destination / access | Open an event notification URL signed out; sign in as permitted dispatcher and unrelated technician                           | Same event survives login; authorized detail opens; unrelated user sees unavailable state without event content                     | [notifications.spec.ts](../client/e2e/notifications.spec.ts); navigation/access evidence, not an OS click                                                                                                                         |
| QA-11 | Multi-session presence            | Connect two sessions for one technician, close one, then the other                                                            | Online remains after one closes and becomes Offline after the last connection expires                                               | [notifications.spec.ts](../client/e2e/notifications.spec.ts); not proof of message receipt                                                                                                                                        |
| QA-12 | Inbox ACK versus read             | Receive/merge notice, mark read and refresh a new snapshot                                                                    | Receipt ACK and read status remain separate and durable                                                                             | [notifications.spec.ts](../client/e2e/notifications.spec.ts); real UI/API behavior                                                                                                                                                |
| QA-13 | Keyboard / tablet / mobile        | Exercise skip navigation, grid Enter, dialogs/focus, themes, mobile filters and focus refresh; inject an API read outage      | Usable controls/focus, persistent theme, visible recovery and refreshed authorized data                                             | [frontend-quality.spec.ts](../client/e2e/frontend-quality.spec.ts); route-injected outage is not real service/SQL downtime                                                                                                        |
| QA-14 | Two-version worker update         | Native client build and trusted TLS; run isolated release-A/release-B fixture, then choose Reload                             | Current page remains coherent until user reload; new version activates; private API/identity URLs are not cached                    | [application-update.spec.ts](../client/e2e/application-update.spec.ts); isolated HTTPS fixture, not a shared deployment swap                                                                                                      |
| QA-15 | Agent/Backend restart             | In authorized isolated stack, accept source work, restart services and recover                                                | Durable backlog survives; healthy reconciliation delivers without losing accepted work                                              | [event-ingestion.spec.ts](../client/e2e/event-ingestion.spec.ts), `survives Agent and Backend restart`; disruptive group                                                                                                          |
| QA-16 | Real SQL outage                   | In authorized isolated stack, stop SQL, submit source report, restore SQL                                                     | Agent acceptance remains durable; business delivery resumes after recovery                                                          | [event-ingestion.spec.ts](../client/e2e/event-ingestion.spec.ts), `SQL outage`; disruptive group                                                                                                                                  |
| QA-17 | Real push provider                | Valid VAPID/enrollment; close app tabs but keep Edge alive; create fresh event                                                | Actual encrypted browser notification contains correct event target; login reaches that event                                       | [notifications.spec.ts](../client/e2e/notifications.spec.ts), `@provider`; blank tab keeps browser running; no physical OS click                                                                                                  |
| QA-18 | Fully exited Edge / Windows       | Real permission, retained test profile, zero Edge processes before fresh dispatch; human observes and clicks new notification | New Windows presentation before manual reopen, physical click, correct event detail and correlated workspace ACK                    | [closed-browser-push.spec.ts](../client/e2e/closed-browser-push.spec.ts), `@provider @closed-browser @manual`; explicit human gates; provider acceptance alone is insufficient                                                    |
| QA-19 | Boundary / theoretical bonus      | Review offline cache/queue/replay design against current source                                                               | Design remains clearly theoretical; do not expect offline business writes or broker listeners to work                               | [offline design](ARCHITECTURE.md#offline-technician-synchronization--future-design); documentation review only, not a runtime acceptance case                                                                                     |

This inventory targets the whole application but is not a claim of exhaustive combinations.
Record missing negative cases, viewport/browser combinations and unautomated interactions as gaps.
Real SQL concurrency, domain transition matrices and protocol-level security need the complementary
.NET suites documented in the application setup guide; browser QA alone does not establish those guarantees.

## Execution groups and commands

Run from the repository root with the selected process environment. Use one worker and normal
Playwright assertions/retries; do not use `--update-snapshots`, TLS bypasses or weakened expectations
to turn failures into passes. `--list` discovers tests without launching browser scenarios:

```powershell
npm run test:browser --prefix client -- --list
```

### Smoke and routine regression

Run smoke first, then the baseline. The baseline includes authorized demo-data changes but excludes
real provider and service/SQL restart scenarios:

```powershell
npm run test:browser --prefix client -- workspace.spec.ts --workers=1
npm run test:browser --prefix client -- authentication.spec.ts frontend-quality.spec.ts event-workflow.spec.ts technician-dashboard.spec.ts notifications.spec.ts --grep-invert '@provider' --workers=1
npm run test:browser --prefix client -- event-ingestion.spec.ts --grep 'external source reaches SQL' --workers=1
```

For Node 24 loading the ignored root `.env` without sourcing it as shell code, an equivalent
invocation is shown below. Adjust URLs to the actual configured stack, keep the existing trusted CA,
and never echo the environment:

```powershell
$env:NODE_OPTIONS='--use-system-ca'
$env:FIELD_EVENTS_CLIENT_URL='https://localhost:4300'
$env:FIELD_EVENTS_AGENT_URL='https://localhost:5002'
node --env-file=.env client/node_modules/@playwright/test/cli.js test --config=client/playwright.config.ts workspace.spec.ts --workers=1
```

For QA-14, build native client output if needed, then run its isolated fixture:

```powershell
npm run build --prefix client
npm run test:browser --prefix client -- application-update.spec.ts --workers=1
```

### Authorized resilience group

QA-15/16 stop/restart shared services. Confirm the target is isolated or that existing authorization
covers these interruptions; keep other fault and .NET integration suites stopped. Read fixture
cleanup first and verify readiness afterward:

```powershell
npm run test:browser --prefix client -- event-ingestion.spec.ts --grep 'survives Agent and Backend restart|SQL outage' --workers=1
```

The broad command `--grep-invert '@provider'` **also selects these disruptive tests**. Use it only
when the whole non-provider scope and its environment impact are authorized; it is not the routine
baseline command above. It is the existing isolated-CI regression selection.

### Real-provider and manual groups

Run QA-17 separately from deterministic CI. QA-18 additionally requires the interactive Windows
procedure in [fully exited Edge acceptance](APPLICATION_SETUP.md#fully-exited-edge-acceptance-on-windows):

```powershell
npm run test:browser --prefix client -- notifications.spec.ts --grep '@provider' --workers=1
npm run test:browser --prefix client -- closed-browser-push.spec.ts --workers=1
```

Never terminate the user's Edge session or manufacture human confirmation files. Missing real
permission/user participation blocks the dependent manual step. A successfully enrolled/send run
with no observed notification is a failed receipt acceptance, even if the provider accepted it.
Record the conditions and actual result; do not relabel a timeout as delivery.

## Run report and defect template

Maintain the reusable plan separately from run history. An execution report may be saved to ignored
`artifacts/qa/<run-id>/report.md`; store only sanitized evidence. Summarize lasting acceptance in the
existing implementation record when requested. Use standard Playwright reporters/artifacts rather
than a custom runner or result schema.

```markdown
# QA run <run-id>

Date/time with timezone:
Target and source revision / dirty scope / served build:
Browser / OS / viewport:
Selected case IDs, exclusions and prerequisite outcome:
Exact commands and exit codes:

| Case ID | Passed / Failed / Blocked / Not run | Actual result and evidence | Cleanup |
| ------- | ----------------------------------- | -------------------------- | ------- |

## Defects

- Priority / case ID / title:
- Minimal reproduction, role and fixture IDs:
- Expected versus actual result:
- Sanitized assertion/response or approved visual evidence:
- First failure and any focused rerun outcomes:
- Likely owning file/symbol, if established; label inferred causes:

## Limits and recovery

Unexecuted areas and blocked prerequisites:
Provider versus browser versus OS/human evidence:
Restored services, retained demo fixtures and cleanup problems:
Next focused checks or implementation handoff:
```

**Passed** requires the selected case's observed result and assertions. **Failed** means an executed
assertion/acceptance failed; identify whether its cause is established as application, test or
environment. **Blocked** means a prerequisite prevented meaningful execution. **Not run** means it
was outside the executed scope. Preserve first failures and report flakiness separately; do not hide
them behind a successful rerun. A partial run cannot be summarized as whole-application approval.
