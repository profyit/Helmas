# Quality review — deferred findings

**Review date:** 28 November 2026  
**Status:** Four open findings; fixes deferred by user request.

This report records the review performed using the repository's
[server](../.github/agents/server-architect.agent.md),
[client](../.github/agents/client-architect.agent.md),
[code](../.github/agents/code-review.agent.md) and
[documentation](../.github/agents/documentation-maintainer.agent.md) review guides.
It is a work record, not a change to the [architecture](../ARCHITECTURE.md).

The findings are derived from source inspection. The failure scenarios below were
not independently reproduced with live SQL outages or browser interactions during
this review. No application files or live state were changed.

## Open findings

| ID    | Priority    | Finding                                                       | Status  |
| ----- | ----------- | ------------------------------------------------------------- | ------- |
| QR-01 | P1 — high   | Sustained SQL outage can stop the Backend                     | Pending |
| QR-02 | P2 — medium | Logout can disable a concurrently enrolled push session       | Pending |
| QR-03 | P2 — medium | Dialog confirmation can replace the version the user reviewed | Pending |
| QR-04 | P2 — medium | Comment success can erase a newer unsent draft                | Pending |

## QR-01 — Sustained SQL outage can stop the Backend

**Locations:**

- [OutboxWorker.cs:37](../server/FieldEventManagement.Backend/Features/Realtime/OutboxWorker.cs#L37)
- [PushDeliveryWorker.cs:31](../server/FieldEventManagement.Backend/Features/Push/PushDeliveryWorker.cs#L31)
- [PresenceMonitor.cs:25](../server/FieldEventManagement.Backend/Features/Realtime/PresenceMonitor.cs#L25)
- Retry configuration: [Program.cs:34](../server/FieldEventManagement.Backend/Program.cs#L34)

**Trigger and consequence:** SQL remains unavailable long enough to exhaust EF
Core's configured retries. The worker boundaries catch `SqlException` and
`DbUpdateException`, but retry exhaustion throws the separate
`RetryLimitExceededException`. It can escape a hosted worker and stop the entire
Backend under the default hosting policy. Compose has no restart policy to recover
the process automatically when SQL returns.

**Suggested correction:** Handle the classified retry-exhaustion failure at the
responsible worker boundaries. Retain durable work, preserve cancellation behavior,
and resume bounded polling after recovery. Do not hide unrelated programming errors
or globally ignore all background-service exceptions.

**Verification needed:** Add an isolated sustained-outage regression that reaches
retry exhaustion, confirms the Backend remains running, restores SQL and confirms
workers resume without losing or duplicating business effects. The existing brief
outage scenario does not establish this boundary.

**Evidence basis:** Source inspection, installed EF Core 10.0.15 documentation and
the framework's [execution strategy](https://github.com/dotnet/efcore/blob/v10.0.15/src/EFCore/Storage/ExecutionStrategy.cs#L334)
and [host defaults](https://github.com/dotnet/runtime/blob/v10.0.15/src/libraries/Microsoft.Extensions.Hosting/src/HostOptions.cs#L53).
No live sustained outage was performed.

## QR-02 — Logout can disable a concurrently enrolled push session

**Location:** [PushSubscriptions.cs:95](../server/FieldEventManagement.Backend/Features/Push/PushSubscriptions.cs#L95)

**Trigger and consequence:** Revocation checks remaining eligibility, then updates
`IsEnabled=false` separately. The following interleaving can disable a valid
subscription even though enrollment reports success:

1. Session A logs out and its binding is revoked.
2. Logout cleanup reads that no eligible binding remains.
3. Another valid session B enrolls the same user's endpoint and commits its binding.
4. Logout cleanup unconditionally disables that endpoint using its earlier decision.

The valid session can then miss push delivery. A stale unsubscribe decision can also
conflict with the newly active binding.

**Suggested correction:** Coordinate binding revocation, remaining eligibility and
subscription disable decisions atomically with enrollment. Preserve other eligible
sessions and devices. Enrollment's own transaction alone does not protect a
separate revocation check followed by an unconditional update.

**Verification needed:** Add a real relational concurrency regression controlling
this ordering. Verify the enrolled session remains enabled and native unsubscribe
is not authorized while another eligible binding exists. Retain the sequential
shared-session revocation tests.

**Evidence basis:** Source-derived interleaving, not a reproduced provider or SQL
concurrency test.

## QR-03 — Dialog confirmation can replace the version the user reviewed

**Locations:**

- Assignment: [event-actions.ts:66](../client/src/app/events/event-actions/event-actions.ts#L66)
- Close/cancel confirmation: [event-actions.ts:83](../client/src/app/events/event-actions/event-actions.ts#L83)

**Trigger and consequence:** Assignment and transition handlers read the event ID
and version after awaiting a dialog. A live refresh while the dialog is open can
replace the component input. Confirmation then submits the newer version rather
than the version on which the user based the action. For example, confirming a
reassignment can overwrite another dispatcher's intervening assignment instead of
returning the intended concurrency conflict.

**Suggested correction:** Capture the target ID and expected version before opening
the dialog and retain them through confirmation. Do not submit after the owning
component is destroyed. Preserve server concurrency checks and explicit conflict
refresh instead of silently adopting newer state.

**Verification needed:** Add component regressions that keep the dialog open,
replace the input with a newer version, then confirm. Assert the command retains
the original target/version. Cover reassignment and close/cancel, and ensure
destroying the owner prevents subsequent submission.

**Evidence basis:** Component/dialog and live-refresh source inspection; no new
browser reproduction was performed.

## QR-04 — Comment success can erase a newer unsent draft

**Locations:**

- Reset after success: [event-actions.ts:108](../client/src/app/events/event-actions/event-actions.ts#L108)
- Editable textarea: [event-actions.html:61](../client/src/app/events/event-actions/event-actions.html#L61)

**Trigger and consequence:** A user submits comment A and types draft B before the
request completes. Only submission is disabled; the textarea remains editable.
Successful completion unconditionally resets the control and erases unsent draft B.

**Suggested correction:** Either prevent editing during submission through the
form's supported control state, or clear only if the current value still matches
the submitted draft. Preserve draft text on failure and conflict.

**Verification needed:** Add a DOM/form test with a deferred command result. Submit
A, edit to B, resolve success and verify B is preserved or editing was prevented.
Keep coverage for ordinary success reset and failure/conflict preservation.

**Evidence basis:** Template and asynchronous handler source inspection; no new
browser reproduction was performed.

## Checks completed during the review

| Check                                                  | Recorded outcome                             |
| ------------------------------------------------------ | -------------------------------------------- |
| Release solution build with Roslyn analysis            | Passed; zero warnings and errors             |
| Non-integration .NET tests                             | Passed: 239 total — 93 Agent and 146 Backend |
| `dotnet format --verify-no-changes --no-restore`       | Passed                                       |
| Angular strict lint and type checking                  | Passed                                       |
| Angular unit/component tests                           | Passed: 40 tests                             |
| Angular production build                               | Passed                                       |
| Prettier for the 12 edited guides                      | Passed                                       |
| Local Markdown links/anchors                           | Passed: 98 across 18 Markdown files          |
| Fences, documented npm script names and Git whitespace | Passed                                       |

The existing checks passing does not close these findings: the identified
interleavings need targeted regressions. SQL integration, live outage, production
browser, real-provider and physical Windows notification tests were not rerun in
this review. No additional actionable defect was confirmed in the cross-cutting
god-class/literal review or documentation checks; that is a scoped review result,
not proof that the entire system is defect-free.

## Later fix pass

- [ ] QR-01: implement worker recovery and verify sustained outage/recovery.
- [ ] QR-02: coordinate enrollment/revocation and verify concurrent bindings.
- [ ] QR-03: preserve confirmation target/version and verify lifecycle races.
- [ ] QR-04: preserve newer comment drafts and verify deferred submission.

For each fix, record the regression result and relevant broader checks in the
[implementation plan](../IMPLEMENTATION_PLAN.md), then update this report's status
with the evidence reference. Keep completion history out of permanent guides.
