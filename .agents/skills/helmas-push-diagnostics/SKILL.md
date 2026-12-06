---
name: helmas-push-diagnostics
description: Diagnose Helmas notification permission, enrollment, ACK fallback, session eligibility, Web Push delivery and event-click navigation. Use when notifications are missing, misrouted or behave differently with browser tabs/processes closed; not routine inbox styling.
---

# Helmas push diagnostics

Read [AGENTS.md](../../../AGENTS.md), notification/session lessons in
[error memory](../../../.github/memory/errors.md), the
[push operating procedure](../../../docs/APPLICATION_SETUP.md#browser-push-and-presence), and notification architecture
in [docs/ARCHITECTURE.md](../../../docs/ARCHITECTURE.md#8-notification-architecture).

## Identify the first missing boundary

Separate permission, native subscription, server enrollment, valid human-session binding, inbox
creation, live ACK, fallback scheduling, provider response, browser receipt, OS presentation and
click destination. Ask for only the missing observation that changes the next step. Do not treat a
successful provider response or persistent inbox item as proof of a displayed Windows notification.

Trace the relevant owner rather than toggling settings at random:

| Boundary                        | Current source to inspect                                                 |
| ------------------------------- | ------------------------------------------------------------------------- |
| User gesture and permission     | Client `PushPreferences`, `BrowserPush` and service-worker registration   |
| Client/server enrollment state  | `PushEnrollmentStore`, generated push API and Backend `PushSubscriptions` |
| Eligibility and logout          | `HumanSessions`, session bindings and serializable enrollment/revocation  |
| Inbox, live ACK and fallback    | Workflow notification owner, outbox delivery, `PushFallback`              |
| Provider send and stored result | `PushDeliveryWorker`, delivery store and `PushSender`                     |
| Click routing and access        | Client notification navigation/landing, authentication and event query    |

Confirm actual symbols/callers in the tree before drawing conclusions. Inspect sanitized metadata
and codes only; protected endpoints, auth keys and token-bearing browser state must not enter logs.
An unrevoked eligible binding is required. A live ACK may legitimately suppress push. Revocation's
unsubscribe decision is a committed snapshot, not a reservation against future enrollment.

## Select the smallest meaningful check

Use existing unit/component or SQL cases for enrollment, ownership and controlled races. Select
provider/manual groups from [the QA plan](../../../docs/QA_TEST_PLAN.md) only when they are in scope.
Read the relevant specs to distinguish controlled negative responses from real provider delivery.
Keep production service-worker checks on the actual HTTPS production build.

For a fully exited-browser request, use the root guide's isolated Edge procedure. Record whether
only app tabs, all windows or all browser processes are closed. Real notification permission and
human receipt/click observations remain manual prerequisites. Do not force-kill the user's session,
manufacture confirmation files or keep a hidden tab alive and label the result fully exited.

Diagnose within the request; change application code only when a fix is authorized. Do not alter
OS/browser policy, disable TLS or unsubscribe another active session as a diagnostic shortcut. Stop
at a required human observation while continuing independent source/provider analysis where useful.

Return the first failed boundary, actual evidence, safe reproduction and remaining unknowns.
Describe current supported behavior in guides/SVGs and record dated delivery results separately.
