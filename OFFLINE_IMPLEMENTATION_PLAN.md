# Offline application implementation plan

**Prepared:** 4 December 2026. **Parent:** [main implementation plan](IMPLEMENTATION_PLAN.md). **Status:** planning only; every task and acceptance case below is
not started. The assignment's bonus requires a theoretical design, already owned by
[offline architecture](ARCHITECTURE.md#offline-technician-synchronization--future-design). This plan
covers the requested full offline extension; writing the plan does not implement it.
The existing future-design SVGs remain labelled theoretical until the corresponding code exists.

## Offline flow and technical stack

These illustrations describe the full proposed feature, including both roles, local unlock and
Windows companion synchronization. Existing packages/code are labelled separately from additions.
See the [offline gallery](docs/diagrams/offline/OFFLINE_DIAGRAMS.md) for the original technician foundation.

### Full offline application flow

Authorized download, durable intent, browser/companion runners and authoritative replay outcomes.

[![Full offline application flow](docs/diagrams/offline/offline-application-flow.svg)](docs/diagrams/offline/offline-application-flow.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Download[Online enrollment and authorized download] --> Unlock[Local session or proposed vault unlock]
    Unlock --> Save[Atomic IndexedDB intent and tentative overlay]
    Save --> Browser[Foreground browser runner with Web Locks]
    Save --> Handoff[Secure durable companion handoff]
    Handoff --> Companion[Windows background runner with valid delegation]
    Browser --> Backend[Backend checks access, versions and prior receipts]
    Companion --> Backend
    Backend --> Accepted[Persist acceptance then refresh and release dependencies]
    Backend --> Conflict[Pause conflicting chain for explicit review]
    Backend --> Lost[Lock or redact after expiry or access loss]
```

</details>

### Offline application technical stack

Existing Angular/.NET owners versus proposed IndexedDB, vault, checkpoint and Windows companion components.

[![Offline application technical stack](docs/diagrams/offline/offline-application-stack.svg)](docs/diagrams/offline/offline-application-stack.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    subgraph Existing[Existing application components]
        UI[Angular and Material 22.3 / TypeScript 6 / RxJS 7]
        Auth[AuthService and angular-oauth2-oidc: memory tokens]
        API[ASP.NET Core / Carter / FluentValidation / Stateless / OpenIddict]
        SQL[EF Core SQL Server: business data and command receipts]
        Agent[Separate ingestion Agent and durable source queue]
    end
    subgraph Proposed[Proposed offline additions]
        Local[Native IndexedDB snapshots and pending operations]
        Runner[Web Locks owner and BroadcastChannel hints]
        Vault[Encrypted local vault and bounded offline grant]
        Contract[Immutable command checkpoints and background delegation]
        Host[Separate per-user Windows .NET companion and durable ledger]
        Bridge[Reviewed authenticated local bridge]
    end
    UI --> Auth
    UI --> API
    API --> SQL
    UI -.-> Local
    Vault -.-> Local
    Runner -.-> Local
    Runner -.-> API
    UI -.-> Bridge
    Bridge -.-> Host
    Host -.-> API
    Contract -.-> API
    Agent --> API
```

</details>

## Foundation scope and full-feature coverage

A signed-in technician can explicitly download assigned work on a trusted device, read that
downloaded subset while disconnected, and save Start, Wait, Resume and Add comment actions locally.
After same-user online authentication, the app resolves uncertain operations and synchronizes ready
actions without duplicating server effects or silently adopting someone else's changes.

The original technician slice is the foundation, not the final feature boundary. The full target
also includes dispatcher snapshots and permitted commands, request workflows, terminal transitions,
notification read/ACK reconciliation, offline reload/unlock and supported Windows background sync.
Each capability has a concrete delivery slice and acceptance gate below. The existing architecture
still describes the narrower theoretical design; these additions are proposed implementation scope,
not a claim that the architecture or current code already supports them.

| Capability                       | Foundation delivery                                     | Full-feature completion                                                                                  |
| -------------------------------- | ------------------------------------------------------- | -------------------------------------------------------------------------------------------------------- |
| Assigned events/history/comments | Explicit technician download and partial-coverage UI    | Role-scoped dispatcher views, available-event/request snapshots and reference rosters                    |
| Workflow actions                 | Technician Start/Wait/Resume/comments                   | Assign/reassign, priority, Close/Cancel and all permitted request decisions                              |
| Notifications                    | Existing online inbox/ACK                               | Downloaded inbox, pending read state and same-user idempotent ACK reconciliation                         |
| Reload and session expiry        | Lock pending work until same-user online authentication | Explicit opt-in encrypted offline vault with bounded unlock authority and recovery UX                    |
| Replay                           | Foreground browser coordination                         | Durable handoff to a Windows companion for synchronization while every browser process is closed         |
| Credentials                      | Browser tokens stay in memory                           | Separate reviewed offline-unlock mechanism and OS-protected companion delegation; no browser token cache |

The browser talks directly to Backend for reads and commands. The Agent and its SQL queue (SQLite in the POC) remain
the owners of external source ingestion; they are not reused as a technician command queue.
`ngsw-config.json` keeps private API/identity responses out of service-worker `dataGroups`.

## Current code and required integration points

| Existing owner                                                                                                                                                                                                                                                                                 | Current behavior                                                                                                               | Planned integration                                                                                                                                                                                                                         |
| ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| [EventCommands](client/src/app/events/event-commands.ts)                                                                                                                                                                                                                                       | Holds one unconfirmed command in memory; creates its operation ID; clears pending state for all HTTP 4xx results               | Keep one submission/classification owner; accept a previously persisted frozen operation and distinguish local save, server acceptance and uncertainty. A `429` must retain the same request and obey Retry-After rather than be discarded. |
| [EventStore](client/src/app/events/event-store.ts) and [EventDetail](client/src/app/events/event-detail/event-detail.ts)                                                                                                                                                                       | Read authorized online pages/detail/history/comments                                                                           | Start with technician snapshots, then add role-scoped dispatcher/available/request views; downloaded subsets never masquerade as complete current server totals.                                                                            |
| [EventActions](client/src/app/events/event-actions/event-actions.ts)                                                                                                                                                                                                                           | Uses generated commands and current allowed actions                                                                            | Select online submission or local durable intent for the supported technician actions; clear drafts only after their actual save/acceptance outcome.                                                                                        |
| [AuthService](client/src/app/authentication/auth.service.ts) and route/session owners                                                                                                                                                                                                          | User identity and tokens are memory-owned; logout/session cleanup invalidates private state                                    | Expose only necessary read-only identity/known-expiry information; distinguish expiry/reauthentication locking from explicit confirmed logout/account-switch purging. Never unlock from stored identity alone.                              |
| [EventConnection](client/src/app/events/event-connection.ts)                                                                                                                                                                                                                                   | Emits invalidation, focus/reconnect and session-end signals                                                                    | Use signals to schedule an attempt or lock private work; an absent SignalR connection is not proof that REST is unavailable.                                                                                                                |
| [CommandResponse](server/FieldEventManagement.Backend/Features/Workflow/EventCommand.cs), [CommandReceipt](server/FieldEventManagement.Backend/Persistence/Entities/CommandReceipt.cs) and [EventCommandService](server/FieldEventManagement.Backend/Features/Workflow/EventCommandService.cs) | Actor-scoped idempotent replay and version fences exist; response/receipt do not contain the command's resulting event version | Resolve the version-checkpoint decision below before automatically releasing dependent intents. Preserve current authorization checks on replay.                                                                                            |

## Foundation decisions to close before implementation

These are implementation proposals, not newly approved product policy. Complete this gate before
dependent code; do not let an arbitrary default become an undocumented compatibility/security rule.

1. **Dependency version checkpoint.** Recommended: persist and return the command's resulting event
   version as immutable receipt data, captured within the same SQL transaction as the mutation.
   Identical replay must return that original version, not a later read's version. Design the
   backward-compatible nullable value for historical receipts and review the migration/generated
   contract impact. A successor may materialize automatically only after an authorized refresh has
   that checkpoint version and still permits the intended action. A newer version pauses for review.
   If this Backend extension is not selected, support local chains but require explicit review
   before preparing each successor; do not claim automatic conflict-safe chaining from a GET alone.
2. **Authentication/privacy baseline.** Follow the existing conservative design: cached private
   views remain available only during the current validated in-memory session and its known expiry.
   Offline reload/restart shows a locked recovery screen until online same-user authentication.
   Expiry or renewal failure locks retained work; explicit logout/account switching warns about
   unsynchronized work and purges it. Remote revocation cannot be learned instantly while offline.
3. **Cross-tab coordination.** Prefer native Web Locks, feature-detected on the supported HTTPS
   browser, for one synchronizer per partition. Use IndexedDB transactions for data integrity and
   BroadcastChannel only as an invalidation hint. If Web Locks is unavailable, pause automatic replay
   and explain the unsupported capability; do not invent an untested lease fallback or send in
   parallel. A closed/crashed owner must not require manual database repair to resume.
4. **One named policy owner.** Initial values for review: snapshot validity 24 hours, at most 100
   downloaded events, 100 history and 100 comment rows per selected event, 10 MiB serialized private
   data, 100 pending actions, seven-day queue review threshold and seven-day sanitized-result
   retention. Suggested retry budget: eight attempts per run with bounded exponential delay capped
   at 60 seconds, honoring Retry-After; exhaustion pauses for explicit retry. Expiry/age never
   silently deletes pending actions or changes their identity. State these as constants in one
   client policy owner after agreement; browser quota/persistence remains environment-dependent.

The browser foundation uses native IndexedDB without Dexie/idb or a custom service worker.
Slice 9.13 separately plans the native companion, its durable store and background execution. Read current browser/pinned TypeScript support before coding. Web platform
references: [IndexedDB transactions](https://developer.mozilla.org/en-US/docs/Web/API/IDBTransaction),
[schema upgrade blocking](https://developer.mozilla.org/en-US/docs/Web/API/IDBOpenDBRequest/blocked_event),
[Web Locks](https://www.w3.org/TR/web-locks/) and
[online-state limitations](https://developer.mozilla.org/en-US/docs/Web/API/Navigator/onLine).

## Ordered delivery slices and gates

Each slice produces runnable behavior plus focused evidence. Proposed new owners belong under the
existing client feature layout, such as `events/offline/`; names are illustrative responsibilities,
not a requirement for an interface or service for every row. New components use separate TS/HTML/SCSS.

| Slice                                         | Work and responsible boundary                                                                                                                                                                                                                             | Gate before the next dependent slice                                                                                                                                                                              |
| --------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| 9.0 — Scope and checkpoint                    | Resolve the decisions above, confirm technician permissions and current command result semantics; map the existing read/command/session callers                                                                                                           | Accepted policy and a documented automatic-chain or explicit-review choice; no runtime acceptance claimed                                                                                                         |
| 9.1 — Local storage and session boundary      | Build the narrow IndexedDB owner and versioned local records; partition by Backend origin/issuer, user, installation and schema. Implement private-store locking, generation checks, open/upgrade/blocked/versionchange handling and transactional writes | Real-browser reopen, abort and upgrade tests preserve committed data; unsupported/corrupt versions stay locked without reset; another user cannot read a partition                                                |
| 9.2 — Explicit downloads and offline reads    | Add opt-in Download/Refresh for assigned work, exact cached fields from architecture, bounded pagination and atomic snapshot generations. Wire technician list/detail/history/comments to an explicit cached view                                         | A warmed production app can read the downloaded subset offline; partial/expired coverage and timestamps are visible; interrupted refresh leaves the previous usable generation intact                             |
| 9.3 — Durable local actions                   | Add supported intents, predecessor ordering, immutable materialized requests and tentative overlays. Share submission/classification with EventCommands and expose explicit saved/accepted/uncertain outcomes                                             | Start/Wait/Resume/comment intent and overlay commit atomically before “Saved on this device”; quota/abort preserves the editable draft; unsupported actions stay online-only                                      |
| 9.4 — Checkpoint contract if selected         | Add immutable result-version receipt storage/response, EF migration and generated-client support using existing tools; preserve legacy receipt replay                                                                                                     | SQL tests prove same-transaction capture, identical replay after later edits, nullable historical receipts and unchanged actor/resource authorization. Skip only when the explicit-review alternative is selected |
| 9.5 — Foreground synchronization              | Add one partition synchronizer, same-user authentication barrier, real authorized-read reachability, uncertain replay first, dependency ordering and bounded retry. Subscribe to app/manual retry and relevant focus/network/live hints                   | Lost success responses, tab/process interruption and competing tabs create one server effect per operation; successors cannot silently rebase onto an intervening server version                                  |
| 9.6 — Recovery and privacy UI                 | Add offline/freshness/coverage/pending status, pending comments, queue inspection, conflicts and retry/discard controls. Implement explicit logout/account-switch warning/purge and expiry/access-loss locking/cleanup                                    | No cross-account rendering or stale in-flight completion restores purged work; blocked/conflicting actions explain next steps; independent events can continue                                                    |
| 9.7 — Foundation acceptance and documentation | Add browser recovery cases to the existing QA plan/spec layout; run scoped checks and online regression. Update current guides, database/API explanations where changed, Mermaid and SVG labels only when implemented                                     | All required cases below pass with recorded scope; future-only labels are removed only for behavior actually implemented and verified                                                                             |

For checkpoint/schema work use the existing API-contract and EF workflows; for replay behavior use
the durable-flow skill. The reusable QA plan remains the test-case owner. No new test runner,
configuration format or duplicate standards document is needed.

## Local records and transactional invariants

Use the exact cached business fields and exclusions already specified in architecture. Add only the
local metadata needed for recovery:

- **Partition metadata:** schema version, opaque partition identity, lock/tombstone generation,
  snapshot generation, freshness, coverage and capacity information. An installation ID is not auth.
- **Snapshots:** bounded authorized summaries/details/history/comments plus reference-data version.
  Read related pages first, recheck the event version, then commit the complete generation in one
  IndexedDB transaction. Do not await network requests inside that transaction.
- **Pending actions:** numeric local state, operation ID, event ID, intent, predecessor/sequence,
  base version, optional frozen command, creation/retry times and safe outcome. Persist the first
  operation identity with the intent, before a network attempt can happen.
- **Safe outcomes:** accepted/refresh-pending checkpoint or minimal rejected/access-loss metadata.
  Retain enough to avoid re-sending accepted work if the subsequent snapshot refresh fails.

Local queue states must distinguish blocked intent, ready intent, Sending/outcome-unknown,
Accepted/refresh-pending, conflict, rejected and authentication-blocked. A crashed Sending state
recovers as uncertain. No local state invents a server history row, notification ACK or receipt.

Materialize operation ID, payload and expectedVersion once, persist the Sending state, then send.
Every retry uses that exact request. Serialize materialization/enqueue decisions across tabs using
the actual transaction/partition ownership, including two simultaneous actions for the same event.
Web Locks do not replace IndexedDB atomicity or server duplicate protection.

On logout/access loss, fence pending transactions and completions with the partition generation,
cancel owned work and notify other tabs. Persist the lock/tombstone before cleanup so delayed reads,
renewals or server responses cannot recreate a cleared partition. Failure to purge keeps the
partition inaccessible and visibly reports cleanup failure; it must not expose it to another user.

## Foundation synchronization algorithm and visible outcomes

1. Acquire the partition replay lock, verify its generation and authenticate the same user/issuer.
   An online event or health probe alone is not permission to replay. Unsupported storage/locking,
   expired policy or missing authentication pauses the relevant work with an explicit reason.
2. Refresh current assignment/access. For uncertain requests, preserve their frozen contents while
   resolving the original operation through current Backend authorization. A GET cannot prove that
   an operation did or did not commit. Confirmed access loss takes the redaction/cleanup path below.
3. Select the next independent event chain and only its ready predecessor. Validate an unsent first
   intent against its downloaded version; do not replace a stale expectedVersion automatically.
4. Persist Sending/outcome-unknown before dispatch through the generated WorkflowService transport.
   Check partition generation/auth ownership before and after each asynchronous boundary.
5. Persist confirmed acceptance/checkpoint before refresh. If refreshing fails, show **Accepted;
   refresh pending**, retain the outcome and keep successors blocked. When refresh succeeds, compare
   the committed checkpoint or request explicit successor review, then reconcile overlays.
6. Release ownership on completion/abort and let another tab resume by reading durable state. New
   foreground/manual signals may trigger a later run; no guarantee is made for closed-browser work.

| Outcome                                                  | Required behavior                                                                                                                                                  |
| -------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Accepted or identical replay                             | Persist acceptance, refresh authoritative data, then advance dependencies under the checkpoint/review rule                                                         |
| `409` version/state or changed-input conflict            | Pause this event, show downloaded base/local intent/current authorized state; explicit correction creates a new operation only after the prior outcome is resolved |
| `401` / renewal failure                                  | Stop sends and lock the partition pending same-user authentication; preserve pending work rather than treating it as a rejected action                             |
| Confirmed `403` / `404`                                  | Stop the chain and purge private event/queued content; retain only a minimal safe outcome, without claiming an earlier uncertain send rolled back                  |
| Definitive validation failure                            | Pause the rejected action and dependents for correction/discard; do not keep retrying invalid input                                                                |
| Network loss, timeout, `429` or temporary server failure | Keep the frozen operation, honor Retry-After/backoff and preserve uncertainty; stop automatically at the bounded retry budget                                      |
| Storage abort/quota/eviction                             | Never report local-save success before commit; retain an editable unsaved draft when possible and explain lost/unavailable local data honestly                     |

## Foundation acceptance cases — all not run

| Case                                                                  | Expected evidence                                                                                                                                                |
| --------------------------------------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Authorized download and disconnect                                    | Selected event fields/history/comments remain readable during the valid in-memory session; no other user's or undownloaded content appears                       |
| Partial/expired snapshot and version-changing download                | Incomplete coverage is labelled; mixed generations do not replace a usable snapshot; expired views lock until allowed refresh                                    |
| Offline Start → Wait → comment                                        | Each local save is durable; dependent versions come from the chosen checkpoint/review rule; final server state/history/comments contain one effect per operation |
| Server commit with lost response                                      | Original payload/version/operation ID replay returns the prior result; no second comment/transition/notification is created                                      |
| Crash around local save/send/acceptance/refresh                       | Reopen preserves only committed local state; uncertain sends replay unchanged; accepted-but-unrefreshed work is not submitted as new work                        |
| Intervening dispatcher mutation                                       | A changed version, reassignment or terminal state pauses the relevant chain; no automatic last-write-wins or silent successor rebasing                           |
| Two tabs and lock-owner closure                                       | Enqueue ordering and replay ownership are correct; closure releases ownership; the next tab resumes durable work without creating extra effects                  |
| Expiry and offline reload                                             | Previously open views lock at expiry; cold offline reload reveals no private cached view; online same-user login can recover retained pending work               |
| Logout/account switch/access loss during an in-flight operation       | Warning/purge policy and generation fencing hold across tabs; stale completions do not restore private data; no unsent action is silently claimed delivered      |
| `401`, `403/404`, `409`, validation, `429`, `5xx` and timeout         | Each maps to the required state/action above; retries preserve identity and budget; independent event chains remain usable                                       |
| Quota denial, transaction abort, eviction and schema upgrade blocking | No false saved/synchronized message or reset-to-hide-failure; pending data is preserved where storage still exists, otherwise loss is disclosed                  |
| Online behavior and worker regression                                 | Dispatcher and online technician workflows, authentication, inbox/ACK, app-shell updates and generated contracts continue to meet their existing contracts       |

Use real browser IndexedDB/Web Locks for persistence, upgrade and multi-tab cases. Unit/component
tests cover pure policy, classification and visible states; existing real-SQL tests cover receipt
and version invariants. Browser offline controls and intercepted lost responses must be labelled as
controlled conditions, not external provider/OS acceptance. Use native Playwright fixtures/reporters
and the current production HTTPS build, with credentials kept out of artifacts.

Before marking the foundation complete, record the actual commands and outcomes for affected Angular
lint/typecheck/tests/build, affected .NET/SQL/schema/contract checks if the checkpoint changes,
offline browser cases and the relevant online baseline. Add no completion claim from plan text,
mocked storage, app-shell availability or a test file merely existing.

**First implementation slice:** close 9.0 decisions, then deliver 9.1–9.2 as read-only offline
snapshots before enabling queued mutations. Continue through the full-feature slices below; the
foundation alone does not complete the requested feature.

## Full-feature slices — required after the foundation

All steps below are proposed and not started. The online-only entries from the original plan are
delivery work here, not exclusions. Existing role and lifecycle restrictions still apply offline;
offline support does not grant a technician dispatcher permissions or make stale data authoritative.

### 9.8 — Dispatcher dashboards, available events and reference data

1. Inventory dispatcher event/summary/technician queries and available-event/request APIs. Define
   exact bounded snapshot projections, query keys and downloaded page ranges per role; avoid copying
   identity tables or exposing other technicians' private payloads to a technician partition.
2. Extend explicit download to dispatcher-selected event sets, technician display references,
   workload/presence snapshots and available-event/request views within current authorization.
3. Store list rows, query parameters, server totals and as-of timestamps together as one generation.
   Label presence/workload and available-event data as last downloaded, never live while offline.
4. Add cached dashboard/list routing and local filters over downloaded rows. Show the cached subset
   and original server total separately; an empty downloaded result is not a global negative result.
5. Revalidate user role and resource scope on reconnect. Purge downloads when role/access is lost;
   losing technician access must not leave a dispatcher snapshot visible in another role/session.
6. Test both roles, partial pagination, stale summaries, role changes and reference-data versioning.

**Gate:** every existing role workspace has an explicit cached mode for the downloaded resources,
with honest freshness/coverage and no cross-role disclosure.

### 9.9 — Assignment, priority and terminal actions

1. Extend local intent types to Assign, Reassign, ChangePriority, Close and Cancel using existing
   generated numeric commands and server permission rules. Do not duplicate the server state machine.
2. Capture target ID, reviewed event version, selected technician ID and relevant reference version
   before opening confirmation. Show the downloaded assignment/state in that confirmation.
3. Queue each confirmed action through the existing durable identity/dependency mechanism. Never
   replace a frozen expectedVersion when the dispatcher reconnects to a newer event.
4. Define local chain behavior when a terminal action is queued: mark the tentative terminal state,
   block later incompatible actions, and require explicit correction/discard of unsent dependents.
   Resolve already-sent outcomes before allowing a replacement operation.
5. On replay, refresh assignment/reference eligibility and let Backend enforce current access,
   lifecycle and version fences. Conflicts pause that event without silently changing the assignee.
6. Test technician attempts at dispatcher-only commands, disabled/reassigned technicians, competing
   offline dispatchers, Close/Cancel races and rollback of tentative UI after rejection.

**Gate:** all currently permitted event commands can be saved offline and reconciled, with one
durable server effect per operation and no unsupported role/state transition enabled locally.

### 9.10 — Create, withdraw, approve and reject assignment requests

1. Cache the authorized request lists and both event/request versions needed by existing commands.
   Clearly distinguish a downloaded available event from a current guarantee that it is unassigned.
2. Add CreateRequest, WithdrawRequest, ApproveRequest and RejectRequest intents. Capture the event
   version and request version as required; dispatcher decisions retain their reviewed target.
3. Link an action on an offline-created request to its predecessor operation. Use the accepted
   CreateRequest result's actual request ID/version before materializing a dependent command; a
   local placeholder must never be sent as an invented server request ID.
4. Apply the checkpoint/review rule to decisions after concurrent changes. Approval remains one
   Backend transaction assigning the event and resolving competing requests, not browser-side edits.
5. Reconcile changed request statuses, unavailable events, withdrawn requests and competing winners
   without presenting tentative approval as a completed assignment.
6. Test request/withdraw chains, two technicians requesting the same event, concurrent approvals,
   approve-versus-cancel and lost CreateRequest/decision responses.

**Gate:** each existing request workflow works from a downloaded snapshot through explicit conflict
or authoritative acceptance, including generated-ID dependency recovery.

### 9.11 — Inbox snapshots, read markers and ACK reconciliation

1. Inspect current inbox read/ACK endpoint semantics and idempotency. Add an explicit authenticated
   idempotent operation contract if the existing endpoint cannot safely accept repeated deferred
   updates; use standard contract generation and scoped server tests.
2. Cache bounded inbox pages for the partition owner with notice IDs, timestamps and downloaded
   page coverage. Keep protected push endpoints, credentials and raw provider payloads out of storage.
3. Let opening an actually downloaded notice create a durable pending read/ACK intent where the
   product semantics require one. Do not ACK every notice merely because a cached event was viewed.
4. Keep pending local read state separate from server confirmation. Replay only as the authenticated
   owner and reconcile removed/unavailable notices without exposing their prior private content.
5. Preserve the ACK deadline boundary: a deferred ACK cannot retract a push that already started or
   guarantee suppression of an elapsed fallback. Update the UI from authoritative server outcomes.
6. Test duplicate ACKs, multiple tabs, logout/reauthentication, deleted/inaccessible notices and
   provider-send-versus-late-ACK races.

**Gate:** downloaded inbox/read interactions survive disconnection and reconcile idempotently;
notification delivery still follows its documented server deadlines and ownership rules.

### 9.12 — Offline reload and explicit vault unlock

This extends the foundation's locked-cold-start policy. It requires a reviewed local-access design;
it does not turn an offline password check into a current Backend login.

1. Define and approve the trusted-device enrollment, offline access lifetime, recovery/reset,
   shared-device behavior and lost-device threat model before implementing local unlock.
2. Add opt-in enrollment while online. Bind cached authority to user, issuer, device, authorized
   resource scope and expiry using a server-issued verifiable offline grant. The Backend must never
   accept that grant as a replacement for its normal API credentials.
3. Encrypt private snapshots and queue payloads in a versioned vault. Choose a reviewed
   password-derived or platform-backed unlock method using supported cryptography; keep decrypted
   keys only in memory. Specify derivation parameters, nonce management, key rotation, failed-unlock
   behavior and migration before code. Do not persist API access/refresh tokens or account passwords
   in IndexedDB, localStorage or a service-worker cache.
4. Add offline startup/unlock and locked recovery screens. Permit only the enrolled role/resource
   snapshot and tentative actions until the bounded offline grant expires. Treat suspicious clock
   rollback and unsupported/corrupt vault versions as locked states; disclose limits of offline
   expiry/revocation enforcement on a user-controlled device.
5. Require real online same-user authentication for replay, role refresh and offline-grant renewal.
   Explicit logout/account switching locks and purges keys/data under the selected policy; forgetting
   the local credential must not silently delete unconfirmed work or fabricate its server outcome.
6. Test correct/wrong unlock, offline reload, expiry, clock changes, account switching, interrupted
   key/schema migration and inability to read another partition's ciphertext with the current key.

**Gate:** an enrolled user can reopen and unlock downloaded work offline under the approved policy;
server authority remains online-validated and unencrypted browser data/tokens are not introduced.

### 9.13 — Synchronization with every browser process closed

Browser-only foreground/Background Sync scheduling cannot provide the requested execution guarantee
for a fully terminated browser. Plan a separate Windows per-user companion for the supported target.
This is new desktop infrastructure, not a change of purpose for the source-ingestion Agent.

1. Approve the supported deployment contract: Windows user session running, companion installed and
   enabled, Backend reachable and a valid narrowly scoped device/user delegation. Sleeping/powered-off
   devices or an unavailable network retain work; they cannot synchronize until execution/connectivity
   resumes. Support for other desktop/mobile OSs requires separate native integration and acceptance.
2. Design a dedicated .NET background host with standard startup/installer mechanisms and a per-user
   durable queue/receipt ledger. Keep its store, settings and lifecycle separate from Agent ingestion.
   Review data-at-rest protection, upgrade, repair, disable/uninstall and retained-work behavior.
3. Define a reviewed authenticated browser-to-companion bridge, preferably a minimal native-messaging
   integration where supported or a tightly authenticated loopback transport. Before selecting it,
   specify origin/extension allowlists, enrollment proof, replay protection, message size/versioning
   and OS-user isolation. Do not read browser profile databases directly or add an unauthenticated
   local HTTP endpoint. Use supported standard tooling for the selected bridge.
4. Add device-bound, revocable background delegation with least privilege and an auditable user
   identity. Store any required long-lived companion credential only in the approved OS-protected
   credential facility; do not copy browser tokens. Enforce current user/role/resource policy at
   Backend for every command. Loss/expiry/revocation pauses sync until explicit reauthorization.
5. Implement transactional handoff of the exact operation ID, frozen command, predecessor and
   checkpoint metadata. Report **Available for background synchronization** only after the companion
   confirms durable ownership. Browser-only/unhanded work stays visibly pending until handoff;
   closing a browser cannot magically transfer work the companion never received.
6. Add a handoff/result ledger so browser and companion recover crashes without creating new IDs.
   Resolve overlapping ownership through durable handoff states and existing Backend receipt
   deduplication; a Web Lock alone does not coordinate a separate native process.
7. Implement companion retry, same-user dependency ordering, access-loss redaction and bounded
   recovery using the same command/outcome semantics as browser replay. Avoid a second conflicting
   business-policy implementation. On browser reopen, reconcile accepted/conflicting results before
   preparing new actions. Logout/revocation must invalidate delegation and purge/lock retained work
   consistently across browser and companion; offline local logout must also stop local replay.
8. Test durable handoff before closure, all browser processes absent, companion restart, OS session
   restart, no network, expired delegation, bridge impersonation, duplicate handoff, lost server
   response and reopen reconciliation. Keep this distinct from Web Push receipt or Windows toast
   acceptance; sending queued business commands and presenting notifications are different features.

**Gate:** durably handed-off commands synchronize with the browser fully terminated under the stated
Windows/network/authentication conditions, verified without a hidden tab or invented observation.

Background/credential references:
[browser Background Sync](https://developer.mozilla.org/en-US/docs/Web/API/Background_Synchronization_API),
[Windows data protection](https://learn.microsoft.com/en-us/dotnet/standard/security/how-to-use-data-protection).
Verify selected APIs and dependencies against pinned runtimes during the design gate.

### 9.14 — Full-feature acceptance and handoff

1. Extend the existing QA plan with cases for every capability row and each failure boundary added
   by 9.8–9.13. Keep original theoretical-bonus evidence separate from new runtime acceptance.
2. Run both roles through offline download, all permitted actions, ordered replay, conflict/access
   loss and terminal/request workflows against the production HTTPS build and real SQL constraints.
3. Run encrypted cold-start/unlock and upgrade tests separately from online-auth tests. Run native
   handoff/closed-browser cases in an authorized Windows test profile with recorded process state.
4. Verify source ingestion/Agent behavior remains independent and online dispatcher/technician,
   inbox/push, authentication and app-shell regression gates still pass.
5. Update architecture/current-flow Mermaid/SVG and operating guides only for implemented behavior;
   document installation, offline enrollment, supported execution conditions, limits and recovery.
   Put dated runs/failures in this feature plan and existing review/changelog/error-memory owners.
6. Mark the feature complete only when all foundation and expansion gates pass. A working
   technician-only slice or browser-only queue is partial implementation of this requested scope.

## Completion checklist

- [ ] Foundation 9.0–9.7 and its acceptance cases pass.
- [ ] Cached dispatcher, technician, available-event, request and inbox views pass scope/privacy checks.
- [ ] Every existing permitted event/request command has durable offline intent and replay coverage.
- [ ] Request-generated IDs and command-version checkpoints remain stable through retries and crashes.
- [ ] Deferred inbox read/ACK handling is owner-scoped and idempotent, with honest fallback timing.
- [ ] Reviewed encrypted offline unlock works after reload without persisting browser API tokens.
- [ ] Companion delegation, secure bridge, durable handoff, restart and fully closed-browser sync pass.
- [ ] Expiry, logout, role changes, access loss and stale completions cannot restore private state.
- [ ] All relevant online, SQL, contract, schema, browser and native acceptance checks pass.
- [ ] Current guides/diagrams match the delivered scope; remaining limits and actual evidence are recorded.

## Documentation illustration verification — 4 December 2026

Added full-feature flow and technical-stack SVGs beside the three existing offline foundation
illustrations under `docs/diagrams/offline/`. The two new drawings retain editable Mermaid in this
plan and clearly separate existing technology from proposed browser/vault/checkpoint/companion work.
The main library groups all 94 SVGs by functionality; 29 existing assets moved without content changes.

Verification passed for all 45 maintained Markdown files, 696 local links/anchors, gallery counts,
code fences and all 94 SVG XML/accessibility/external-asset checks. Both new SVGs rendered in headless
Edge with no out-of-canvas text and passed visual inspection. The native Mermaid CLI could not launch
its Puppeteer browser, including an isolated-profile retry; both sources instead passed the installed
official Mermaid parser with the existing DOM library. No CLI image-export success is claimed.
Prettier and Git whitespace checks passed. These checks establish document/diagram integrity only;
no offline runtime, native companion, provider delivery or application acceptance was implemented
or exercised by this documentation change.
