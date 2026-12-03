# Quality review — findings and fix verification

**Review date:** 28 November 2026  
**Current status — 3 December 2026:** All four code corrections are implemented and focused
regressions pass. QR-01 has injected retry-exhaustion/recovery coverage against real SQL; a sustained
external SQL outage and host-level recovery exercise was not performed in this fix pass.

**Pre-fix source recheck:** 3 December 2026. All four findings applied to that inspected implementation.
The outbox worker now lives under `Features/Outbox`; current form code uses Signal Forms, but still
reads dialog targets after confirmation and unconditionally clears the comment model after success.
That recheck did not reproduce new live failures. The later fix pass is recorded separately below.

The trigger descriptions and diagrams below preserve the **pre-fix failure paths**. They do not
describe the corrected current implementation. See
[fix verification](#fix-verification--3-december-2026) and the
[owning implementation record](../IMPLEMENTATION_PLAN.md#seven-standards-review-fixes--3-december-2026).

This report records the review performed using the repository's
[server](../.github/agents/server-architect.agent.md),
[client](../.github/agents/client-architect.agent.md),
[code](../.github/agents/code-review.agent.md) and
[documentation](../.github/agents/documentation-maintainer.agent.md) review guides. It is a work
record, not a change to the [architecture](../ARCHITECTURE.md).

The findings are derived from source inspection. The failure scenarios below were not independently
reproduced with live SQL outages or browser interactions during this review. No application files or
live state were changed.

## Findings and current disposition

| ID    | Priority    | Finding                                                       | Status  |
| ----- | ----------- | ------------------------------------------------------------- | ------- |
| QR-01 | P1 — high   | Sustained SQL outage can stop the Backend                     | Fixed; retry-exhaustion boundary tested |
| QR-02 | P2 — medium | Logout can disable a concurrently enrolled push session       | Fixed; SQL concurrency tested |
| QR-03 | P2 — medium | Dialog confirmation can replace the version the user reviewed | Fixed; component races tested |
| QR-04 | P2 — medium | Comment success can erase a newer unsent draft                | Fixed; deferred draft tested |

## QR-01 — Sustained SQL outage can stop the Backend

**Locations:**

- [OutboxWorker.cs](../server/FieldEventManagement.Backend/Features/Outbox/OutboxWorker.cs)
- [PushDeliveryWorker.cs](../server/FieldEventManagement.Backend/Features/Push/PushDeliveryWorker.cs)
- [PresenceMonitor.cs](../server/FieldEventManagement.Backend/Features/Realtime/PresenceMonitor.cs)
- Retry configuration: [Program.cs](../server/FieldEventManagement.Backend/Program.cs)

**Trigger and consequence:** SQL remains unavailable long enough to exhaust EF Core's configured
retries. The worker boundaries catch `SqlException` and `DbUpdateException`, but retry exhaustion
throws the separate `RetryLimitExceededException`. It can escape a hosted worker and stop the entire
Backend under the default hosting policy. Compose has no restart policy to recover the process
automatically when SQL returns.

The diagram preserves the pre-fix source-derived failure path, not a new live reproduction.

[![QR-01 / SQL retry exhaustion](diagrams/quality-review/sql-retry-exhaustion.svg)](diagrams/quality-review/sql-retry-exhaustion.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Outage[SQL remains unavailable] --> Retry[EF execution strategy exhausts retries]
    Retry --> Exhausted[RetryLimitExceededException escapes storage boundary]
    Exhausted --> Worker[Hosted worker faults]
    Worker --> Host[Default host policy can stop Backend]
    Host --> Recovery[Operator intervention required to restore process]
```

</details>

**Suggested correction:** Handle the classified retry-exhaustion failure at the responsible worker
boundaries. Retain durable work, preserve cancellation behavior, and resume bounded polling after
recovery. Do not hide unrelated programming errors or globally ignore all background-service
exceptions.

**Verification needed:** Add an isolated sustained-outage regression that reaches retry exhaustion,
confirms the Backend remains running, restores SQL and confirms workers resume without losing or
duplicating business effects. The existing brief outage scenario does not establish this boundary.

**Evidence basis:** Source inspection, installed EF Core 10.0.15 documentation and the framework's
[execution strategy](https://github.com/dotnet/efcore/blob/v10.0.15/src/EFCore/Storage/ExecutionStrategy.cs#L334)
and
[host defaults](https://github.com/dotnet/runtime/blob/v10.0.15/src/libraries/Microsoft.Extensions.Hosting/src/HostOptions.cs#L53).
No live sustained outage was performed.

## QR-02 — Logout can disable a concurrently enrolled push session

**Location:**
[PushSubscriptions.cs](../server/FieldEventManagement.Backend/Features/Push/PushSubscriptions.cs)

**Trigger and consequence:** Revocation checks remaining eligibility, then updates `IsEnabled=false`
separately. The following interleaving can disable a valid subscription even though enrollment
reports success:

1. Session A logs out and its binding is revoked.
2. Logout cleanup reads that no eligible binding remains.
3. Another valid session B enrolls the same user's endpoint and commits its binding.
4. Logout cleanup unconditionally disables that endpoint using its earlier decision.

The valid session can then miss push delivery. A stale unsubscribe decision can also conflict with
the newly active binding.

[![QR-02 / Enrollment and logout race](diagrams/quality-review/push-enrollment-race.svg)](diagrams/quality-review/push-enrollment-race.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant Logout as Session A logout
    participant Store as SQL subscription and bindings
    participant Enroll as Session B enrollment
    Logout->>Store: Revoke A binding
    Logout->>Store: Read no eligible binding
    Enroll->>Store: Commit B binding for same endpoint
    Logout->>Store: Disable subscription from stale decision
    Note over Store,Enroll: Open finding, B may miss push despite enrollment success
```

</details>

**Suggested correction:** Coordinate binding revocation, remaining eligibility and subscription
disable decisions atomically with enrollment. Preserve other eligible sessions and devices.
Enrollment's own transaction alone does not protect a separate revocation check followed by an
unconditional update.

**Verification needed:** Add a real relational concurrency regression controlling this ordering.
Verify the enrolled session remains enabled and native unsubscribe is not authorized while another
eligible binding exists. Retain the sequential shared-session revocation tests.

**Evidence basis:** Source-derived interleaving, not a reproduced provider or SQL concurrency test.

## QR-03 — Dialog confirmation can replace the version the user reviewed

**Locations:**

- Assignment and close/cancel confirmation:
  [event-actions.ts](../client/src/app/events/event-actions/event-actions.ts)

**Trigger and consequence:** Assignment and transition handlers read the event ID and version after
awaiting a dialog. A live refresh while the dialog is open can replace the component input.
Confirmation then submits the newer version rather than the version on which the user based the
action. For example, confirming a reassignment can overwrite another dispatcher's intervening
assignment instead of returning the intended concurrency conflict.

[![QR-03 / Dialog confirmation race](diagrams/quality-review/dialog-version-race.svg)](diagrams/quality-review/dialog-version-race.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant User
    participant Dialog
    participant View as Live event detail
    participant API as Command API
    User->>Dialog: Review event version A
    View->>View: Live refresh replaces input with version B
    User->>Dialog: Confirm original decision
    Dialog->>View: Resolve confirmation
    View->>API: Submit latest B instead of reviewed A
    Note over View,API: Open finding, intervening change can avoid intended conflict
```

</details>

**Suggested correction:** Capture the target ID and expected version before opening the dialog and
retain them through confirmation. Do not submit after the owning component is destroyed. Preserve
server concurrency checks and explicit conflict refresh instead of silently adopting newer state.

**Verification needed:** Add component regressions that keep the dialog open, replace the input with
a newer version, then confirm. Assert the command retains the original target/version. Cover
reassignment and close/cancel, and ensure destroying the owner prevents subsequent submission.

**Evidence basis:** Component/dialog and live-refresh source inspection; no new browser reproduction
was performed.

## QR-04 — Comment success can erase a newer unsent draft

**Locations:**

- Reset after success: [event-actions.ts](../client/src/app/events/event-actions/event-actions.ts)
- Editable textarea: [event-actions.html](../client/src/app/events/event-actions/event-actions.html)

**Trigger and consequence:** A user submits comment A and types draft B before the request
completes. Only submission is disabled; the textarea remains editable. Successful completion
unconditionally clears the Signal Forms comment model and erases unsent draft B.

[![QR-04 / Comment draft reset race](diagrams/quality-review/comment-draft-race.svg)](diagrams/quality-review/comment-draft-race.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant User
    participant Form as Signal Forms model
    participant API as Command API
    User->>Form: Write and submit comment A
    Form->>API: Send A
    User->>Form: Type newer unsent draft B
    API-->>Form: A succeeded
    Form->>Form: Clear comment model unconditionally
    Note over User,Form: Open finding, unsent B is erased
```

</details>

**Suggested correction:** Either prevent editing during submission through the form's supported
control state, or clear only if the current value still matches the submitted draft. Preserve draft
text on failure and conflict.

**Verification needed:** Add a DOM/form test with a deferred command result. Submit A, edit to B,
resolve success and verify B is preserved or editing was prevented. Keep coverage for ordinary
success reset and failure/conflict preservation.

**Evidence basis:** Template and asynchronous handler source inspection; no new browser reproduction
was performed.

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

The existing checks passing does not close these findings: the identified interleavings need
targeted regressions. SQL integration, live outage, production browser, real-provider and physical
Windows notification tests were not rerun in this review. No additional actionable defect was
confirmed in the cross-cutting god-class/literal review or documentation checks; that is a scoped
review result, not proof that the entire system is defect-free.

## Fix verification — 3 December 2026

- [x] QR-01: all three hosted storage boundaries catch `RetryLimitExceededException` without
  suppressing unrelated exceptions. `WorkerRecoveryTests` injects that exception and verifies each
  worker resumes successful SQL polling and remains alive. This does not simulate sustained external
  SQL unavailability or certify host-level outage recovery.
- [x] QR-02: revocation now holds a serializable transaction across binding changes, eligibility and
  disable decisions, matching enrollment isolation. `PushConcurrencyTests` covers the controlled
  eligibility/disable window and normal simultaneous cleanup/enrollment; existing binding/API tests
  still pass. Unsubscribe permission describes the committed decision, not a reservation against
  later enrollment or proof of native browser delivery.
- [x] QR-03: assignment/reassignment and Close/Cancel keep the reviewed target/version; destroyed
  owners release pending dialog subscriptions and never submit. Component tests replace input during
  confirmation and destroy owners before resolution for all four actions.
- [x] QR-04: deferred comment success clears only an unchanged submitted draft; a newer draft survives.
  DOM/Signal Forms regressions cover ordinary success, rejection and editing during a pending result.
- [ ] Extended acceptance: sustained external SQL outage/host recovery and real browser/provider
  enrollment/unsubscribe races beyond the scoped SQL tests.

Exact commands, outcomes, additional standards fixes and the unrelated working-tree client test
failure are recorded in the [implementation plan](../IMPLEMENTATION_PLAN.md#seven-standards-review-fixes--3-december-2026).
The earlier check counts above remain historical review evidence.
