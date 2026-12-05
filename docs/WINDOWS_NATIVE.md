# Native Windows installation — without Docker or WSL

Run locally using the SQL Server already installed on this computer. Docker and WSL are unnecessary.
Use regular PowerShell from the repository root unless stated otherwise.

| Component          | Address / storage                                 |
| ------------------ | ------------------------------------------------- |
| Backend / Identity | `https://localhost:5001`                          |
| Agent              | `https://localhost:5003`                          |
| Angular            | `https://localhost:4200`                          |
| SQL database       | `FieldEventsNative` on your existing instance     |
| Agent queue        | `FieldEventsAgentNative` on the same SQL instance |

## 1. Check prerequisites

- PowerShell 7.4+, Git and a browser.
- [.NET SDK 10.0.404](../global.json), Node 24.21.0 and npm 11.
- Existing SQL Server 2022 Database Engine with TCP enabled and a trusted server certificate.
- A Windows or SQL login allowed to create/migrate `FieldEventsNative`, or a pre-provisioned database.

SQL connections require `Encrypt=True;TrustServerCertificate=False`.
Agent's SQL login also needs `VIEW SERVER PERFORMANCE STATE` for its server-volume capacity check.
Regular runs create a fresh SQL Agent queue; preserve/drain an existing SQLite queue before switching.

## 2. Select the existing SQL instance

List installed SQL services:

```powershell
Get-Service -Name 'MSSQLSERVER', 'MSSQL$*' -ErrorAction SilentlyContinue |
  Select-Object Name, DisplayName, Status
```

1. Choose the running instance: `MSSQLSERVER` is default; `MSSQL$SQLEXPRESS` is named.
2. Find its port in **SQL Server Configuration Manager → Protocols for your instance → TCP/IP →
   IP Addresses → IPAll**. Keep the existing port.
3. Enter the SQL hostname covered by its certificate and that port. Keep this terminal open for step 4.

```powershell
$sqlHost = Read-Host 'SQL hostname covered by its certificate (for example localhost or this computer DNS name)'
$sqlPortText = Read-Host 'Existing SQL TCP port'
$sqlPort = 0
if ([string]::IsNullOrWhiteSpace($sqlHost) -or
    ![int]::TryParse($sqlPortText, [ref]$sqlPort) -or $sqlPort -lt 1 -or $sqlPort -gt 65535) {
  throw 'Supply the existing SQL hostname and a valid TCP port.'
}
Test-NetConnection -ComputerName $sqlHost -Port $sqlPort
$nativeSqlConnection = [System.Data.Common.DbConnectionStringBuilder]::new()
$nativeSqlConnection['Server'] = "tcp:$sqlHost,$sqlPort"
$nativeSqlConnection['Database'] = 'FieldEventsNative'
$nativeSqlConnection['Integrated Security'] = $true
$nativeSqlConnection['Encrypt'] = $true
$nativeSqlConnection['TrustServerCertificate'] = $false
$nativeSqlConnection['Connect Timeout'] = 5
```

Confirm `TcpTestSucceeded: True`. Backend startup checks SQL authentication, TLS and schema.
For an existing Helmas installation, retain its database and credentials.

**SQL login alternative:** run this only when using SQL authentication instead of Windows authentication:

```powershell
$nativeSqlConnection.Remove('Integrated Security') | Out-Null
$nativeSqlConnection['User ID'] = Read-Host 'Existing application SQL login'
$nativeSqlConnection['Password'] = Read-Host 'SQL login password' -MaskInput
```

Keep the connection builder private and in this terminal until step 4 saves it.

<details>
<summary>Optional: SQL certificate setup when the existing certificate is untrusted</summary>

For a shared instance, ask its administrator to configure TLS. For your own local demo instance,
run this once in a separate **administrator PowerShell** at the repository root:

```powershell
$sqlDnsName = [System.Net.Dns]::GetHostEntry($env:COMPUTERNAME).HostName
$sqlCertificateHost = Read-Host 'SQL hostname chosen for the native connection'
$sqlCertificateNames = @($sqlDnsName, $sqlCertificateHost, 'localhost') | Select-Object -Unique
$sqlCertificate = New-SelfSignedCertificate `
  -Type SSLServerAuthentication `
  -Subject "CN=$sqlDnsName" `
  -DnsName $sqlCertificateNames `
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

1. In `certlm.msc` → **Personal → Certificates → Manage Private Keys**, grant **Read** to the
   actual SQL service account, such as `NT SERVICE\MSSQLSERVER`.
2. In SQL Server Configuration Manager, bind this certificate to your existing instance. Keep its
   port and encryption policy. Restart only that instance to apply the certificate.
3. Return to the regular terminal from step 2 and trust the public certificate:

```powershell
Import-Certificate -FilePath certs/windows/sql-server.cer `
  -CertStoreLocation Cert:\CurrentUser\Root | Out-Null
Test-NetConnection -ComputerName $sqlHost -Port $sqlPort
```

Keep this certificate and its explicit key provider on later runs. For CA-issued certificates,
trust the CA chain instead. See Microsoft's [SQL TLS setup](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/configure-sql-server-encryption)
and [certificate requirements](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/certificate-requirements?view=sql-server-ver16).

</details>

## 3. Restore packages and prepare HTTPS

Run in the regular terminal. Accept the SDK certificate trust dialog:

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

Keep the restricted `certs/windows` folder and PEM pair for later runs.

## 4. Save local settings once

Run in the same regular terminal as step 2. Use distinct strong passwords and save the source key
in your password manager before entering it. Existing installations should preserve their credentials.
Both projects already have user-secret stores; native runs do not load Compose's `.env`.

```powershell
$dispatcherPassword = Read-Host 'Dispatcher password' -MaskInput
$technicianPassword = Read-Host 'Technician password' -MaskInput
$secondTechnicianPassword = Read-Host 'Second technician password' -MaskInput
$agentClientSecret = Read-Host 'Agent client secret (long random value)' -MaskInput
$sourceApiKey = Read-Host 'Source API key (long random value)' -MaskInput
$sourceKeyHash = [Convert]::ToHexString(
  [System.Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($sourceApiKey))
).ToLowerInvariant()
$agentSqlConnection = [System.Data.Common.DbConnectionStringBuilder]::new()
$agentSqlConnection.set_ConnectionString($nativeSqlConnection.ConnectionString)
$agentSqlConnection['Database'] = 'FieldEventsAgentNative'

$backendSettings = @{
  'Backend:SqlConnectionString' = $nativeSqlConnection.ConnectionString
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
  'AgentDatabase:Provider' = '1'
  'ConnectionStrings:AgentDatabase' = $agentSqlConnection.ConnectionString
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
  secondTechnicianPassword, agentClientSecret, sourceApiKey, sourceKeyHash, nativeSqlConnection
```

Backend creates/migrates the dedicated database on first start. Agent stores only the source-key hash.
Environment variables override these settings; clear conflicting container settings from your terminals.

## 5. Start the application

Keep SQL running. Open three regular terminals at the repository root:

**Terminal 1 — Backend / Identity:**

```powershell
dotnet run --project server/FieldEventManagement.Backend --launch-profile https
```

Wait for migrations and demo seeding to finish.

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

## 6. Verify and sign in

Check health from another terminal:

```powershell
Invoke-RestMethod https://localhost:5001/health/ready
Invoke-RestMethod https://localhost:5003/health/ready
Invoke-RestMethod https://localhost:5003/health/dependencies
```

Open **https://localhost:4200** and sign in with a configured demo account. Keep `localhost` in all
browser URLs. Agent readiness checks intake; `/health/dependencies` checks Backend connectivity.

<details>
<summary>Optional: submit a test event</summary>

Run from the repository root:

```powershell
$env:DEMO_SOURCE_API_KEY = Read-Host 'Original source API key' -MaskInput
New-Item -ItemType Directory -Path artifacts/native-windows -Force | Out-Null
$externalEventId = 'native-' + [Guid]::NewGuid().ToString('N')
$payloadPath = Join-Path 'artifacts/native-windows' ($externalEventId + '.json')
./scripts/Send-SourceEvent.ps1 -AgentUrl https://localhost:5003 `
  -ExternalEventId $externalEventId -PayloadPath $payloadPath
Remove-Item Env:DEMO_SOURCE_API_KEY
```

Confirm the event appears for the dispatcher. For a duplicate test, reuse its external ID and saved
payload unchanged.

</details>

<details>
<summary>Optional: service worker and Web Push</summary>

Stop Angular, then serve its production configuration:

```powershell
cd client
npm exec -- ng serve --configuration production --host localhost --port 4200 --ssl `
  --ssl-cert ../certs/windows/https.pem --ssl-key ../certs/windows/https.key
```

Set Backend's `Push:Enabled`, `Push:Subject`, `Push:PublicKey` and `Push:PrivateKey` using the
[push guide](../APPLICATION_SETUP.md#browser-push-and-presence), then restart Backend and enable
notifications in the browser. Internet access to its push provider is required. Delivery with every
browser process closed remains unverified. This CLI server is for local checks, not production hosting.

</details>

## Stop, restart and troubleshoot

- **Stop/restart:** Ctrl+C in the three application terminals; reuse step 5. Leave SQL running.
- **Keep data:** preserve both SQL databases, any old SQLite/WAL files, credentials, certificates and identity/Data
  Protection keys. Container data is separate; this procedure does not migrate it.
- **SQL/TLS error:** check the selected certificate, hostname, expiry and service-key access. Keep
  `TrustServerCertificate=False`.
- **HTTPS error:** run `dotnet dev-certs https --check --trust`; check the PEM/key pair.
- **Agent authentication error:** match the seeded client ID/secret to `MachineAuthentication`.
- **Port conflict:** use the [native configuration guide](../APPLICATION_SETUP.md#native-development)
  to update matching origins, issuer, redirects and client URLs together.

## Standalone POC alternative

For a presentation without SQL Server, use the [standalone ZIP instructions](../scripts/windows-standalone/WINDOWS_START.md).
Build it with `powershell.exe -ExecutionPolicy RemoteSigned -File scripts/Build-Standalone.ps1`.
Extract the ZIP and run `Start.cmd`. Backend and Agent create separate SQLite databases in `data`.
This POC uses ports 5501/5502; the SQL Server setup above and Docker defaults stay unchanged.

## Runtime limits

- The native development setup above uses SQL Server.
- Identity is included. MQTT/AMQP and cache servers are unnecessary.
- The checked-in Angular SDK builds without Docker; regenerating it currently uses Docker.
- [.NET self-contained publishing](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview)
  can bundle the runtime. Node is needed to build Angular, not to serve its built files.
- The standalone ZIP bundles .NET and Angular, hosted by Backend. Windows service registration is not included.
