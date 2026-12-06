# Field Event Management

Find related guides in the [documentation index](DOCUMENTATION_INDEX.md).

Independent .NET 10 Backend and event-ingestion Agent under `server/`, plus the Angular 22
application under `client/`. Repository-wide guidance, Git, CI and build metadata remain at root.
Design: [architecture](ARCHITECTURE.md). Execution and acceptance:
implementation plan (local-only `IMPLEMENTATION_PLAN.md`).

## What the application provides

- **Dispatcher:** live event list and totals, assignment/reassignment, priority, comments, request
  decisions and lifecycle control.
- **Technician:** assigned work, start/wait/resume, comments, available summaries and assignment
  requests.
- **Reliable intake:** authenticated sources, durable Agent database acceptance, selected REST/gRPC
  forwarding and idempotent SQL persistence.
- **Notifications:** persistent inbox, authenticated presence, live updates and session-bound Web
  Push fallback.

SQL Server owns Backend business/identity data and the separate Agent queue database. Both use
checked-in EF migrations. The bootstrap connection screen is available independently. MQTT/AMQP
listeners are skeletons; offline business synchronization is design-only. See
[architecture](ARCHITECTURE.md) for boundaries.

External reports enter through the Agent; Angular uses Backend directly for sign-in, reads, workflow
commands and SignalR. See the
[routing table and responsibility explanation](ARCHITECTURE.md#when-requests-use-the-agent-or-call-backend-directly)
for when each path applies and what remains available during a Backend outage.

The [diagram library](diagrams/DIAGRAM_LIBRARY.md) provides full-size SVGs and reading guides.
Push with every browser process exited remains unverified. Event notification clicks open the
particular event in the role's workspace after sign-in
and a current authorization check. Notifications without an event retain the inbox fallback.

## Find the right instructions

For a Windows x64 presentation, build a self-contained ZIP with
`powershell.exe -ExecutionPolicy RemoteSigned -File scripts/Build-Standalone.ps1`.
Send the ZIP from `artifacts/standalone/Helmas-POC-yyyy-MM-dd`, extract it and run `Start.cmd`.
Each ZIP includes a `Source` folder with current project source, tests, migrations and build scripts.
See the [short standalone instructions](../scripts/windows-standalone/WINDOWS_START.md).
Only this POC profile uses SQLite for both Backend and Agent; ordinary native and Docker setups
use SQL Server for both apps. The recipient needs no SDK, Node, SQL Server or Docker.

| Goal                                 | Guide                                                                                                         |
| ------------------------------------ | ------------------------------------------------------------------------------------------------------------- |
| Start a checkout                     | [Prerequisites](#prerequisites), then [run the stack](#run-the-stack)                                         |
| Run without Docker or WSL            | [Native Windows installation](WINDOWS_NATIVE.md)                                                              |
| Debug application code               | [Native development](#native-development) and [client guide](../client/ANGULAR_DEVELOPMENT.md)                |
| Sign in or configure credentials     | [Authentication](#authentication)                                                                             |
| Submit or recover a report           | [Agent intake and operations](#durable-agent-intake-and-operations)                                           |
| Run checks or regenerate the SDK     | [Verification](#verification)                                                                                 |
| Plan or execute application QA       | [QA test plan and agent workflow](QA_TEST_PLAN.md)                                                            |
| Configure browser notifications      | [Push and presence](#browser-push-and-presence)                                                               |
| Demonstrate the workflow             | [Demo sequence](#demo-sequence-and-reproducible-acceptance)                                                   |
| Diagnose a failure                   | [Health](#health-and-configuration-diagnostics) and [troubleshooting](#shell-equivalents-and-troubleshooting) |
| Read execution results               | Implementation plan (local-only `IMPLEMENTATION_PLAN.md`)                                                     |
| Understand databases and table roles | [Database guide and column reference](DATABASE.md)                                                            |

## Prerequisites

- Globally installed .NET SDK 10.0.404 (pinned in `global.json`). No local SDK is installed or
  downloaded by repository setup.
- Node 24.21.0 with npm 11, and PowerShell 7.4 or later.
- For Compose: Docker Desktop with Linux containers for SQL Server Developer and the application.
- For Windows without Docker/WSL: follow the [native installation](WINDOWS_NATIVE.md), using
  the SQL Server instance already installed on the computer and the SDK HTTPS certificate tools.
- For Compose certificates: OpenSSL 3 (Git for Windows includes it in
  `C:\Program Files\Git\usr\bin`; add that directory to this terminal's PATH if `openssl version` is
  unavailable).
- Microsoft Edge for the configured Playwright browser checks.

## Run the stack

This section starts the Docker Compose stack. If Docker is unavailable, use the independent
[native Windows procedure](WINDOWS_NATIVE.md); it covers selecting an existing SQL instance,
HTTPS, credentials, migrations, startup and optional local service-worker/push configuration without
Docker or WSL.

[![Start the local stack](diagrams/operations/start-stack.svg)](diagrams/operations/start-stack.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart LR
    Checkout[Checkout and prerequisites] --> Config[Supply ignored environment secrets]
    Config --> TLS[Provision and trust development certificates]
    TLS --> Start[Validate Compose and start services]
    Start --> Ready[Check readiness and open Angular]
    Ready --> Login[Sign in with configured demo account]
```

</details>

Follow the fresh-checkout steps once. For an existing installation, retain its credentials,
certificates and volumes, then rebuild/restart only what changed.

Existing checkouts with `.env` and all five certificate/key files in `certs/` can start directly
from repository root:

```powershell
docker compose config --quiet
docker compose up --build -d
```

For a **fresh checkout**, copy `.env.example` to `.env` and set `SQL_SA_PASSWORD`, the three demo
account passwords and `DEMO_AGENT_CLIENT_SECRET` to strong, unique values from your password
manager. Review the non-secret demo identity/source fields in that template. Provision a separate
random source key in `DEMO_SOURCE_API_KEY` for the source caller, and its UTF-8 SHA-256 hex digest
in `DEMO_SOURCE_API_KEY_SHA256`. Agent receives only the digest. The ignored `.env` is the local
demo operator's credential input; production source keys belong in the source caller's secret store.
Docker Compose reads `.env` directly; no setup script is used. Keep an existing `.env` and
certificates when upgrading. Changing `.env` does not change the password inside an initialized SQL
data volume.

```powershell
Copy-Item -LiteralPath .env.example -Destination .env
```

Generate container certificates only when `certs/` does not already contain certificates. Run these
standard OpenSSL commands from repository root in PowerShell, stopping if any command fails. They
create one local development CA and two signed server certificates with the host/container DNS names
used by Compose. No additional OpenSSL configuration file is needed.

```powershell
New-Item -ItemType Directory -Path certs
openssl req -x509 -newkey rsa:3072 -noenc -sha256 -days 365 -subj '/CN=Field Event Management Development CA' -addext 'basicConstraints=critical,CA:TRUE' -addext 'keyUsage=critical,keyCertSign,cRLSign' -keyout certs/ca.key -out certs/ca.crt
openssl req -new -newkey rsa:2048 -noenc -sha256 -subj '/CN=localhost' -addext 'basicConstraints=critical,CA:FALSE' -addext 'keyUsage=critical,digitalSignature,keyEncipherment' -addext 'extendedKeyUsage=serverAuth' -addext 'subjectAltName=DNS:localhost,DNS:backend,DNS:agent,DNS:client,DNS:host.docker.internal,IP:127.0.0.1' -keyout certs/server.key -out certs/server.csr
openssl x509 -req -in certs/server.csr -CA certs/ca.crt -CAkey certs/ca.key -CAcreateserial -days 90 -sha256 -copy_extensions copy -out certs/server.crt
openssl req -new -newkey rsa:2048 -noenc -sha256 -subj '/CN=sql-server' -addext 'basicConstraints=critical,CA:FALSE' -addext 'keyUsage=critical,digitalSignature,keyEncipherment' -addext 'extendedKeyUsage=serverAuth' -addext 'subjectAltName=DNS:sql-server,DNS:localhost,DNS:host.docker.internal,IP:127.0.0.1' -keyout certs/sql-server.key -out certs/sql-server.csr
openssl x509 -req -in certs/sql-server.csr -CA certs/ca.crt -CAkey certs/ca.key -CAcreateserial -days 90 -sha256 -copy_extensions copy -out certs/sql-server.crt
openssl verify -CAfile certs/ca.crt -purpose sslserver -verify_hostname backend certs/server.crt
openssl verify -CAfile certs/ca.crt -purpose sslserver -verify_hostname sql-server certs/sql-server.crt
```

After successful verification, remove the temporary CA signing key and requests, then restrict
access to the remaining private keys with Windows tools:

```powershell
Remove-Item -LiteralPath certs/ca.key, certs/ca.srl, certs/server.csr, certs/sql-server.csr
$certificateUser = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
icacls.exe certs /inheritance:r /grant:r "${certificateUser}:(OI)(CI)F" 'SYSTEM:(OI)(CI)F'
```

The five retained files are `ca.crt`, `server.crt`, `server.key`, `sql-server.crt` and
`sql-server.key`; `.env` and `certs/` are Git-ignored. Leaf certificates expire after 90 days. Plan
certificate rotation before expiry; never use these development certificates/credentials for
production. CLI option references: [OpenSSL req](https://docs.openssl.org/3.5/man1/openssl-req/),
[OpenSSL x509](https://docs.openssl.org/3.5/man1/openssl-x509/) and
[Compose environment interpolation](https://docs.docker.com/compose/how-tos/environment-variables/variable-interpolation/).

Default addresses are client `https://localhost:4200`, Backend `https://localhost:5001`, Agent
`https://localhost:5002`, and SQL on `localhost,14333`. Set `CLIENT_HTTPS_PORT` in `.env` if 4200 is
already occupied; for example, use **4300** when 4200 is occupied. Compose updates Backend CORS from
that setting. Nginx serves only the Angular SPA; requests go directly to Backend.

Browser/native Windows clients require explicit trust of the generated local CA. For a newly
provisioned machine/user, the standard Windows command is
`Import-Certificate -FilePath certs/ca.crt -CertStoreLocation Cert:\CurrentUser\Root`. This imports
only the public CA. Trust is specific to the current Windows user; another machine/user needs its
own deliberate setup. Do not bypass TLS validation. Deployment tests use an explicit CA for their
own requests.

```powershell
docker compose ps
docker compose logs --tail 50 backend agent
docker compose stop
```

`stop` preserves SQL/Agent/key volumes. No automatic reset or data deletion is performed. Brokers
are not needed or started by this bootstrap configuration. Compose's one-shot `startup-setup`
service prepares Agent/Backend volume ownership and copies SQL TLS certificates with restricted
SQL-user permissions. SQL Server, Backend and Agent wait for setup to complete; Backend and Agent
also wait for SQL's encrypted health probe. The application containers remain non-root, and
existing data/key volumes are preserved. A successful exited setup container is expected.

## Native development

The Agent's Visual Studio / `dotnet run` **https** profile uses `https://localhost:5003`,
so it can run beside the Docker Agent on 5002. Use 5003 when sending reports to the native Agent.

For a machine with no Docker or WSL, start with the complete
[native Windows installation](WINDOWS_NATIVE.md). The commands below also support debugging
native .NET processes against an existing Compose SQL instance.

Restore the pinned EF tool with `dotnet tool restore`. Configure Backend through user secrets or
environment variables: `Backend:SqlConnectionString` must name a database with
`Encrypt=True;TrustServerCertificate=False`, and `Backend:AllowedOrigins:0` must be the exact client
HTTPS origin. Configure `Delivery:BackendUrl` for Agent. Missing/insecure settings fail startup.

Regular Agent runs default to `AgentDatabase:Provider=1` (SQL Server). Set
`ConnectionStrings:AgentDatabase` to the same trusted instance with its own catalog, such as
`FieldEventsAgent`, retaining `Encrypt=True;TrustServerCertificate=False`. The SQL login needs
database access and `VIEW SERVER PERFORMANCE STATE` on SQL Server 2022 for the server-volume
capacity probe ([Microsoft permissions](https://learn.microsoft.com/en-us/sql/relational-databases/system-dynamic-management-objects/sys-dm-os-volume-stats-transact-sql?view=sql-server-ver17)).
Missing probe permission fails readiness/admission rather than reporting fictitious free space.
Compose configures the separate Agent catalog automatically. Existing SQLite files/volumes are
preserved; this switch creates a fresh SQL queue and does not transfer an existing backlog.
Drain the old queue before switching, or keep it intact until a deliberate data-transfer procedure
is agreed. The standalone POC sets provider `2` and retains its SQLite migration history.

For the local Compose SQL instance, use `Server=tcp:127.0.0.1,14333` and the existing `.env` SQL
password in that native configuration. Keep encryption and certificate validation enabled and target
`Database=FieldEvents`. System databases such as `master` are rejected by application
initialization. The explicit IPv4 TCP endpoint matches Compose's loopback-only port binding.

Migrations default to disabled in both hosts. For local development set
`Database__ApplyMigrationsOnStartup=true` in each terminal, or apply them manually with the standard
EF tool (after supplying the relevant connection settings):

```powershell
dotnet ef database update --context AppDbContext --project server/FieldEventManagement.Backend
dotnet ef database update --context SqlServerAgentDbContext --project server/FieldEventManagement.Agent
```

Backend database timing is configured with `Backend:SqlRetryCount` (default 3, zero disables
execution retries) and `Backend:InitializationTimeout` (default `00:01:00`, covering startup schema
checks, optional migration and demo seeding). Runtime and EF design-time setup read the same retry
setting. Compose exposes `BACKEND_SQL_RETRY_COUNT` and `BACKEND_INITIALIZATION_TIMEOUT` through the
template `.env`; native hosts use the standard `Backend__SqlRetryCount` and
`Backend__InitializationTimeout` environment variables. Keep the initialization budget consistent
with your orchestration startup/readiness allowance.

The Agent defaults to `data/field-events-agent.db` relative to its working directory (`/app/data` in
Compose), with pooling disabled and WAL enabled at startup. Never delete a database to resolve a
migration failure. Production should apply reviewed SQL or an EF migration bundle using a deployment
identity; the runtime account should have only its necessary data privileges.

Demo seeding defaults to disabled. Compose sets the `Demo` options from `.env`: three accounts,
Dispatcher/Technician roles, an authorization-code/PKCE SPA client, a confidential
client-credentials Agent, `events.ingest` scope, source metadata and its grant. It creates missing
records while preserving existing passwords, disabled users and client secrets. A mismatched Agent
secret fails startup; editing `.env` does not rotate stored credentials. Native seeding uses the
same `Demo:*` keys in user secrets or standard environment variables.

To reuse the already-trusted CA certificates, set these standard Kestrel environment variables in
each .NET terminal, from repository root:

```powershell
$env:ASPNETCORE_Kestrel__Certificates__Default__Path = (Resolve-Path certs/server.crt).Path
$env:ASPNETCORE_Kestrel__Certificates__Default__KeyPath = (Resolve-Path certs/server.key).Path
```

Stop the Compose Backend/Agent first if using their same ports: `docker compose stop backend agent`.
Keep SQL running. Launch each application in its own terminal from root:

```powershell
dotnet run --project server/FieldEventManagement.Backend
dotnet run --project server/FieldEventManagement.Agent
cd client
npm ci
npm start
```

To use an alternate Angular port such as **4500**, run `npm start -- --port 4500` and set Backend's
`Backend:AllowedOrigins:0` to `https://localhost:4500`. The API stays on 5001. Match the allowed
origin to your chosen Angular port. After stopping native processes, restore containers with
`docker compose start backend agent`.

If using the SDK development certificate instead of the explicit Kestrel certificate paths, its
standard commands are:

```powershell
dotnet dev-certs https --check
dotnet dev-certs https --trust
```

The second command creates/trusts the ASP.NET development certificate for the current user. Native
SQL connections also require trust of the container CA. Angular uses `certs/server.crt` and `.key`.
Public API address is configured in `client/src/environments/environment.ts` (production) or
`environment.development.ts` (development), selected by Angular file replacements. These are public
build-time values; changing them requires rebuilding Angular. Both .NET hosts load
`appsettings.json` plus `appsettings.Development.json` or `appsettings.Production.json`, then
higher-priority user secrets/environment overrides. Production requires explicit service
URLs/origins/credentials. Native and Compose require their own correctly configured trust stores.

## Authentication

Open Angular and select **Sign in**, using a configured demo email/password from the ignored
operator `.env`. Sign-in is an Angular component in a named folder with separate TypeScript, HTML
and SCSS files; sign-out runs directly from the header through the antiforgery-protected Identity
logout endpoint, and there are no Razor pages. CSRF-protected Identity account APIs establish a
Secure, HttpOnly cookie for server SSO. Operational APIs require JWT bearer credentials. Code + S256
PKCE handles token issuance; there is no OAuth password grant or registration API.

For native development, configure `Authentication:Issuer`, `SpaClientId` and `SpaOrigin` alongside
the Backend settings. Match CORS, SPA origin and registered redirect/logout URLs. Account calls use
credentials and antiforgery validation; the supported demo/native profile uses same-site HTTPS
origins (`localhost`, separate ports). Production also requires separate signing/encryption
certificate paths/passwords in secure configuration. Compose retains the standard development
certificate store in `backend-identity-keys` and Data Protection in `backend-keys`.

Tokens/claims stay in browser memory. Only nonce/PKCE redirect correlation uses session storage,
including the intermediate Angular login navigation. Reload requires SSO or sign-in. Refresh rotates
through OpenIddict, renewal is serialized, and the seven-day absolute session cannot be extended by
refresh/SSO. Session logout revokes subsequent API access; requests already running may finish. See
[identity design](ARCHITECTURE.md#7-identity-and-security) for policy and limits.

Agent `MachineAuthentication` settings hold the fixed public issuer and its confidential
credentials. Requests use its configured Backend network URL; one cache supplies REST and gRPC
credentials. Source options are `SourceAuthentication:Sources:<index>:SourceId`, `ApiKeySha256` and
`IsEnabled`. `POST /api/v1/source/auth` verifies the source key and reports authenticated identity;
it does not accept an event into the queue. Use `POST /api/v1/source/events` for durable event
intake with the same source key.

## Durable Agent intake and operations

[![Source intake and durable delivery](diagrams/ingestion/source-intake.svg)](diagrams/ingestion/source-intake.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
sequenceDiagram
    participant Source
    participant Agent
    participant Backend
    participant User as Authorized workspace
    Source->>Agent: Submit stable source event
    Agent->>Agent: Commit local payload and receipt
    Agent-->>Source: 202 means local durability
    Agent->>Backend: Retry selected transport until durable receipt or dead letter
    Backend->>Backend: Commit business data and notification intent
    Backend-->>User: Live invalidation or inbox/push notice
    User->>Backend: Fetch authorized event
```

</details>

Send HTTPS requests to `https://localhost:5002/api/v1/source/events` with `X-Api-Key` supplied from
the source caller's secret configuration. Example body:

```json
{
  "schemaVersion": 1,
  "externalEventId": "pump-17-incident-0001",
  "type": "pump-alarm",
  "title": "Pump stopped",
  "description": "Inspection requested",
  "locationLabel": "Station 17",
  "latitude": 32.123456,
  "longitude": 34.5,
  "priority": 2,
  "occurredAtUtc": "2026-11-27T10:15:00.000Z"
}
```

The authenticated key determines SourceId; a body cannot override it. Priority is 1=Low, 2=Normal,
3=High, 4=Critical. Coordinates are optional together, within latitude/longitude ranges and at most
six decimal places. Timestamp requires an explicit offset/UTC and at most three fractional digits.
Type/title are required; identifiers reject edge whitespace and compare case-sensitively. Text
preserves Unicode and whitespace. See shared [limits](../server/contracts/IngestionLimits.cs) and
[canonical vectors](../server/contracts/canonical-v1-vectors.json).

HTTP **202** contains `messageId` (UUIDv7) and `acceptedAtUtc` only after the Agent database receipt and
payload commit together. Identical external identity/payload returns the original receipt, even
while admission is full. Changed input under the same identity returns **409**; validation errors
return **400**; capacity, watermark, write or commit failure returns **503**, never an
acknowledgment. Body/rate limits also apply. A 202 proves local durability, not Backend delivery.

Set `AGENT_DELIVERY_TRANSPORT=Grpc` or `Rest` in ignored `.env`, then run
`docker compose up -d agent` to recreate the host with that setting. Native configuration uses
`Delivery__Transport`. There is one selected transport, no automatic fallback, and one durable retry
layer. Both use the same machine-token cache, with one token renewal attempt on unauthorized
responses. Permanent validation/conflict/authentication/configuration failures dead-letter;
unavailable, timeout, 429 and server failures retry. Auth failures retain data and require an
operator to fix credentials and replay. A valid matching Backend persistence receipt is required for
Delivered; arbitrary successful HTTP status is insufficient. A release does not automatically replay
dead letters. Correct the cause and explicitly replay affected items through the authenticated
operations endpoint.

The worker scans at startup, coalesces post-commit channel wakeups and polls at the configured
fallback interval for missed wakeups and due retries. Each lane claims only one item and owns an
isolated context. SQL Server transactions acquire a database-scoped exclusive `sp_getapplock`
before receipt/capacity reads or queue writes. The POC uses SQLite WAL and non-deferred serializable
transactions. Both serialize short queue writes and keep network calls outside a
transaction. Deadlines fit inside leases, expired leases are reclaimable, and completion requires
the current unexpired owner. Shutdown leaves in-flight items recoverable. Parallelism does not
guarantee source ordering or exactly-once delivery.

Operations use a separate operator key over HTTPS (`X-Operator-Key`). Source and machine credentials
do not grant operations access. Configure `AGENT_OPERATOR_ID` and `AGENT_OPERATOR_API_KEY_SHA256`;
an empty digest disables operations access. Keep the raw `AGENT_OPERATOR_API_KEY` only with the
operator/caller, never in the Agent container. Generate a distinct key and compute its digest using
standard PowerShell/.NET APIs, then save the values only in ignored operator configuration:

```powershell
$operatorKey = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$operatorDigest = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($operatorKey)))
```

| Method and Agent path                              | Behavior                                                                                                                      |
| -------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------- |
| `GET /api/v1/operations/queue/summary`             | Counts/bytes by state, measured outstanding/storage/free-space totals and current admission rejection reason                  |
| `GET /api/v1/operations/queue/dead-letters?skip=0` | Stable bounded pages of 100 metadata rows; payload/private text omitted                                                       |
| `POST /api/v1/operations/queue/{messageId}/replay` | DeadLetter only; resets attempts/scheduling, preserves original identity/hash/payload/receipt/history; appends operator audit |

Cleanup removes at most 1,000 eligible Delivered payloads per configured interval;
Pending/Processing/DeadLetter payloads are never removed. Receipts and append-only
claim/outcome/replay audit rows survive for the demo lifetime. Logical count/byte checks and insert
share one database write transaction. SQL storage measures allocated data/log file bytes and the
minimum free space across their server volumes; the SQLite POC measures its DB/WAL/SHM files and
local free space. These are admission watermarks, not a byte-exact storage quota. Deletion does not imply
filesystem shrinkage. Retained receipts/audit can eventually fill storage: provision headroom and
review manual backup/archival policy; do not delete outstanding work or reset the database.

## Backend ingestion and live dispatcher flow

Sign in as a dispatcher; the header's side menu opens the dispatcher workspace directly, and every
section (events, assignment requests, technicians, notifications) is its own route. The lazy Angular
page uses generated Events/Notifications clients, a signal store and AG Grid Community with stable
event IDs. Select a row, or focus a cell and press Enter, for event detail, history and comments.
Paging, supported sorting and filters are server-owned; use the workspace controls to change the
query. Loading, errors, retry and live connection state are visible. SignalR listeners are
registered before the initial snapshot; newer invalidations cancel stale reads, and reconnect
fetches authoritative list/inbox state. Notifications merge by stable ID with bounded notice
history; session end cancels requests, clears private state and stops live updates. The snackbar is
based on the authenticated inbox, not untrusted event payloads from the socket.

| Backend surface                                  | Authorization / behavior                                                                                                                                           |
| ------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `POST /api/v1/ingestion/events`                  | Agent JWT and enabled source grant; 201 after first commit, 200 for identical duplicate, 400 invalid envelope/hash, 403 ungranted source, 409 conflicting identity |
| gRPC `Ingestion.SubmitEvent`                     | Same ingestion service, grant, canonical hash and SQL transaction; matching typed persistence receipt; validation/conflict/permission/unavailable codes            |
| `GET /api/v1/events?skip=0&take=25`              | Role-filtered list; stable selected sort with ID tie-breaker; page size at most 100                                                                                |
| `GET /api/v1/events/{id}`                        | Dispatcher or current assignee; persisted detail and opaque Base64 rowversion                                                                                      |
| `GET /api/v1/events/{id}/history?skip=0&take=25` | Current resource access; stable timestamp/ID ordering, bounded page                                                                                                |
| `GET /api/v1/notifications?skip=0&take=25`       | Current human's inbox only, stable timestamp/ID descending                                                                                                         |
| `/hubs/events`                                   | Authenticated human session, exact browser Origin and token expiry; no client-controlled audience/group registration                                               |

One SQL SaveChanges transaction creates the New event, machine audit history, active dispatcher
inbox rows and separate NotificationDelivery/LiveInvalidation outbox work. Unique MessageId and
source/external identity resolve retries using a fresh context and recalculated canonical
fingerprint. The event ID and stored receive time stay original; `acceptedMessageId` acknowledges
the incoming validated envelope, including an identical external event retried via another Agent
store. gRPC receipt timestamps preserve full stored precision; business occurrence timestamps still
follow canonical v1's millisecond precision.

The typed outbox dispatcher uses bounded claims, SQL rowversion/lease fencing, recovery, send
deadlines and retained retry/dead-letter state. It revalidates connection session eligibility before
sends, so revoked/disabled sessions are excluded even though SignalR caches its initial principal.
Payloads are generic notification metadata or invalidation IDs; clients fetch authorized data.
`Outbox` settings select 1s scan, 5s send deadline, 30s lease, 20 attempts and 1s-to-60s retry
backoff. `Ingestion:MaxBodyBytes` bounds REST and gRPC input at 32 KiB. Settings validate at
startup. Durable ACK eligibility precedes live send; multi-tab presence and per-subscription push
work determine fallback. Delivery is at least once; reconnect/inbox reconciliation handles missed
sends without fabricating delivery acknowledgments.

A repeatable source simulator persists its public JSON fixture so repeated calls reuse the external
ID, random title and occurrence time. Supply the caller key only through `DEMO_SOURCE_API_KEY` and
use an ignored artifact path:

```powershell
New-Item -ItemType Directory -Force -Path artifacts | Out-Null
./scripts/Send-SourceEvent.ps1 -AgentUrl https://localhost:5002 -ExternalEventId demo-incident-001 -PayloadPath artifacts/demo-incident-001.json
```

Run the same command to verify the original receipt, not a changed-input conflict. Use a new
external ID and fixture path for a new event. Repeat the scenario with each configured transport
when checking transport parity.

## Future broker skeletons

`Mqtt` and `Amqp` are named standard options with `Enabled=false`. Enabling either fails startup
explicitly: there is no listener, broker-client dependency or pretend ACK.
[BrokerMessageMapping](../server/FieldEventManagement.Agent/Sources/Brokers/BrokerMessageMapping.cs)
validates the same JSON event shape and replaces any supplied SourceId with the broker-authenticated
ACL identity. A producer must preserve a stable external ID across retransmission; MQTT/AMQP
delivery tags are not business identities.

The opt-in `future-brokers` Compose profile contains Mosquitto 2.0.22 and RabbitMQ 4.2.0-management;
the default stack starts neither. It publishes no host ports. Standard
[Mosquitto configuration](../brokers/mosquitto.conf), [ACL](../brokers/mosquitto.acl) and
[RabbitMQ configuration](../brokers/rabbitmq.conf) require mutual TLS. Issue broker server certificates
with the matching broker DNS SANs and source client certificates before connecting; the default
application certificate is not claimed to cover broker hostnames. Mount only public CA/server
certificate/server key, never CA private keys. Provision source client certificates and dedicated
broker principals/vhosts/queue/topic ACLs before future integration. The example MQTT ACL permits
only certificate CN `demo-source` to publish its own source topic; RabbitMQ's guest account remains
loopback-restricted, and consumers need a separate restricted account. Optional images/configuration
are not acceptance of live broker integration; the profile is reserved for future adapter
development.

Future MQTT: QoS 1 or 2, persistent sessions and bounded in-flight delivery; use a client with
manual inbound acknowledgment and ACK only after Agent database commit. Broker retransmission is
deduplicated by SourceId/external ID. QoS alone does not prove application durability. Future AMQP:
durable queue/exchange, persistent publisher messages/confirms, bounded prefetch and manual consumer
ACK after the same commit. On temporary admission failure pause/requeue without acknowledging;
invalid/conflicting payload goes to a configured durable quarantine/DLX rather than an infinite hot
retry. Credentials and source mapping are server-owned.

## Verification

Choose checks by the behavior you changed. Run suites that interrupt shared SQL sequentially; do not
overlap outage browser scenarios with database integration tests.

| Check                                 | Establishes                                          | Does not establish               |
| ------------------------------------- | ---------------------------------------------------- | -------------------------------- |
| Build, Roslyn, ESLint, typecheck      | Static contracts and configured diagnostics          | Runtime correctness              |
| Unit/component tests                  | Local rules, UI events and controlled failures       | Real SQL/network behavior        |
| SQL/transport integration             | Provider constraints and cross-service behavior      | OS notification presentation     |
| Production browser tests              | Routes, authentication, worker and user interactions | Physical Windows clicks          |
| Provider/manual notification scenario | Delivery in the recorded browser/OS conditions       | Every closed-browser environment |

```powershell
dotnet restore FieldEventManagement.slnx --locked-mode
dotnet build FieldEventManagement.slnx --no-restore
dotnet test FieldEventManagement.slnx --no-build --settings .runsettings --filter "Category!=Integration" --logger trx --results-directory artifacts/coverage/dotnet
npm ci --prefix client
npm run verify --prefix client
dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore
```

`npm run verify` runs strict lint, Angular type checking, unit tests and production build. .NET
tests cover configuration boundaries, host/OpenAPI discovery, selected package APIs and a real
HTTP/2 gRPC fixture with certificate trust checks. Its test-certificate trust is isolated to the
test client, not a global TLS bypass. The gRPC fixture is not Backend ingestion acceptance.

### Coverage and test quality

For test-type selectors, visual HTML/SVG reports and the reusable coverage agent, use the
[testing guide](../tests/TESTING_GUIDE.md). Test-owned commands and classification live there; CI keeps
unit, component, persistence, compatibility and provider results separate.

The checked-in `.runsettings` enables the Microsoft Code Coverage collector already supplied by
`Microsoft.NET.Test.Sdk`. Pass `--settings .runsettings` to produce Cobertura reports for Agent and
Backend. Tests, dependency assemblies, generated `obj` sources and EF migrations are outside the
application coverage denominator. Handwritten configuration, validators, persistence and workflows
remain included even when uncovered. No additional .NET collector or custom test runner is required.
See [Microsoft's collector configuration](https://learn.microsoft.com/en-us/visualstudio/test/customizing-code-coverage-analysis).

Results appear below `artifacts/coverage/dotnet/<run-id>/`. VSTest can also retain intermediate
copies inside TRX `In` directories; do not count those copies again. Display each assembly's line
and branch percentages with standard PowerShell/XML:

```powershell
Get-ChildItem artifacts/coverage/dotnet -Recurse -Filter *.cobertura.xml |
  Where-Object { $_.FullName -notmatch '[/\\]In[/\\]' } |
  ForEach-Object {
    [xml]$report = Get-Content -LiteralPath $_.FullName -Raw
    foreach ($assembly in $report.coverage.packages.package) {
      [pscustomobject]@{
        Assembly = $assembly.name
        Lines = '{0:P2}' -f [double]::Parse($assembly.'line-rate', [cultureinfo]::InvariantCulture)
        Branches = '{0:P2}' -f [double]::Parse($assembly.'branch-rate', [cultureinfo]::InvariantCulture)
      }
    }
  }
```

Use a new results directory for a separate run or suite selection; never average percentages from
overlapping reports. The non-integration command deliberately omits SQL-dependent business paths.
For full .NET coverage, supply the [integration prerequisites](#provider-and-deployment-tests) and run
the solution without that filter, still passing `.runsettings`. Coverage measures executed lines
and branches, not whether assertions are correct. It does not combine with browser acceptance or
physical Web Push delivery into one percentage. Current measurements and the test-quality audit
are recorded in [the quality review](QUALITY_REVIEW.md#coverage-and-test-quality-audit--4-december-2026).

Angular's normal `npm test` and `npm run verify` also collect coverage. See the
[client coverage instructions](../client/ANGULAR_DEVELOPMENT.md#coverage-reports). CI publishes
coverage artifacts and percentage summaries. No arbitrary minimum threshold is enforced; uncovered
behavior remains visible rather than being excluded to raise the reported percentage.

OpenIddict compatibility tests run in the normal .NET suite. They host the real issuer/validation
middleware in ASP.NET TestServer, backed by a disposable SQLite store and ephemeral keys. They check
discovery/public JWKS, client credentials, signed JWT validation and rejection of bad credentials,
scopes, missing tokens and tampered signatures. This is an in-process package check, not application
login, SQL-backed identity or network TLS acceptance.

```powershell
dotnet test tests/FieldEventManagement.Backend.Tests -c Release --filter FullyQualifiedName~OpenIddictCompatibilityTests
```

The production Angular client is generated from the checked-in
[`server/contracts/backend-openapi.json`](../server/contracts/backend-openapi.json) using OpenAPI
Generator 7.27.0 pinned by image digest and standard
[`client/openapi-generator-config.json`](../client/openapi-generator-config.json). From repository
root, with Backend running, refresh the real export and regenerate:

```powershell
Invoke-WebRequest -Uri https://localhost:5001/openapi/v1.json -OutFile server/contracts/backend-openapi.json
npm run generate:api --prefix client
npm run verify --prefix client
```

The separate standard [`compose.openapi.yaml`](../compose.openapi.yaml) runs only the CLI generator,
without application secrets, TLS keys or runtime services. It mounts the public spec/config
read-only and only the generated output writable; the tool container has no network. Windows uses
Docker's default root ownership for these build artifacts. On Linux, match the host UID/GID so
subsequent host formatting can write the files (CI does this):

```sh
cd client
OPENAPI_GENERATOR_UID=$(id -u) OPENAPI_GENERATOR_GID=$(id -g) npm run generate:api
```

The generator's standard supporting-file filter omits publishing scripts/docs/ package scaffolding.
Prettier's standard organize-imports plugin removes unused imports from upstream templates;
generated files are not edited manually. Generated upstream annotations are retained, generated code
is outside owned-code ESLint rules, and the real application's strict TypeScript compilation still
checks it. The server emits OpenAPI **3.0** with strict numeric JSON types to avoid the generator's
3.1 numeric-union empty-model limitation. Host tests compare exported paths/schemas to the real
document; CI regenerates from the snapshot and checks `git diff` before Angular verification. To
check reproducibility, regenerate again and compare the generated diff. No custom generator schema,
template, postprocessor script or runner is used.

### Provider and deployment tests

Cross-service deployment checks live under `Integration/` in Backend.Tests, using standard xUnit
facts, theories, traits and a class fixture. The fast CI job selects `Category!=Integration`; the
additional isolated Grpc/Rest integration matrix provisions Compose and runs all .NET suites plus
production browser regressions. After starting Compose, run the deployment checks with VSTest's
standard settings file:

```powershell
dotnet test tests/FieldEventManagement.Backend.Tests -c Release --settings .runsettings --filter "Category=Integration"
```

This also runs real SQL provider tests: supply `Backend__SqlConnectionString` in the test process
environment, using the native encrypted SQL endpoint above. The fixture creates a unique
`FieldEventsTest_<guid>` database and removes only that database afterward. The SQL login needs
database creation privileges for these tests. No secret belongs in `.runsettings`. For HTTP
deployment checks alone, filter `FullyQualifiedName~DeploymentTests`; for SQL alone, filter
`FullyQualifiedName~SqlPersistenceTests`. Ordinary tests include real isolated SQLite file
migrations and the complete domain state/trigger matrix.

Use your configured client port in `.runsettings`; only test endpoints belong there. The public CA
is copied to the test output through a standard MSBuild `None` item; tests never search parent
directories for repository files. These integration tests check real schema/startup, uniqueness,
concurrency, rollback, ownership constraints, real identity/protected probes, health, CORS, client
deep links/manifest and TLS rejection. Production browser scenarios exercise the source-to-workspace
business flow.

Use the selected [routine QA groups](QA_TEST_PLAN.md#smoke-and-routine-regression) against the
running production stack after the production build (`npm run build --prefix client`) and certificate
setup. Set `FIELD_EVENTS_CLIENT_URL` for a
different client port. Browser checks cover connection, SPA deep links, keyboard entry,
service-worker registration, HTTP cache/security headers, a real two-version deployment, Angular
login/SSO/ logout, automatic renewal and negative state/nonce checks. The event-ingestion suite adds
source → SQL/grid/inbox acceptance, duplicate/ conflict handling, Agent/Backend restart and SQL
outage recovery. The full non-provider selection (`--grep-invert '@provider'`) includes those service
interruptions; use an isolated stack or existing authorization for their impact, with one worker and
no overlapping .NET integration run. An unfiltered browser run additionally selects real-provider
and manual Windows scenarios; select those explicitly through the QA plan.

Full `.NET` verification uses
`dotnet test FieldEventManagement.slnx -c Release --settings .runsettings --logger trx`. Supply the
test process with the encrypted `Backend__SqlConnectionString`, `MachineAuthentication__Issuer`,
`ClientId`, `ClientSecret`, and caller-only `DEMO_SOURCE_API_KEY`/`DEMO_SOURCE_ID` environment
values. Machine credential variable names use the full double-underscore prefix, for example
`MachineAuthentication__ClientSecret`. Keep secrets out of runsettings. Agent transport tests call
the real Backend; source tests call the real Agent.

Authentication browser checks require `DEMO_DISPATCHER_EMAIL` and `DEMO_DISPATCHER_PASSWORD` in the
test process environment. On Node 24, set `$env:NODE_OPTIONS='--use-system-ca'` to let Playwright's
Node-side fault-injection requests use the already-approved Windows root CA. Certificate validation
stays enabled. Run `npm run test:browser --prefix client -- authentication.spec.ts --workers=1`.
Authentication tests disable traces/screenshots/video to avoid retaining credential exchanges.

## Application updates and caching

The worker prefetches versioned app-shell assets and lazily caches optional media. When a new
version is downloaded, an accessible prompt lets the user save their work and click **Reload**; the
application does not force an automatic reload or activate a new version beneath an existing tab.
Subscriptions end with the Angular injector. Unrecoverable versions also offer a recovery reload;
failed downloads keep the current working session.

`ngsw.json`, `ngsw-worker.js` and `index.html` return
`Cache-Control: no-cache, no-store, must-revalidate` while retaining CSP and other security headers.
`dataGroups` is explicitly empty: no private API/identity data is cached by the worker. Public
Angular environment values are bundled with the selected build. The offline technician bonus remains
design only; a future public-data cache requires a separate policy.

Angular lint covers application/tests, templates, browser tests and Playwright configuration with
zero warnings and no inline suppressions. .NET uses SDK Roslyn recommended analyzers and selected
strict diagnostics with warnings as errors during every normal project build; CI also verifies
formatting. There are no separate PowerShell/MJS lint runners.

## Health and configuration diagnostics

| Endpoint                     | Current meaning                                                                                                    |
| ---------------------------- | ------------------------------------------------------------------------------------------------------------------ |
| Backend `/health/live`       | Process liveness, independent of SQL                                                                               |
| Backend `/health/ready`      | Encrypted SQL connectivity and applied application migrations                                                      |
| Agent `/health/live`         | Process liveness, independent of Backend                                                                           |
| Agent `/health/ready`        | Durable Agent database schema, logical capacity and physical storage headroom; Backend reachability is excluded    |
| Agent `/health/dependencies` | Development-only Backend HTTPS probe; 200/503 reflects connectivity                                                |
| Agent `/health/diagnostics`  | Development-only admission state, real outstanding rows/bytes, storage/free-space measurements and selected limits |

Both hosts default to Warning-level JSON console logging: warnings, errors and critical failures
are shown; routine request, SQL and worker information is suppressed. W3C `Activity` trace
propagation and correlated ProblemDetails remain enabled. If explicitly enabled at Information,
HTTP logging records method, status and duration with framework scopes; it excludes
query strings, bodies and credential headers. Unexpected-error logs record exception type and trace
ID rather than private exception messages. Detailed Agent probes are absent in Production.

### OpenTelemetry (basic POC)

Both server hosts collect request/HttpClient spans, runtime/HTTP metrics and application telemetry.
Development prints spans and metrics with the official console exporters. Existing JSON console
logs and Warning-level defaults remain; enable a category at Information only when needed.
Production has no telemetry exporter until an OTLP endpoint is configured.

To send traces, metrics and logs to an existing local collector, set these standard variables in
PowerShell before starting either host from the repository root:

```powershell
$env:OTEL_EXPORTER_OTLP_ENDPOINT = 'http://localhost:4318'
$env:OTEL_EXPORTER_OTLP_PROTOCOL = 'http/protobuf'
# Start Backend or Agent with your existing launch command in this shell.
```

The endpoint and protocol must match your collector. Unset `OTEL_EXPORTER_OTLP_ENDPOINT` to
turn off OTLP export. Each host defaults to its application name as `service.name`; standard
`OTEL_SERVICE_NAME` and `OTEL_RESOURCE_ATTRIBUTES` can override resource identity. Keep collector
credentials outside source control and use trusted HTTPS for remote collectors. No collector,
dashboard or browser instrumentation is bundled. See the official
[OTLP exporter guidance](https://opentelemetry.io/docs/languages/dotnet/exporters/#otlp).

Backend application telemetry includes `workflow.command`, `outbox.dispatch`, `push.delivery`,
`workflow.commands`, `push.deliveries`, `push.delivery.duration` (seconds) and `outbox.backlog`.
Agent telemetry includes `queue.forward`, `queue.forwardings`, `queue.dead_letters` and
`queue.backlog`. Backlog collection reads the database and omits a measurement when unavailable.
Tags use command kinds, transport and outcomes; payloads and user/event IDs are excluded from
application metrics. `/health` spans are filtered while health request metrics remain.
Background work starts its own trace; context is not persisted across queue/outbox storage.
gRPC delivery uses HttpClient instrumentation without additional RPC-specific instrumentation.

Delivery limits live in Agent `appsettings.json`: concurrency 4, timeout 5s, lease 30s, 10,000
outstanding rows, 64 MiB outstanding payload, 512 MiB storage, 128 MiB minimum free disk, 32 KiB
body, seven-day delivered-payload retention and five-minute cleanup. Named-field `IValidateOptions`
validators run at startup; timer/HTTP ranges, units, transport and capacity relationships are
checked. Admission, forwarding and delivered-payload cleanup use the durable queue. Pending,
Processing and DeadLetter rows consume logical capacity. Retry settings are explicit in
`appsettings.json`: 20 attempts, 1s base delay, 60s cap with 50–100% jitter, and a 1s fallback scan.
Retry-After is a lower bound.

Public Angular API/authority/hub values are in its standard environment files. The canonical public
authority is `https://localhost:5001/`; Compose Agent uses `https://backend:5001` as the same
Backend's internal network address. The fixed issuer/internal-endpoint distinction is recorded in
architecture decision 17; browser and machine profiles must preserve that same authority.

CI builds .NET and Angular independently and defines isolated Grpc/Rest full-stack integration jobs.
Package locks are committed inputs; newly generated locks are reviewed alongside package changes. No
changes are automatically committed or published. The standard TRX logger writes into each .NET test
project's `TestResults/`. For an ignored local browser smoke report, run
`npm run test:browser --prefix client -- workspace.spec.ts --workers=1 --reporter=list,html` with `PLAYWRIGHT_HTML_OPEN=never`;
Playwright uses its normal `client/playwright-report/` directory. These generated reports are local
evidence, not repository sources.

## Browser push and presence

[![Push enablement and receipt](diagrams/notifications/push-presence.svg)](diagrams/notifications/push-presence.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TD
    Enable[Enable through explicit browser gesture] --> Binding[Bind subscription to current user session]
    Binding --> Event[Relevant event occurs]
    Event --> Online{Eligible tab ACKs inbox notice?}
    Online -->|Yes| Inbox[Inbox available; push fallback suppressed]
    Online -->|No| Provider[Independent Web Push delivery]
    Provider --> OS[Browser and OS decide presentation]
    OS --> Click[User clicks notification]
    Click --> Access[Sign in if needed; open authorized event detail]
```

</details>

The application uses authenticated multi-tab Online/Offline presence, durable inbox ACK fallback and
independent Web Push retries. Enable push explicitly in the workspace; denied permission or absent
subscriptions never prevents inbox use. ACK confirms an authorized inbox merge; **Mark read**
remains a separate action.

Push defaults to disabled. Supply persistent P-256 VAPID values through the existing ignored `.env`
fields shown in `.env.example`: `PUSH_ENABLED=true`, `PUSH_SUBJECT` (operator mailto/HTTPS contact),
`PUSH_PUBLIC_KEY` and `PUSH_PRIVATE_KEY`. Use the native .NET P-256 ECDsa key exporter or your
secret manager: public key is the Base64URL uncompressed point (0x04 + 32-byte X + 32-byte Y);
private key is the Base64URL 32-byte D. Generate once, retain securely, and reuse across normal
restarts. Never place private material in Angular or source. Native hosting maps these to standard
`Push__...` environment overrides. Compose already maps them. Recreate the Backend after changing
environment values; preserve SQL and Data Protection volumes. Defaults/allowlisted provider domains,
timeout, TTL and subscription cap are owned by Backend `appsettings.json`. The sender uses
[Lib.Net.Http.WebPush](https://github.com/tpeczek/Lib.Net.Http.WebPush).

**Disable push on this browser** removes its bindings; other devices remain active. Sign-out revokes
the current server session even if native unsubscribe fails, preserving other eligible sessions.
Offline sign-out reports that remote revocation could not be confirmed. Signing in as another user
cannot take over an existing endpoint; explicit enable obtains a fresh browser subscription.

Run deterministic notification tests with the normal .NET/Angular commands above. For
production-browser checks, populate the documented demo account/source process environment,
`FIELD_EVENTS_AGENT_URL=https://localhost:5002` and trusted Node CA settings, then run:

```powershell
npm run test:browser --prefix client -- notifications.spec.ts --grep-invert '@provider' --workers=1
npm run test:browser --prefix client -- notifications.spec.ts --grep '@provider' --workers=1
```

The provider test uses Playwright's isolated persistent Edge profile and enables background
networking. It enrolls against a real provider, closes all app tabs, receives an encrypted generic
notification through Angular's service worker, opens the actual payload target, signs in and
verifies the particular event detail. A blank tab keeps the browser running. It does not establish fully terminated
browser support or perform a physical Windows notification click. Keep provider checks separate from
deterministic CI. Run browser outage/restart tests separately from .NET SQL integration tests
because they deliberately interrupt the shared local database.

For reproduction, enable push in regular Edge, close all app tabs while keeping Edge running, then
assign/reassign the event and click the actual OS notification. Complete login if requested and
verify the related event detail against current authorization. Record the browser/OS and whether tabs or the entire process
were closed. Fully exited browser push is environment-dependent and is not universally guaranteed.
Recorded outcomes belong to
notification verification (local-only `IMPLEMENTATION_PLAN.md#610-phase-6-notifications-presence-and-push--28-november-2026`).

### Fully exited Edge acceptance on Windows

Run the separate, interactive scenario against the existing production stack:

```powershell
npm run test:browser --prefix client -- closed-browser-push.spec.ts --workers=1
```

Supply the same demo dispatcher/source process environment and trusted Node CA as the provider tests
above. Save work and exit every Edge window and its tray/background session first. The test checks
all `msedge` processes and fails before enrollment if any remain; it never force-kills an unrelated
browser or changes Windows/Edge policy. Do not run another Edge-based suite concurrently.

The test launches a headed, isolated profile retained under
`artifacts/closed-browser-push/edge-profile`. In that foreground window, click **Enable push for
this session** yourself, then allow notifications through the real Edge site permission prompt. If
this retained profile already has real `granted` permission, the test clicks Enable automatically.
A DevTools permission override is deliberately not used. The profile can contain
authentication/subscription state and must remain ignored and local. The test retains the profile
between runs, while disabling only its own server-side subscription during cleanup.

After enrollment it closes its browser normally, verifies zero Edge processes again, and submits a
fresh source event through an independent HTTP client. That client keeps the human bearer token only
in memory, queries the correlated event/inbox item without ACKing it, and never opens a page while
waiting for receipt. The emitted evidence contains public IDs, timestamps, browser/Windows metadata
and process counts, not credentials, endpoint capabilities or tokens.

There are two explicit human observation gates. The console prints a unique `Set-Content` command
for each; run it from another PowerShell terminal only after the stated observation:

1. See the **new Windows notification** while no Edge window was manually reopened. Confirm receipt
   using the first command. A provider acceptance or an old notification is insufficient.
2. Click that actual notification, sign in if requested, and reach the related event detail. Confirm
   using the second command. The workspace feed must ACK the correlated notice, and the authorized
   event read must succeed.

Each confirmation has a bounded wait and a fresh run identifier; elapsed time, old files or the
test's own HTTP reads cannot satisfy it. Windows may wake a background handler after dispatch; zero
processes is asserted before dispatch, not throughout notification handling. The test itself never
reopens the browser. A click-opened window is left for the user to close normally afterward.

This case is tagged `@provider`, `@closed-browser` and `@manual`, so the existing deterministic CI
exclusion for `@provider` also excludes it. Playwright attaches `closed-browser-evidence`, including
which manual gates actually completed. A failure or an unperformed gate must not be recorded as
closed-browser acceptance. Current app policy also requires an unrevoked eligible session, with a
seven-day absolute lifetime; the provider TTL is five minutes. Longer absence is a separate policy
decision. See Microsoft's
[closed-Edge notification support](https://blogs.windows.com/msedgedev/2020/11/16/improving-notifications-badging-microsoft-edge/)
and
[Windows versus built-in WNS client policy](https://learn.microsoft.com/en-us/deployedge/microsoft-edge-policies/ForceBuiltInPushMessagingClient).

## Frontend theme, focus and integration checks

The toolbar's **Dark theme** toggle switches Material and the Community grid through their native
theme APIs. It initially follows the system and saves only `field-events-theme` (`light` or `dark`)
in localStorage; blocked storage leaves the toggle usable. Feature text, surfaces and borders use
Material tokens. Bootstrap remains layout/grid-only. No Enterprise grid features are used.

Keyboard users can activate **Skip to content**, open a focused grid cell with Enter and cancel
assignment with Escape, returning focus to the trigger. Workspace navigation focuses its routed
content; active links identify the current page. Both role event grids scroll horizontally inside
their own viewport on mobile, and their controls wrap. Focus/reconnect/live changes re-fetch
authorized snapshots, cancel stale reads and clear private state on logout. Available-title search
uses native stable Signal Forms submission and schema validation; command/authentication/selection
forms are typed Signal Forms.

### Event grids, filters and totals

Both role workspaces load server pages of events, including closed and cancelled states by default.
Column filters and sorting in AG Grid operate on the **loaded page**, not the entire matching
database set. Use the page controls to retrieve other records; a title absent from the current page
can still exist elsewhere.

There is no filter form above the grid: the grid is the only filter and sorting surface, and its
column filters never reach the server. The twelve statistic cards below it therefore count the full
server-side result for the role, independently of local column filters — applying a grid title/state
filter does not narrow the cards. The technician page shows the same twelve cards over its own
assigned events. List and summary are separate requests and may observe concurrent changes.

State and priority render through client label mappings while their contracts remain numeric. Both
grids show occurrence time; the dispatcher adds received time and assignee, and the technician adds
updated time. Dispatcher assignee names come from the first technician page, capped at the API
maximum; unknown or unavailable names fall back to the stored identifier. The Technicians page shows
presence and active workload counts. **Show events** expands a technician's row into a paginated
active-assignment list with event-detail links, status and priority. Only the expanded row loads
events; switching/collapsing rows cancels its reads. Assignments update through the live feed, and
closed/cancelled events are excluded to match the workload count. The dispatcher event filter remains
available for inspecting all assignments, including terminal events.

Run the normal `npm ci --prefix client` and `npm run verify --prefix client` gates. For the focused
production browser suite, populate the same demo environment as other browser checks and run:

```powershell
npm run test:browser --prefix client -- frontend-quality.spec.ts --workers=1
```

The API-outage scenario uses Playwright's supported worker-blocking option so page routing can
inject the failure. Existing service-worker/update/provider suites separately test the actual
production worker. Tests cover light/dark persistence, body-text contrast, mobile/tablet overflow,
keyboard/focus, errors/retry and focus refresh; they do not claim exhaustive assistive-technology
certification. Native .NET host tests verify exported OpenAPI and typed workflow/notification
contracts; normal CI regenerates the pinned SDK and fails on drift. See
frontend verification (local-only `IMPLEMENTATION_PLAN.md#611-phase-7-frontend-quality-and-integration--28-november-2026`).

## Demo sequence and reproducible acceptance

Use the configured accounts in `.env`; never copy credentials into a demo recording. Keep the
selected transport visible through Agent diagnostics. Run .NET integration suites before browser
fault scenarios, since those scenarios interrupt shared SQL.

1. Sign in as dispatcher; send a stable source fixture using the existing
   `scripts/Send-SourceEvent.ps1` and a caller-provided key. Observe the event, initial history and
   inbox without reloading. Reuse the same fixture path/ID to get the original receipt; changed data
   under that ID returns 409.
2. Stop only the local Backend (`docker compose stop backend`). Submit another source event: 202
   acknowledges Agent database durability. Start Backend, then observe queue recovery and exactly one
   persisted event, with no volume reset.
3. Set `AGENT_DELIVERY_TRANSPORT` to the other supported value (`Grpc` or `Rest`) in `.env`,
   recreate only Agent, and resend the saved identical source fixture. The original receipt/event
   remains; restore your chosen transport afterward.
4. Enable technician push in regular Edge, close the app tabs while retaining another Edge tab, and
   assign the event as dispatcher. Click the Windows notification and open the authorized technician
   event. Work, wait/resume and add a comment; observe history and dispatcher live updates.
5. Reassign to the other technician. The former owner loses detail/comment access; the new owner can
   open it. Close the new owner's app tabs to test push fallback; click and reauthorize through the
   inbox. Finish with dispatcher Close/Cancel as allowed. Fully exited browser delivery is an
   environment limitation.

[![Reproducible workflow demo](diagrams/operations/workflow-demo.svg)](diagrams/operations/workflow-demo.svg)

<details>
<summary>View editable Mermaid source</summary>

```mermaid
flowchart TB
    Fixture[Send stable source fixture] --> Live[Observe dispatcher event, history and inbox]
    Live --> Retry[Resend unchanged fixture to verify original receipt]
    Retry --> Outage[Stop Backend only and submit next report]
    Outage --> Recover[Start Backend and observe durable recovery]
    Recover --> Transport[Repeat unchanged identity with other transport]
    Transport --> Assign[Assign offline technician and test supported push scenario]
    Assign --> Work[Start, wait, resume and comment]
    Work --> Reassign[Reassign and verify old owner loses access]
    Reassign --> Finish[Close or cancel through allowed transition]
```

</details>

A POSIX caller with a saved public fixture can use the native curl equivalent:

```sh
curl --fail-with-body --cacert certs/ca.crt \
  -H "X-Api-Key: $DEMO_SOURCE_API_KEY" -H 'Content-Type: application/json' \
  --data-binary @artifacts/demo-payload.json https://localhost:5002/api/v1/source/events
```

Keep the same file unchanged for retries. The key comes from the caller's process environment, not
source control or a new configuration loader.

The automated equivalents are `event-ingestion.spec.ts`, `event-workflow.spec.ts`,
`notifications.spec.ts` and `frontend-quality.spec.ts`, backed by real SQL/SQLite, authentication,
transaction, queue and notification suites. Actual user-performed Windows results are recorded
separately in plan section 6.10.

## Shell equivalents and troubleshooting

The documented Compose, dotnet, npm and EF commands work in PowerShell or Bash on Linux/macOS. For
Linux/macOS first-time setup, use `cp .env.example .env`, `mkdir certs` and the same quoted OpenSSL
certificate commands above. `rm` replaces the explicit cleanup `Remove-Item` command; protect keys
with `chmod 700 certs` and `chmod 600 certs/*.key`. For Linux Compose, allow the non-root .NET image
group to read the shared server key while retaining native-user ownership:

```sh
set -euo pipefail
runtime_uid="$(docker compose run --rm --no-deps --entrypoint /bin/sh startup-setup -c 'printf "%s" "$APP_UID"')"
[[ "$runtime_uid" =~ ^[0-9]+$ ]]
sudo chgrp "$runtime_uid" certs/server.key
chmod 640 certs/server.key
chmod 644 certs/ca.crt certs/server.crt certs/sql-server.crt
```

These are permissions on explicitly provisioned local TLS files, not a storage reset. The SQL
certificate initializer copies its key with SQL-user ownership. Follow your OS's deliberate CA-trust
setup. On Debian or Ubuntu, copy only the public CA to `/usr/local/share/ca-certificates/` and run
`sudo update-ca-certificates`. CI does this only on its disposable runner. For native settings use
`export Backend__AllowedOrigins__0=https://localhost:4300` in place of PowerShell
`$env:Backend__AllowedOrigins__0=...`; supply the remaining values from your secret manager. Avoid
sourcing the Compose `.env` as shell code: Compose values such as the display name contain unquoted
spaces. Node 24 provides native `--env-file=.env` for caller processes needing that standard file.

| Symptom                                | Check / recovery                                                                                                                                                                    |
| -------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Browser certificate error              | Verify CA trust, SAN/hostname and expiry; do not bypass verification                                                                                                                |
| SQL startup/authentication failure     | Existing volume retains its password; align operator credentials rather than resetting data                                                                                         |
| Backend readiness 503                  | Check SQL and reviewed pending EF migrations; liveness alone does not establish readiness                                                                                           |
| Source 202 but no event                | Check Agent diagnostics, selected transport, backlog and dead letters; 202 proves local commit only                                                                                 |
| Push absent while app is open          | Inbox ACK intentionally suppresses fallback; close every app tab for that user and keep Edge running                                                                                |
| Provider accepted but no Windows toast | Confirm real site permission, check Windows notification settings, and compare a normal Edge launch with the isolated test profile; provider acceptance does not prove presentation |
| Sign-in rate limited                   | Wait for the configured window; do not increase limits to conceal a test/setup problem                                                                                              |
| Native SPA on another port             | Align client environment, Backend allowed origin, SPA origin and registered OIDC redirect/logout URLs                                                                               |
| MQTT/AMQP enabled                      | These are deliberate skeletons and fail startup; keep disabled for the working flow                                                                                                 |

For Windows delivery diagnostics, inspect the enabled
`Microsoft-Windows-PushNotification-Platform/Operational` and
`Microsoft-Windows-TWinUI/Operational` event logs around the recorded UTC send time. Avoid copying
notification payloads or push endpoints into shared logs. Running push services and a provider's
successful response do not establish that Windows displayed the notification. If neither a new toast
nor a Notification Center entry appears, keep receipt unconfirmed and investigate the browser/profile
and Windows activation path before changing server retry, TTL or browser policy. A comparison run
must enroll in normally launched Edge, confirm zero Edge processes before a fresh source event,
and use the same human receipt/click gates.

## Optional destructive demo reset

Stopping/restarting preserves data. A reset is **not required** for upgrades, verification, password
or initialization failures. Only for a disposable demo you intend to erase, the operator may run
`docker compose down --volumes`, then `docker compose up --build -d`. This permanently removes this
Compose project's SQL events/accounts/history, Agent queue/receipts and persisted identity/Data
Protection keys. Existing `.env` and certificate files remain. Review the named volumes and confirm
the environment is disposable before executing a reset.

## Review and assistance disclosure

Codex assisted with design, implementation and verification. The submitting candidate must review
and understand the code and decisions. Detailed participation and scoped results are maintained in
the review record (local-only `IMPLEMENTATION_PLAN.md#8-human-review-and-ai-assistance-record`), not inferred
from this operating guide. Hosted GitHub CI is an optional follow-up; the workflow's presence does
not establish a hosted run.
