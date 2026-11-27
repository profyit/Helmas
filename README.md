# Field Event Management

Independent .NET 10 Backend and event-ingestion Agent under `server/`, plus the
Angular 22 application under `client/`. Repository-wide guidance, Git, CI and
build metadata remain at root. Design: [architecture](ARCHITECTURE.md). Execution
and acceptance: [implementation plan](IMPLEMENTATION_PLAN.md).

## Current implementation

Phases 0–3 are implemented; scoped verification is recorded in implementation
plan sections 6.4–6.7. Hosted GitHub
Actions execution is not claimed.

Backend owns a SQL Server Identity/OpenIddict and business schema; Agent owns a
separate SQLite queue and retained deduplication receipts. Both have checked-in
EF migrations and startup schema verification. The synchronous event domain
enforces lifecycle, role/ownership, audit and reassignment rules. Compose enables
demo migration/seeding explicitly. Backend readiness verifies its application
schema. Agent readiness checks its durable admission capacity and storage;
Backend reachability is reported independently.

Authentication uses Angular account screens, Identity/OpenIddict, PKCE, rotating
refresh tokens, session revocation and separate Agent/source credentials.
Agent intake, retries and both forwarding adapters are implemented. Backend
ingestion, business APIs/UI and notification delivery remain later phases. The Angular connection screen is not
the assignment E2E flow. Database tables alone do not implement these features.

## Prerequisites

- Globally installed .NET SDK 10.0.404 (pinned in `global.json`). No local SDK is
  installed or downloaded by repository setup.
- Node 24.21.0 with npm 11, and PowerShell 7.4 or later.
- Docker Desktop with Linux containers for Compose and SQL Server Developer.
- OpenSSL 3 for container certificates (Git for Windows includes it in
  `C:\Program Files\Git\usr\bin`; add that directory to this terminal's PATH
  if `openssl version` is unavailable).
- Microsoft Edge for the configured Playwright browser checks.

## Run the bootstrap stack

Existing checkouts with `.env` and all five certificate/key files in `certs/`
can start directly from repository root:

```powershell
docker compose config --quiet
docker compose up --build -d
```

For a **fresh checkout**, copy `.env.example` to `.env` and set
`SQL_SA_PASSWORD`, the three demo account passwords and `DEMO_AGENT_CLIENT_SECRET`
to strong, unique values from your password manager. Review the non-secret demo
identity/source fields in that template. Provision a separate random source key
in `DEMO_SOURCE_API_KEY` for the source caller, and its UTF-8 SHA-256 hex digest
in `DEMO_SOURCE_API_KEY_SHA256`. Agent receives only the digest. The ignored
`.env` is the local demo operator's credential input; production source keys
belong in the source caller's secret store. Docker
Compose reads `.env` directly; no setup script is used. Keep an existing `.env`
and certificates when upgrading. Changing `.env` does not change the password
inside an initialized SQL data volume.

```powershell
Copy-Item -LiteralPath .env.example -Destination .env
```

Generate container certificates only when `certs/` does not already contain
certificates. Run these standard OpenSSL commands from repository root in
PowerShell, stopping if any command fails. They create one local development CA
and two signed server certificates with the host/container DNS names used by
Compose. No additional OpenSSL configuration file is needed.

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

After successful verification, remove the temporary CA signing key and requests,
then restrict access to the remaining private keys with Windows tools:

```powershell
Remove-Item -LiteralPath certs/ca.key, certs/ca.srl, certs/server.csr, certs/sql-server.csr
$certificateUser = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
icacls.exe certs /inheritance:r /grant:r "${certificateUser}:(OI)(CI)F" 'SYSTEM:(OI)(CI)F'
```

The five retained files are `ca.crt`, `server.crt`, `server.key`,
`sql-server.crt` and `sql-server.key`; `.env` and `certs/` are Git-ignored.
Leaf certificates expire after 90 days. Plan certificate rotation before expiry;
never use these development certificates/credentials for production. CLI option
references: [OpenSSL req](https://docs.openssl.org/3.5/man1/openssl-req/),
[OpenSSL x509](https://docs.openssl.org/3.5/man1/openssl-x509/) and
[Compose environment interpolation](https://docs.docker.com/compose/how-tos/environment-variables/variable-interpolation/).

Default addresses are client `https://localhost:4200`, Backend
`https://localhost:5001`, Agent `https://localhost:5002`, and SQL on
`localhost,14333`. Set `CLIENT_HTTPS_PORT` in `.env` if 4200 is already occupied;
the current local verification uses **4300**. Compose updates Backend CORS from
that setting. Nginx serves only the Angular SPA; requests go directly to Backend.

Browser/native Windows clients require explicit trust of the generated local CA.
For a newly provisioned machine/user, the standard Windows command is
`Import-Certificate -FilePath certs/ca.crt -CertStoreLocation Cert:\CurrentUser\Root`.
This imports only the public CA. This persistent user security-setting change was
explicitly approved and completed on 26 November 2026; production browser tests
now pass with normal TLS validation. Trust is specific to the current Windows
user; another machine/user needs its own deliberate setup. Do not bypass TLS
validation. Deployment tests use an explicit CA for their own requests.

```powershell
docker compose ps
docker compose logs --tail 50 backend agent
docker compose stop
```

`stop` preserves SQL/Agent/key volumes. No automatic reset or data deletion is
performed. Brokers are not needed or started by this bootstrap configuration.
Compose's one-shot `volume-permissions` service gives the image's non-root
`APP_UID` ownership of the Agent data and Backend key directories. SQL startup
waits for certificate provisioning; Backend waits for SQL's encrypted health
probe. These services preserve existing volume contents.

## Native development

Restore the pinned EF tool with `dotnet tool restore`. Configure Backend through
user secrets or environment variables: `Backend:SqlConnectionString` must name
a database with `Encrypt=True;TrustServerCertificate=False`, and
`Backend:AllowedOrigins:0` must be the exact client HTTPS origin. Configure
`Delivery:BackendUrl` for Agent. Missing/insecure settings fail startup.

For the local Compose SQL instance, use `Server=tcp:127.0.0.1,14333` and the
existing `.env` SQL password in that native configuration. Keep encryption and
certificate validation enabled and target `Database=FieldEvents`. System
databases such as `master` are rejected by application initialization.
The explicit IPv4 TCP endpoint matches Compose's
loopback-only port binding and passed native SQL readiness verification.

Migrations default to disabled in both hosts. For local development set
`Database__ApplyMigrationsOnStartup=true` in each terminal, or apply them manually
with the standard EF tool (after supplying the relevant connection settings):

```powershell
dotnet ef database update --project server/FieldEventManagement.Backend
dotnet ef database update --project server/FieldEventManagement.Agent
```

The Agent defaults to `data/field-events-agent.db` relative to its working
directory (`/app/data` in Compose), with pooling disabled and WAL enabled at
startup. Never delete a database to resolve a migration failure. Production
should apply reviewed SQL or an EF migration bundle using a deployment identity;
the runtime account should have only its necessary data privileges.

Demo seeding defaults to disabled. Compose sets the `Demo` options from `.env`:
three accounts, Dispatcher/Technician roles, an authorization-code/PKCE SPA
client, a confidential client-credentials Agent, `events.ingest` scope, source
metadata and its grant. It creates missing records while preserving existing
passwords, disabled users and client secrets. A mismatched Agent secret fails
startup; editing `.env` does not rotate stored credentials. Phase 2 enables the
real identity endpoints. Native seeding uses the
same `Demo:*` keys in user secrets or standard environment variables.

To reuse the already-trusted CA certificates, set these standard Kestrel
environment variables in each .NET terminal, from repository root:

```powershell
$env:ASPNETCORE_Kestrel__Certificates__Default__Path = (Resolve-Path certs/server.crt).Path
$env:ASPNETCORE_Kestrel__Certificates__Default__KeyPath = (Resolve-Path certs/server.key).Path
```

Stop the Compose Backend/Agent first if using their same ports:
`docker compose stop backend agent`. Keep SQL running. Launch each application
in its own terminal from root:

```powershell
dotnet run --project server/FieldEventManagement.Backend
dotnet run --project server/FieldEventManagement.Agent
cd client
npm ci
npm start
```

Native verification used Angular port **4500**, with
`npm start -- --port 4500` and Backend's `Backend:AllowedOrigins:0` set to
`https://localhost:4500`. The API stays on 5001. Match the allowed origin to
your chosen Angular port. After stopping native processes, restore containers
with `docker compose start backend agent`.

If using the SDK development certificate instead of the explicit Kestrel
certificate paths, its standard commands are:

```powershell
dotnet dev-certs https --check
dotnet dev-certs https --trust
```

The second command creates/trusts the ASP.NET development certificate for the
current user. This SDK certificate was not newly trusted during verification;
the already-approved CA files above were used instead. Native SQL connections
also require trust of the container CA. Native and Compose checks both passed
with normal certificate validation.
Angular uses `certs/server.crt` and `.key`. Public API
address is configured in `client/src/environments/environment.ts` (production)
or `environment.development.ts` (development), selected by Angular file replacements.
These are public build-time values; changing them requires rebuilding Angular.
Both .NET hosts load `appsettings.json` plus `appsettings.Development.json` or
`appsettings.Production.json`, then higher-priority user secrets/environment
overrides. Production requires explicit service URLs/origins/credentials. Native
and Compose trust are separate acceptance checks.

## Authentication

Open Angular and select **Sign in**, using a configured demo email/password from
the ignored operator `.env`. Sign-in and sign-out confirmation are Angular
components in named folders with separate TypeScript, HTML and SCSS files; there are no Razor
pages. CSRF-protected Identity account APIs establish a Secure, HttpOnly cookie
for server SSO. Operational APIs require JWT bearer credentials. Code + S256
PKCE handles token issuance; there is no OAuth password grant or registration API.

For native development, configure `Authentication:Issuer`, `SpaClientId` and
`SpaOrigin` alongside the Backend settings. Match CORS, SPA origin and registered
redirect/logout URLs. Account calls use credentials and antiforgery validation;
the supported demo/native profile uses same-site HTTPS origins (`localhost`,
separate ports). Production also requires separate signing/encryption certificate
paths/passwords in secure configuration. Compose retains the standard development
certificate store in `backend-identity-keys` and Data Protection in `backend-keys`.

Tokens/claims stay in browser memory. Only nonce/PKCE redirect correlation uses
session storage, including the intermediate Angular login navigation. Reload
requires SSO or sign-in. Refresh rotates through OpenIddict, renewal is serialized,
and the seven-day absolute session cannot be extended by refresh/SSO. Session
logout revokes subsequent API access; requests already running may finish.
See [identity design](ARCHITECTURE.md#7-identity-and-security) for policy and limits.

Agent `MachineAuthentication` settings hold the fixed public issuer and its
confidential credentials. Requests use its configured Backend network URL; one
cache supplies REST and gRPC credentials. Source options are
`SourceAuthentication:Sources:<index>:SourceId`, `ApiKeySha256` and `IsEnabled`.
`POST /api/v1/source/auth` verifies the source key and reports authenticated
identity; it does not accept an event into the queue. Use
`POST /api/v1/source/events` for durable event intake with the same source key.

## Durable Agent intake and operations

Send HTTPS requests to `https://localhost:5002/api/v1/source/events` with
`X-Api-Key` supplied from the source caller's secret configuration. Example body:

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

The authenticated key determines SourceId; a body cannot override it. Priority
is 1=Low, 2=Normal, 3=High, 4=Critical. Coordinates are optional together, within
latitude/longitude ranges and at most six decimal places. Timestamp requires an
explicit offset/UTC and at most three fractional digits. Type/title are required;
identifiers reject edge whitespace and compare case-sensitively. Text preserves
Unicode and whitespace. See shared [limits](server/contracts/IngestionLimits.cs)
and [canonical vectors](server/contracts/canonical-v1-vectors.json).

HTTP **202** contains `messageId` (UUIDv7) and `acceptedAtUtc` only after the
SQLite receipt and payload commit together. Identical external identity/payload
returns the original receipt, even while admission is full. Changed input under
the same identity returns **409**; validation errors return **400**; capacity,
watermark, write or commit failure returns **503**, never an acknowledgment.
Body/rate limits also apply. A 202 proves local durability, not Backend delivery.

Set `AGENT_DELIVERY_TRANSPORT=Grpc` or `Rest` in ignored `.env`, then run
`docker compose up -d agent` to recreate the host with that setting. Native
configuration uses `Delivery__Transport`. There is one selected transport, no
automatic fallback, and one durable retry layer. Both use the same machine-token
cache, with one token renewal attempt on unauthorized responses. Permanent
validation/conflict/authentication/configuration failures dead-letter; unavailable,
timeout, 429 and server failures retry. Auth failures retain data and require an
operator to fix credentials and replay. A valid matching Backend persistence
receipt is required for Delivered; arbitrary successful HTTP status is insufficient.
Backend ingestion is Phase 4: the current Backend will return an unimplemented/
missing-route failure, so a real business delivery is not claimed yet.

The worker scans at startup, coalesces post-commit channel wakeups and polls at
the configured fallback interval for missed wakeups and due retries. Each lane
claims only one item and owns an isolated context. SQLite WAL and non-deferred
serializable transactions enforce admission/claim atomicity. Microsoft.Data.Sqlite
uses synchronous I/O even through its async APIs; short transactions and the
connection's bounded busy timeout limit contention. No network call occurs in a
transaction. Deadlines fit inside leases, expired leases are reclaimable, and
completion requires the current unexpired owner. Shutdown leaves in-flight items
recoverable. Parallelism does not guarantee source ordering or exactly-once delivery.

Operations use a separate operator key over HTTPS (`X-Operator-Key`). Source and
machine credentials do not grant operations access. Configure `AGENT_OPERATOR_ID`
and `AGENT_OPERATOR_API_KEY_SHA256`; an empty digest disables operations access.
Keep the raw `AGENT_OPERATOR_API_KEY` only with the operator/caller, never in the
Agent container. Generate a distinct key and compute its digest using standard
PowerShell/.NET APIs, then save the values only in ignored operator configuration:

```powershell
$operatorKey = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$operatorDigest = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($operatorKey)))
```

| Method and Agent path | Behavior |
|---|---|
| `GET /api/v1/operations/queue/summary` | Counts/bytes by state, measured outstanding/storage/free-space totals and current admission rejection reason |
| `GET /api/v1/operations/queue/dead-letters?skip=0` | Stable bounded pages of 100 metadata rows; payload/private text omitted |
| `POST /api/v1/operations/queue/{messageId}/replay` | DeadLetter only; resets attempts/scheduling, preserves original identity/hash/payload/receipt/history; appends operator audit |

Cleanup removes at most 1,000 eligible Delivered payloads per configured interval;
Pending/Processing/DeadLetter payloads are never removed. Receipts and append-only
claim/outcome/replay audit rows survive for the demo lifetime. Logical count/byte
checks and insert share one SQLite write transaction. Main DB/WAL/SHM sizes and
free space on the queue's filesystem are additional admission watermarks, not a
byte-exact storage quota. Deletion does not imply filesystem shrinkage. Retained
receipts/audit can eventually fill storage: provision headroom and review manual
backup/archival policy; do not delete outstanding work or reset the database.

## Future broker skeletons

`Mqtt` and `Amqp` are named standard options with `Enabled=false`. Enabling either
fails startup explicitly: there is no listener, broker-client dependency or pretend
ACK. [BrokerMessageMapping](server/FieldEventManagement.Agent/Sources/Brokers/BrokerMessageMapping.cs)
validates the same JSON event shape and replaces any supplied SourceId with the
broker-authenticated ACL identity. A producer must preserve a stable external ID
across retransmission; MQTT/AMQP delivery tags are not business identities.

The opt-in `future-brokers` Compose profile contains Mosquitto 2.0.22 and RabbitMQ
4.2.0-management; the default stack starts neither. It publishes no host ports.
Standard [Mosquitto configuration](brokers/mosquitto.conf),
[ACL](brokers/mosquitto.acl) and [RabbitMQ configuration](brokers/rabbitmq.conf)
require mutual TLS. Issue broker server certificates with the matching broker
DNS SANs and source client certificates before connecting; the default application
certificate is not claimed to cover broker hostnames. Mount only public CA/server certificate/server key, never
CA private keys. Provision source client certificates and dedicated broker
principals/vhosts/queue/topic ACLs before future integration. The example MQTT
ACL permits only certificate CN `demo-source` to publish its own source topic;
RabbitMQ's guest account remains loopback-restricted, and consumers need a
separate restricted account. Optional images/configuration are not acceptance of
live broker integration; the profile is reserved for future adapter development.

Future MQTT: QoS 1 or 2, persistent sessions and bounded in-flight delivery; use a
client with manual inbound acknowledgment and ACK only after SQLite commit.
Broker retransmission is deduplicated by SourceId/external ID. QoS alone does not
prove application durability. Future AMQP: durable queue/exchange, persistent
publisher messages/confirms, bounded prefetch and manual consumer ACK after the
same commit. On temporary admission failure pause/requeue without acknowledging;
invalid/conflicting payload goes to a configured durable quarantine/DLX rather
than an infinite hot retry. Credentials and source mapping are server-owned.

## Verification

```powershell
dotnet restore FieldEventManagement.slnx --locked-mode
dotnet build FieldEventManagement.slnx --no-restore
dotnet test FieldEventManagement.slnx --no-build --filter "Category!=Integration" --logger trx
npm ci --prefix client
npm run verify --prefix client
dotnet format FieldEventManagement.slnx --verify-no-changes --no-restore
```

`npm run verify` runs strict lint, Angular type checking, unit tests and production
build. .NET tests cover configuration boundaries, host/OpenAPI discovery, selected
package APIs and a real HTTP/2 gRPC fixture with certificate trust checks. Its
test-certificate trust is isolated to the test client, not a global TLS bypass.
The gRPC fixture is not Backend ingestion acceptance.

OpenIddict compatibility tests run in the normal .NET suite. They host the real
issuer/validation middleware in ASP.NET TestServer, backed by a disposable
SQLite store and ephemeral keys. They check discovery/public JWKS, client
credentials, signed JWT validation and rejection of bad credentials, scopes,
missing tokens and tampered signatures. This is an in-process package check,
not application login, SQL-backed identity or network TLS acceptance.

```powershell
dotnet test tests/FieldEventManagement.Backend.Tests -c Release --filter FullyQualifiedName~OpenIddictCompatibilityTests
```

The generated Angular SDK compatibility check uses released OpenAPI Generator
7.27.0, pinned by image digest. From repository root with Backend running:

```powershell
New-Item -ItemType Directory -Force -Path artifacts,client/.angular/api-compatibility
Invoke-WebRequest -Uri https://localhost:5001/openapi/v1.json -OutFile artifacts/backend-openapi.json
$workspacePath = (Get-Location).Path
$generatorImage = 'openapitools/openapi-generator-cli:v7.27.0@sha256:949efd0d5cf3c093ef169887b2ebe0879ee2e8074b6476264232ce4fd8ef46d0'
docker run --rm `
  --mount "type=bind,source=$workspacePath/artifacts/backend-openapi.json,target=/input/openapi.json,readonly" `
  --mount "type=bind,source=$workspacePath/client/.angular/api-compatibility,target=/output" `
  $generatorImage generate -i /input/openapi.json -g typescript-angular -o /output `
  --additional-properties=ngVersion=22.3.0,tsVersion=6.0.3,npmName=@field-event-management/api-client,providedInRoot=true,hideGenerationTimestamp=true
cd client
npx prettier --plugin=prettier-plugin-organize-imports --write '.angular/api-compatibility/**/*.ts'
npx tsc --ignoreConfig --noEmit --strict --isolatedModules --importHelpers --noUncheckedSideEffectImports `
  --noImplicitOverride --noPropertyAccessFromIndexSignature --noImplicitReturns --noFallthroughCasesInSwitch `
  --noUncheckedIndexedAccess --exactOptionalPropertyTypes --noUnusedLocals --noUnusedParameters --skipLibCheck `
  --experimentalDecorators --target ES2022 --module preserve --moduleResolution bundler .angular/api-compatibility/index.ts
```

The standard Prettier plugin invokes TypeScript's Organize Imports action to
remove unused imports emitted by upstream templates. No custom templates,
manual generated-code edits or application compiler/lint exceptions are used.
The generator's OpenAPI 3.1 support is labeled beta; the current liveness schema
passes, and later business schemas require their own generation checks. Upstream
generated code retains its own annotations and is not owned application source.
The disposable generated SDK and HTTP test were removed after verification;
production SDK generation/integration belongs to Phase 4. Do not mount `.env`,
certificate keys or the whole repository into the generator container.

Cross-service deployment checks live under `Integration/` in Backend.Tests,
using standard xUnit facts, theories, traits and a class fixture. CI selects
`Category!=Integration` so it does not require a running Compose stack. After
starting Compose, run the deployment checks with VSTest's standard settings file:

```powershell
dotnet test tests/FieldEventManagement.Backend.Tests -c Release --settings .runsettings --filter "Category=Integration"
```

This also runs real SQL provider tests: supply `Backend__SqlConnectionString`
in the test process environment, using the native encrypted SQL endpoint above.
The fixture creates a unique `FieldEventsTest_<guid>` database and removes only
that database afterward. The SQL login needs database creation privileges for
these tests. No secret belongs in `.runsettings`. For HTTP deployment checks
alone, filter `FullyQualifiedName~DeploymentTests`; for SQL alone, filter
`FullyQualifiedName~SqlPersistenceTests`. Ordinary tests include real isolated
SQLite file migrations and the complete domain state/trigger matrix.

Use your configured client port in `.runsettings`; only test endpoints belong
there. The public CA is copied to the test output through a standard MSBuild
`None` item; tests never search parent directories for repository files. These
integration tests check real schema/startup, uniqueness, concurrency, rollback,
ownership constraints, real identity/protected probes, health, CORS, client deep links/manifest and TLS rejection.
They do not establish business-flow acceptance.

Run `npm run test:browser --prefix client` against the running production stack
after the production build (`npm run build --prefix client`) and certificate
setup. Set `FIELD_EVENTS_CLIENT_URL` for a different client port. Browser checks
cover connection, SPA deep links, keyboard entry, service-worker registration,
HTTP cache/security headers, a real two-version deployment, Angular login/SSO/
logout, automatic renewal and negative state/nonce checks. They do not establish
the event business flow.

Full `.NET` verification uses `dotnet test FieldEventManagement.slnx -c Release
--settings .runsettings --logger trx`. Supply the test process with the encrypted
`Backend__SqlConnectionString`, `MachineAuthentication__Issuer`, `ClientId`,
`ClientSecret`, and caller-only `DEMO_SOURCE_API_KEY`/`DEMO_SOURCE_ID` environment
values. Machine credential variable names use the full double-underscore prefix,
for example `MachineAuthentication__ClientSecret`. Keep secrets out of runsettings.
Agent transport tests call the real Backend; source tests call the real Agent.

Authentication browser checks require `DEMO_DISPATCHER_EMAIL` and
`DEMO_DISPATCHER_PASSWORD` in the test process environment. On Node 24, set
`$env:NODE_OPTIONS='--use-system-ca'` to let Playwright's Node-side fault-injection
requests use the already-approved Windows root CA. Certificate validation stays
enabled. Run `npm run test:browser --prefix client -- --workers=1`. Authentication
tests disable traces/screenshots/video to avoid retaining credential exchanges.

## Application updates and caching

The worker prefetches versioned app-shell assets and lazily caches optional media.
When a new version is downloaded, an accessible prompt lets the user save their
work and click **Reload**; the application does not force an automatic reload or
activate a new version beneath an existing tab. Subscriptions end with the
Angular injector. Unrecoverable versions also offer a recovery reload; failed
downloads keep the current working session.

`ngsw.json`, `ngsw-worker.js` and `index.html` return
`Cache-Control: no-cache, no-store, must-revalidate` while retaining CSP and other
security headers. `dataGroups` is explicitly empty: no private API/identity data
is cached by the worker. Public Angular environment values are bundled with the
selected build. The offline technician bonus
remains design only; a future public-data cache requires a separate policy.

Angular lint covers application/tests, templates, browser tests and Playwright
configuration with zero warnings and no inline suppressions. .NET uses SDK
Roslyn recommended analyzers and selected strict diagnostics with warnings as
errors during every normal project build; CI also verifies formatting. There
are no separate PowerShell/MJS lint runners.

## Health and configuration diagnostics

| Endpoint | Current meaning |
|---|---|
| Backend `/health/live` | Process liveness, independent of SQL |
| Backend `/health/ready` | Encrypted SQL connectivity and applied application migrations |
| Agent `/health/live` | Process liveness, independent of Backend |
| Agent `/health/ready` | Durable SQLite schema, logical capacity and physical storage headroom; Backend reachability is excluded |
| Agent `/health/dependencies` | Development-only Backend HTTPS probe; 200/503 reflects connectivity |
| Agent `/health/diagnostics` | Development-only admission state, real outstanding rows/bytes, storage/free-space measurements and selected limits |

Both hosts use standard JSON console logging, W3C `Activity` trace propagation
and correlated ProblemDetails. HTTP logging records method, status and duration
with framework scopes; it excludes query strings, bodies and credential headers.
Unexpected-error logs record exception type and trace ID rather than private
exception messages. Detailed Agent probes are absent in Production.

Delivery limits live in Agent `appsettings.json`: concurrency 4, timeout 5s,
lease 30s, 10,000 outstanding rows, 64 MiB outstanding payload, 512 MiB storage,
128 MiB minimum free disk, 32 KiB body, seven-day delivered-payload retention
and five-minute cleanup. Named-field `IValidateOptions` validators run at
startup; timer/HTTP ranges, units, transport and capacity relationships are
checked. Admission, forwarding and delivered-payload cleanup use the durable
queue. Pending, Processing and DeadLetter rows consume logical capacity.
Retry settings are explicit in `appsettings.json`: 20 attempts, 1s base delay,
60s cap with 50–100% jitter, and a 1s fallback scan. Retry-After is a lower bound.

Public Angular API/authority/hub values are in its standard environment files.
The canonical public authority is `https://localhost:5001/`; Compose Agent uses
`https://backend:5001` as the same Backend's internal network address. The fixed
issuer/internal-endpoint distinction is recorded in architecture decision 17;
real application authentication is implemented; SignalR belongs to Phase 4.

CI builds .NET and Angular independently. Package locks are committed inputs;
newly generated locks are reviewed alongside package changes. No changes are
automatically committed or published.
The standard TRX logger writes into each .NET test project's `TestResults/`.
For an ignored local browser report, run
`npm run test:browser --prefix client -- --reporter=list,html` with
`PLAYWRIGHT_HTML_OPEN=never`; Playwright uses its normal `client/playwright-report/`
directory. These generated reports are local evidence, not repository sources.

## AI assistance

Codex assisted with planning, scaffolding, package compatibility checks and test
implementation. Initial dependency pins were checked against actual restore
constraints; the protobuf pin was corrected after a reported downgrade. Strict
lint findings were fixed without suppressions. Container startup, production
frontend build and SQL TLS connectivity were verified separately from business
acceptance; authentication and push behavior have not been claimed as tested.
