[CmdletBinding()]
param([switch]$SkipCertificateTrust)
$ErrorActionPreference = 'Stop'
if (!(Test-Path (Join-Path $PSScriptRoot 'Backend/FieldEventManagement.Backend.exe'))) { throw 'Run Setup.ps1 from the extracted deployment ZIP.' }
$data = Join-Path $PSScriptRoot 'data'
if (Test-Path (Join-Path $data 'initialized')) { Write-Host 'Already initialized. Use Start.cmd.'; return }
if (Test-Path $data) { throw 'Partial setup exists in data. Preserve it and inspect the setup error before continuing.' }
if (!$SkipCertificateTrust) {
    $answer = Read-Host 'Trust a new localhost HTTPS certificate for this Windows user? [y/yes = trust, n/no = cancel; any case]'
    if ($answer.Trim() -notin @('y', 'yes')) { throw 'Setup cancelled.' }
}
function New-Secret {
    $bytes = New-Object byte[] 32
    $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $random.GetBytes($bytes) } finally { $random.Dispose() }
    return 'Aa1!' + [Convert]::ToBase64String($bytes)
}
$identity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
& icacls.exe $PSScriptRoot /inheritance:r /grant:r "${identity}:(OI)(CI)F" 'SYSTEM:(OI)(CI)F' | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Could not restrict deployment folder permissions.' }
New-Item $data -ItemType Directory | Out-Null
$certificatePassword = New-Secret
$securePassword = ConvertTo-SecureString $certificatePassword -AsPlainText -Force
$https = New-SelfSignedCertificate -Type SSLServerAuthentication -DnsName localhost -CertStoreLocation Cert:\CurrentUser\My `
    -KeyAlgorithm RSA -KeyLength 2048 -KeyExportPolicy Exportable -NotAfter (Get-Date).AddYears(1)
$issuer = New-SelfSignedCertificate -Subject 'CN=Helmas Standalone POC Identity' -CertStoreLocation Cert:\CurrentUser\My `
    -KeyAlgorithm RSA -KeyLength 2048 -KeyUsage DigitalSignature,KeyEncipherment -KeyExportPolicy Exportable -NotAfter (Get-Date).AddYears(1)
Export-PfxCertificate -Cert $https -FilePath (Join-Path $data 'https.pfx') -Password $securePassword | Out-Null
Export-PfxCertificate -Cert $issuer -FilePath (Join-Path $data 'identity.pfx') -Password $securePassword | Out-Null
Export-Certificate -Cert $https -FilePath (Join-Path $data 'https.cer') | Out-Null
if (!$SkipCertificateTrust) { Import-Certificate -FilePath (Join-Path $data 'https.cer') -CertStoreLocation Cert:\CurrentUser\Root | Out-Null }
$dispatcherPassword = New-Secret
$technicianPassword = New-Secret
$secondPassword = New-Secret
$machineSecret = New-Secret
$sourceKey = New-Secret
$hash = [System.Security.Cryptography.SHA256]::Create()
try { $digest = ([BitConverter]::ToString($hash.ComputeHash([Text.Encoding]::UTF8.GetBytes($sourceKey)))).Replace('-', '').ToLowerInvariant() } finally { $hash.Dispose() }
$backend = @{
    Urls = 'https://localhost:5501'
    Backend = @{ DatabaseProvider = 2; SqliteConnectionString = 'Data Source=../data/backend.db;Pooling=False;Default Timeout=30'; AllowedOrigins = @('https://localhost:5501') }
    Database = @{ ApplyMigrationsOnStartup = $true }
    Standalone = @{ ServeClient = $true; DataDirectory = '../data/keys' }
    Kestrel = @{ Certificates = @{ Default = @{ Path = '../data/https.pfx'; Password = $certificatePassword } } }
    Authentication = @{
        Issuer = 'https://localhost:5501/'; SpaOrigin = 'https://localhost:5501'; SpaClientId = 'field-events-client'
        SigningCertificatePath = '../data/identity.pfx'; SigningCertificatePassword = $certificatePassword
        EncryptionCertificatePath = '../data/identity.pfx'; EncryptionCertificatePassword = $certificatePassword
    }
    Demo = @{
        Enabled = $true; DispatcherEmail = 'dispatcher@poc.localhost'; DispatcherPassword = $dispatcherPassword
        TechnicianEmail = 'technician@poc.localhost'; TechnicianPassword = $technicianPassword
        SecondTechnicianEmail = 'second@poc.localhost'; SecondTechnicianPassword = $secondPassword
        AgentClientId = 'field-events-poc-agent'; AgentClientSecret = $machineSecret
        SourceId = 'poc-source'; SourceDisplayName = 'POC presentation'
        SpaClientId = 'field-events-client'; SpaRedirectUri = 'https://localhost:5501/auth/callback'; SpaPostLogoutRedirectUri = 'https://localhost:5501/'
    }
    Push = @{ Enabled = $false }
}
$agent = @{
    AgentDatabase = @{ Provider = 2 }
    Urls = 'https://localhost:5502'
    Database = @{ ApplyMigrationsOnStartup = $true }
    ConnectionStrings = @{ AgentDatabase = 'Data Source=../data/agent.db;Pooling=False;Default Timeout=30' }
    Kestrel = @{ Certificates = @{ Default = @{ Path = '../data/https.pfx'; Password = $certificatePassword } } }
    Delivery = @{ BackendUrl = 'https://localhost:5501'; Transport = 2; MaxConcurrency = 1 }
    MachineAuthentication = @{ Issuer = 'https://localhost:5501/'; ClientId = 'field-events-poc-agent'; ClientSecret = $machineSecret }
    SourceAuthentication = @{ Sources = @(@{ SourceId = 'poc-source'; ApiKeySha256 = $digest }) }
}
$backend | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $PSScriptRoot 'Backend/appsettings.Standalone.json') -Encoding UTF8
$agent | ConvertTo-Json -Depth 10 | Set-Content (Join-Path $PSScriptRoot 'Agent/appsettings.Standalone.json') -Encoding UTF8
@"
Local presentation accounts (keep this file private):
Dispatcher: dispatcher@poc.localhost
Password: $dispatcherPassword
Technician: technician@poc.localhost
Password: $technicianPassword
Second technician: second@poc.localhost
Password: $secondPassword
"@ | Set-Content (Join-Path $data 'ACCOUNTS.txt') -Encoding UTF8
$sourceKey | Set-Content (Join-Path $data 'source-key.txt') -Encoding UTF8
'Initialized. Keep this folder and its data for later runs.' | Set-Content (Join-Path $data 'initialized') -Encoding UTF8
Write-Host 'Setup complete. Accounts: data\ACCOUNTS.txt. Start.cmd creates/migrates both databases.'
