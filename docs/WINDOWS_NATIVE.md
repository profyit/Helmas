# Native Windows installation — without Docker or WSL

Run Backend and Agent as ordinary .NET processes, Angular through its CLI, and SQL Server as a
Windows service. Docker Desktop, WSL, Linux images, OpenSSL and Compose are not required for this
path. This is a local development/demo installation under your Windows account.

| Component                  | Native host                               | Local address / storage                                |
| -------------------------- | ----------------------------------------- | ------------------------------------------------------ |
| Backend and Identity       | .NET HTTPS launch profile                 | `https://localhost:5001`                               |
| Durable ingestion Agent    | .NET HTTPS launch profile                 | `https://localhost:5002`                               |
| Angular                    | Angular CLI HTTPS server                  | `https://localhost:4200`                               |
| Business and identity data | SQL Server Windows service                | `tcp:localhost,14334`, database `FieldEventsNative`    |
| Agent queue                | Embedded SQLite; no separate installation | `%LOCALAPPDATA%\Helmas\agent\field-events-agent.db`    |
| Development settings       | .NET user secrets                         | Separate existing Backend/Agent `UserSecretsId` stores |

External reports still enter through Agent. Browser reads, authentication, commands and SignalR
use Backend, following the [existing routing boundaries](../ARCHITECTURE.md#when-requests-use-the-agent-or-call-backend-directly).
MQTT/AMQP listeners remain skeletons; offline business synchronization remains a future design.

## Install prerequisites

- Windows with PowerShell 7.4 or later and Git.
- .NET SDK **10.0.404**, as pinned by [global.json](../global.json).
- Node **24.21.0**, with npm 11, as required by the repository.
- **SQL Server 2022 Express (Database Engine, not LocalDB)** or SQL Server 2022 Developer for local
  development. Use Microsoft's [SQL Server Windows installation guide](https://learn.microsoft.com/en-us/sql/database-engine/install-windows/install-sql-server).
  Install Database Engine Services, choose Windows authentication and add your Windows account as
  a SQL administrator for this local demo. Choose a dedicated instance such as `HELMAS`; an existing
  instance can also be used if its owner permits the network/certificate configuration below.
- SQL Server Configuration Manager and the Windows Certificates MMC snap-in for SQL TLS setup.
  SSMS is useful for checking the database but is not required by the application.
- Edge or another browser with trusted localhost HTTPS support.

Installing SQL Server and configuring its service/certificate requires Windows administrator
rights. Run the application terminals as your regular Windows user. No repository command installs
software, changes SQL services or modifies trust automatically.

The connection validator requires `Encrypt=True;TrustServerCertificate=False`. Default LocalDB or
an automatically generated, untrusted SQL certificate does not satisfy this installation procedure.
Keep the current validation enabled; configure a verifiable SQL endpoint instead.

## Configure native SQL Server once

Use a certificate issued by your organization's trusted CA when available. It must cover the SQL
machine name and `localhost`, allow Server Authentication, and give the SQL service access to its
private key. Follow Microsoft's [SQL certificate requirements](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/certificate-requirements?view=sql-server-ver16)
and [certificate configuration procedure](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/configure-sql-server-encryption).

For a dedicated local demo instance, you can create an explicitly trusted self-signed certificate.
Run this block once in **administrator PowerShell**, from the checkout root. It creates a separate
SQL certificate; it does not replace existing application/Compose certificates.

```powershell
$sqlDnsName = [System.Net.Dns]::GetHostEntry($env:COMPUTERNAME).HostName
$sqlCertificate = New-SelfSignedCertificate `
  -Type SSLServerAuthentication `
  -Subject "CN=$sqlDnsName" `
  -DnsName @($sqlDnsName, 'localhost') `
  -CertStoreLocation Cert:\LocalMachine\My `
  -Provider 'Microsoft RSA SChannel Cryptographic Provider' `
  -KeySpec KeyExchange -KeyAlgorithm RSA -KeyLength 2048 `
  -KeyUsage DigitalSignature, KeyEncipherment `
  -KeyExportPolicy NonExportable `
  -NotAfter (Get-Date).AddMonths(6)
New-Item -ItemType Directory -Path certs/windows -Force | Out-Null
Export-Certificate -Cert $sqlCertificate -FilePath certs/windows/sql-server.cer | Out-Null
$sqlCertificate | Select-Object Subject, Thumbprint, NotAfter
```

Preserve the thumbprint for selecting the certificate. Do not create another certificate on routine
startup. If DNS lookup fails, obtain the machine's correct DNS name from Windows/your administrator
before creating it. SQL Server needs a legacy key-exchange provider; the default certificate
provider is not a substitute for the explicit provider above.

1. In `certlm.msc`, open **Personal → Certificates**, locate this certificate, then **All Tasks →
   Manage Private Keys**. Grant **Read** to the SQL service account shown in SQL Server
   Configuration Manager, such as `NT SERVICE\MSSQL$HELMAS` for the example named instance.
2. In SQL Server Configuration Manager, open **SQL Server Network Configuration → Protocols for
   HELMAS**. Enable **TCP/IP**. In TCP/IP properties, **IP Addresses → IPAll**, clear **TCP Dynamic
   Ports** and set **TCP Port** to `14334`. This guide uses a fixed port, so SQL Browser is unnecessary.
3. In the protocol properties, select the certificate on the **Certificate** tab and set **Force
   Encryption** to **Yes**. Restart **only that SQL instance** to apply the changes. Do not change an
   existing shared instance without its owner's agreement.
4. Return to a regular PowerShell terminal as the Windows user who will run Backend. Trust the
   public certificate for that user:

```powershell
Import-Certificate -FilePath certs/windows/sql-server.cer `
  -CertStoreLocation Cert:\CurrentUser\Root | Out-Null
Test-NetConnection localhost -Port 14334
```

For a CA-issued certificate, trust its issuing CA chain instead of importing the server leaf as a
root. Certificate trust and Windows SQL permissions must apply to the actual account running
Backend. Restrict SQL network access to the local machine; this demo needs no inbound firewall
opening for other computers. If TCP is reachable but startup reports a certificate error, check the
selected thumbprint, private-key permission, expiry and SAN before proceeding.

## Prepare application HTTPS

Run the remaining commands from the repository root as your **regular Windows user**. Create/trust
the SDK's localhost certificate, then export a separate PEM pair for Angular using the supported
[dotnet dev-certs commands](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-dev-certs).

```powershell
dotnet --version
node --version
npm --version
dotnet restore
dotnet tool restore
npm ci --prefix client
New-Item -ItemType Directory -Path certs/windows -Force | Out-Null
$certificateUser = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
icacls.exe certs/windows /inheritance:r /grant:r "${certificateUser}:(OI)(CI)F" 'SYSTEM:(OI)(CI)F'
dotnet dev-certs https --trust
if (!(Test-Path certs/windows/https.pem) -and !(Test-Path certs/windows/https.key)) {
  dotnet dev-certs https --export-path certs/windows/https.pem --format PEM --no-password
}
if (!(Test-Path certs/windows/https.pem) -or !(Test-Path certs/windows/https.key)) {
  throw 'The HTTPS PEM/key pair is incomplete. Inspect the existing files before exporting again.'
}
```

Accept the Windows trust dialog. The PEM private key is unencrypted for Angular CLI use; the
directory is Git-ignored and restricted to your user and SYSTEM. Preserve it between runs. Rotate
expired certificates explicitly and re-export the pair together after checking existing files.
The native SQL certificate and the ASP.NET HTTPS certificate have different requirements and roles.

## Configure the demo once with user secrets

Both .NET projects already declare `UserSecretsId`; do not run `user-secrets init`. The following
uses the framework's [JSON input support](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-10.0#json-structure-flattening-in-visual-studio)
to store settings outside the checkout. User secrets are local development storage, not an encrypted
production vault. Native processes do **not** load Compose's `.env` automatically.

Use this block for a **new native demo installation**. On an existing installation, preserve the
stored account passwords and Agent secret; seeding does not rotate them. Prompted values do not
become literal command-history entries. Use distinct strong account passwords satisfying Identity's
password policy (at least six characters with upper/lowercase, a digit and a symbol).

```powershell
$dispatcherPassword = Read-Host 'Dispatcher password' -MaskInput
$technicianPassword = Read-Host 'Technician password' -MaskInput
$secondTechnicianPassword = Read-Host 'Second technician password' -MaskInput
$agentClientSecret = Read-Host 'Agent client secret (long random value)' -MaskInput
$sourceApiKey = Read-Host 'Source API key (long random value)' -MaskInput
$sourceKeyHash = [Convert]::ToHexString(
  [System.Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($sourceApiKey))
).ToLowerInvariant()
$agentDirectory = Join-Path $env:LOCALAPPDATA 'Helmas/agent'
New-Item -ItemType Directory -Path $agentDirectory -Force | Out-Null
$agentDatabase = Join-Path $agentDirectory 'field-events-agent.db'

$backendSettings = @{
  'Backend:SqlConnectionString' = 'Server=tcp:localhost,14334;Database=FieldEventsNative;Integrated Security=True;Encrypt=True;TrustServerCertificate=False;Connect Timeout=5'
  'Backend:AllowedOrigins:0' = 'https://localhost:4200'
  'Database:ApplyMigrationsOnStartup' = 'true'
  'Authentication:Issuer' = 'https://localhost:5001/'
  'Authentication:SpaClientId' = 'field-events-client'
  'Authentication:SpaOrigin' = 'https://localhost:4200'
  'Demo:Enabled' = 'true'
  'Demo:DispatcherEmail' = 'dispatcher@field-events.localhost'
  'Demo:DispatcherPassword' = $dispatcherPassword
  'Demo:TechnicianEmail' = 'technician@field-events.localhost'
  'Demo:TechnicianPassword' = $technicianPassword
  'Demo:SecondTechnicianEmail' = 'second-technician@field-events.localhost'
  'Demo:SecondTechnicianPassword' = $secondTechnicianPassword
  'Demo:AgentClientId' = 'field-events-agent'
  'Demo:AgentClientSecret' = $agentClientSecret
  'Demo:SourceId' = 'demo-source'
  'Demo:SourceDisplayName' = 'Native Windows demo source'
  'Demo:SpaClientId' = 'field-events-client'
  'Demo:SpaRedirectUri' = 'https://localhost:4200/auth/callback'
  'Demo:SpaPostLogoutRedirectUri' = 'https://localhost:4200/'
}
$backendSettings | ConvertTo-Json | dotnet user-secrets set --project server/FieldEventManagement.Backend
if ($LASTEXITCODE -ne 0) { throw 'Backend user-secrets configuration failed.' }

$agentSettings = @{
  'Database:ApplyMigrationsOnStartup' = 'true'
  'ConnectionStrings:AgentDatabase' = "Data Source=$agentDatabase;Pooling=False;Default Timeout=5"
  'Delivery:BackendUrl' = 'https://localhost:5001'
  'Delivery:Transport' = 'Grpc'
  'MachineAuthentication:Issuer' = 'https://localhost:5001/'
  'MachineAuthentication:ClientId' = 'field-events-agent'
  'MachineAuthentication:ClientSecret' = $agentClientSecret
  'SourceAuthentication:Sources:0:SourceId' = 'demo-source'
  'SourceAuthentication:Sources:0:ApiKeySha256' = $sourceKeyHash
}
$agentSettings | ConvertTo-Json | dotnet user-secrets set --project server/FieldEventManagement.Agent
if ($LASTEXITCODE -ne 0) { throw 'Agent user-secrets configuration failed.' }
Remove-Variable backendSettings, agentSettings, dispatcherPassword, technicianPassword,
  secondTechnicianPassword, agentClientSecret, sourceApiKey, sourceKeyHash
```

Save the original source key in your password manager; Agent stores only its SHA-256 digest.
The raw source key is supplied to the source-event caller when needed. No `sa` login or SQL password
is needed with Windows authentication. Backend applies the checked-in migrations and creates the
dedicated database on first start, so this local development account needs database creation rights.
For an existing restricted SQL account, have an administrator provision/migrate the database first.

Environment variables override user secrets. In particular, inherited Compose/container Kestrel
paths, `Backend__SqlConnectionString`, authentication settings or Agent credentials can override this
configuration. Use clean terminals and remove conflicting overrides deliberately. These project
user-secret stores are shared with other native runs under your Windows account; they are not a
new isolated profile or a replacement for production deployment secrets.

## Start and verify

Keep the native SQL service running. Open three regular PowerShell terminals in the checkout.
The checked-in `https` launch profiles select Development and the ports below; Kestrel discovers
the trusted SDK development certificate automatically.

**Terminal 1 — Backend / Identity:**

```powershell
dotnet run --project server/FieldEventManagement.Backend --launch-profile https
```

Wait for startup, migrations and demo seeding to finish. Backend startup fails if SQL, schema,
certificate validation or required seed configuration is unavailable.

**Terminal 2 — Agent:**

```powershell
dotnet run --project server/FieldEventManagement.Agent --launch-profile https
```

**Terminal 3 — Angular:**

```powershell
cd client
npm exec -- ng serve --host localhost --port 4200 --ssl `
  --ssl-cert ../certs/windows/https.pem --ssl-key ../certs/windows/https.key
```

Open **https://localhost:4200** and sign in with one of the configured demo accounts. Use localhost
consistently for same-site cookies, CORS and OIDC redirects. Check readiness from another terminal:

```powershell
Invoke-RestMethod https://localhost:5001/health/ready
Invoke-RestMethod https://localhost:5002/health/ready
Invoke-RestMethod https://localhost:5002/health/dependencies
```

Agent readiness means durable intake is available; its separate dependency check verifies Backend
connectivity. To exercise report admission and subsequent forwarding, run this from repository root:

```powershell
$env:DEMO_SOURCE_API_KEY = Read-Host 'Original source API key' -MaskInput
New-Item -ItemType Directory -Path artifacts/native-windows -Force | Out-Null
$externalEventId = 'native-' + [Guid]::NewGuid().ToString('N')
$payloadPath = Join-Path 'artifacts/native-windows' ($externalEventId + '.json')
./scripts/Send-SourceEvent.ps1 -AgentUrl https://localhost:5002 `
  -ExternalEventId $externalEventId -PayloadPath $payloadPath
Remove-Item Env:DEMO_SOURCE_API_KEY
```

The source receipt confirms Agent admission. Confirm the new event appears for the dispatcher to
verify Backend persistence and delivery. Reuse both the external ID and the saved payload when
demonstrating duplicate submission; changing payload values tests a conflict instead.

## Service worker and Web Push

The development client above deliberately disables the service worker. To use its production
configuration locally, stop only Angular and run:

```powershell
cd client
npm exec -- ng serve --configuration production --host localhost --port 4200 --ssl `
  --ssl-cert ../certs/windows/https.pem --ssl-key ../certs/windows/https.key
```

Angular documents [production-configuration serving for local service-worker checks](https://angular.dev/ecosystem/service-workers/getting-started#service-worker-in-action-a-tour).
This still uses the CLI development server; it is not a Windows production hosting/service setup.
Configure Backend's existing `Push:Enabled`, `Push:Subject`, `Push:PublicKey` and `Push:PrivateKey`
through user secrets, using the persistent VAPID keys and procedure in the
[push guide](../APPLICATION_SETUP.md#browser-push-and-presence). Restart Backend after changing its settings.
Grant notification permission using the application's enable button. Internet access to the browser's
push provider and Windows/browser notification settings still apply. Closing every browser process
does not become a verified delivery scenario by selecting this installation mode.

## Stop, restart and troubleshoot

- Press **Ctrl+C** in Angular, Agent and Backend terminals. Restart them with the same commands;
  leave SQL running unless you intend to stop the dedicated SQL instance in Configuration Manager.
- Retain the SQL database, SQLite database/WAL files, user secrets, certificates, Data Protection
  keys and development identity certificates. Do not delete storage or regenerate keys to handle
  a startup failure. Container volumes and the native database/queue are separate stores; this
  procedure does not migrate data between them.
- If a port is occupied, identify its existing owner before starting another service. Changing the
  Angular port requires matching Backend CORS, Authentication SPA origin, and Demo redirect/logout
  URLs. Changing Backend's port also requires matching both Angular environments and Agent issuer/
  delivery settings; follow the [native configuration guide](../APPLICATION_SETUP.md#native-development).
- For SQL certificate failures, fix SQL certificate selection/trust/name/permissions. For HTTPS
  failures, check `dotnet dev-certs https --check --trust` and the exported PEM pair. Do not disable
  certificate validation or use `TrustServerCertificate=True` as a workaround.
- An Agent authentication failure after SQL recreation usually means missing seed records or a
  mismatch between the seeded Agent secret and `MachineAuthentication:ClientSecret`. Preserve
  existing credentials and inspect the reported startup error.
- API regeneration currently uses Docker via `compose.openapi.yaml`; the checked-in generated SDK
  is sufficient to build/run this native installation. MQTT/AMQP brokers are not required. Automated
  Windows service/IIS installation and unattended production deployment are outside this local run
  procedure.
