# Offline technician bonus

**Proposed only; not implemented.** Allow a technician to read downloaded assignments and record
Start/Wait/Resume actions or comments while disconnected. Backend remains authoritative.

## Stack and rationale

| Part                   | Choice and reason                                                                                                                                                                                                                     |
| ---------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| UI and synchronization | Reuse Angular signals/RxJS and the generated HTTPS client; add one synchronization owner rather than another application/runtime.                                                                                                     |
| Local data             | Native [IndexedDB](https://developer.mozilla.org/en-US/docs/Web/API/IndexedDB_API): asynchronous structured storage and transactions for snapshots plus pending intents. No extra database package is needed for these small records. |
| Multi-tab ownership    | [Web Locks](https://developer.mozilla.org/en-US/docs/Web/API/Web_Locks_API) permits one same-origin synchronizer. Feature-detect it; pause automatic replay if unsupported.                                                           |
| Server safety          | Reuse .NET/SQL Server authorization, expected-version checks and actor-scoped operation receipts. These already detect stale commands and duplicate retries.                                                                          |

Store a bounded, user-scoped snapshot of assigned event details, downloaded history/comments,
allowed actions, version and download time. Keep pending actions separately with event ID, local
order and input; once prepared, persist the exact operation ID, expected version and request body.
Show snapshot age and pending state instead of pretending actions are committed. Browser quota or
eviction can limit durability; report a failed local save rather than accepting it silently.

## Flow

1. **Online:** authenticate, download authorized assignments and save a snapshot in IndexedDB.
2. **Offline:** read that snapshot and atomically save each pending intent; update a tentative UI.
3. **Reconnect:** authenticate the same user, acquire the synchronization lock and refresh current
   event access/state. Prepare one command per event; send a frozen request through the existing API.
4. **Resolve:** after confirmed acceptance, refresh the snapshot and remove that intent. Retry an
   uncertain request unchanged with bounded backoff; respect Retry-After. A network-online event
   only triggers an attempt—it does not prove [Backend reachability](https://developer.mozilla.org/en-US/docs/Web/API/Navigator/onLine).

[![Proposed offline flow](diagrams/offline-technician-flow.svg)](diagrams/offline-technician-flow.svg)

```mermaid
flowchart TB
    Download[Authenticated download] --> Local[(IndexedDB snapshot)]
    Local --> Work[Offline: read and save pending intent]
    Work --> Reconnect[Reconnect: same-user authentication and refresh]
    Reconnect --> Send[Replay one frozen operation ID and version]
    Send --> Result{Backend result}
    Result -->|Accepted| Refresh[Refresh snapshot and remove confirmed intent]
    Refresh --> Local
    Result -->|Conflict| Review[Keep intent and require user review]
    Result -->|Timeout or temporary error| Retry[Backoff and retry the same request]
    Retry --> Send
```

## Conflicts and privacy

On version/state conflict, stop that event's replay, show server versus pending changes and let the
technician discard or reapply after review. Never silently overwrite server state or adopt a new
version for an uncertain request. Later dependent actions require review after refresh. Authorization
loss stops replay and removes inaccessible cached data. Keep credentials/tokens out of IndexedDB;
lock private work on session expiry/reload until same-user online authentication, and purge on
explicit logout/account switch. Replay runs while the application is open; the existing service
worker continues caching application assets only.
