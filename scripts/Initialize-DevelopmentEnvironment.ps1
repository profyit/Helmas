#Requires -Version 7.4
[CmdletBinding()]
param([switch]$Trust)
$ErrorActionPreference = 'Stop'
$workspaceRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$certificateDirectory = Join-Path $workspaceRoot 'certs'
New-Item -ItemType Directory -Force -Path $certificateDirectory | Out-Null
$authorityPath = Join-Path $certificateDirectory 'ca.crt'

function Write-DevelopmentLeaf([string]$Name, [string[]]$DnsNames,
    [System.Security.Cryptography.X509Certificates.X509Certificate2]$Issuer) {
    $key = [System.Security.Cryptography.RSA]::Create(2048)
    try {
        $request = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new(
            "CN=$($DnsNames[0])", $key, [System.Security.Cryptography.HashAlgorithmName]::SHA256,
            [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false, $false, 0, $true))
        $request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new(
            [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature -bor
            [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyEncipherment, $true))
        $usage = [System.Security.Cryptography.OidCollection]::new()
        $null = $usage.Add([System.Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.1'))
        $request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($usage, $false))
        $names = [System.Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
        foreach ($dnsName in $DnsNames) { $names.AddDnsName($dnsName) }
        $names.AddIpAddress([System.Net.IPAddress]::Loopback)
        $request.CertificateExtensions.Add($names.Build())
        $serial = [System.Security.Cryptography.RandomNumberGenerator]::GetBytes(16)
        $certificate = $request.Create($Issuer, [DateTimeOffset]::UtcNow.AddMinutes(-5), [DateTimeOffset]::UtcNow.AddDays(90), $serial)
        [System.IO.File]::WriteAllText((Join-Path $certificateDirectory "$Name.crt"), $certificate.ExportCertificatePem())
        [System.IO.File]::WriteAllText((Join-Path $certificateDirectory "$Name.key"), $key.ExportPkcs8PrivateKeyPem())
        $certificate.Dispose()
    }
    finally { $key.Dispose() }
}

if (-not (Test-Path -LiteralPath $authorityPath)) {
    if (Get-ChildItem -LiteralPath $certificateDirectory -File) { throw 'Certificate directory is partially initialized; inspect it before retrying.' }
    $authorityKey = [System.Security.Cryptography.RSA]::Create(3072)
    try {
        $request = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new(
            'CN=Field Event Management Development CA', $authorityKey,
            [System.Security.Cryptography.HashAlgorithmName]::SHA256, [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
        $request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($true, $false, 0, $true))
        $request.CertificateExtensions.Add([System.Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new(
            [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyCertSign -bor
            [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::CrlSign, $true))
        $authority = $request.CreateSelfSigned([DateTimeOffset]::UtcNow.AddMinutes(-10), [DateTimeOffset]::UtcNow.AddDays(365))
        try {
            [System.IO.File]::WriteAllText($authorityPath, $authority.ExportCertificatePem())
            Write-DevelopmentLeaf 'server' @('localhost','backend','agent','client','host.docker.internal') $authority
            Write-DevelopmentLeaf 'sql-server' @('sql-server','localhost','host.docker.internal') $authority
        }
        finally { $authority.Dispose() }
    }
    finally { $authorityKey.Dispose() }
}
foreach ($requiredFile in @('ca.crt','server.crt','server.key','sql-server.crt','sql-server.key')) {
    if (-not (Test-Path -LiteralPath (Join-Path $certificateDirectory $requiredFile))) { throw "Missing $requiredFile; existing certificates were not overwritten." }
}
if ($IsWindows) {
    $currentIdentity = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
    $null = & icacls.exe $certificateDirectory /inheritance:r /grant:r "${currentIdentity}:(OI)(CI)F" 'SYSTEM:(OI)(CI)F'
    if ($LASTEXITCODE -ne 0) { throw 'Could not restrict development-key directory access.' }
}
if ($Trust) {
    if (-not $IsWindows) { throw 'On this OS, import certs/ca.crt into your user/browser trust store using platform tools.' }
    Import-Certificate -FilePath $authorityPath -CertStoreLocation Cert:\CurrentUser\Root | Out-Null
}
$environmentPath = Join-Path $workspaceRoot '.env'
if (-not (Test-Path -LiteralPath $environmentPath)) {
    $password = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(24)) + 'aA1!'
    [System.IO.File]::WriteAllText($environmentPath, "SQL_SA_PASSWORD=$password`n")
}
Write-Output 'Development certificates and local environment are ready. Existing files were preserved.'
if (-not $Trust) { Write-Output 'User/browser trust was not changed. Use -Trust on Windows when browser HTTPS verification is required.' }
