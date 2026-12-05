[CmdletBinding()]
param([switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
$data = Join-Path $PSScriptRoot 'data'
if (!(Test-Path (Join-Path $data 'initialized'))) { & (Join-Path $PSScriptRoot 'Setup.ps1') }
if (!(Test-Path (Join-Path $data 'initialized'))) { throw 'Setup did not finish.' }
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
foreach ($port in @(5501,5502)) {
    $listener = Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue
    if ($listener) { throw "Port $port is already in use. Use Stop.cmd for this POC, or close its existing owner." }
}
$saved = @{}
$pattern = '^(ASPNETCORE_|DOTNET_ENVIRONMENT$|Backend__|AgentDatabase__|Standalone__|Kestrel__|Authentication__|Demo__|ConnectionStrings__|Delivery__|MachineAuthentication__|SourceAuthentication__)'
Get-ChildItem Env: | Where-Object { $_.Name -match $pattern } | ForEach-Object { $saved[$_.Name] = $_.Value; [Environment]::SetEnvironmentVariable($_.Name,$null,'Process') }
$env:ASPNETCORE_ENVIRONMENT = 'Standalone'
$env:DOTNET_ENVIRONMENT = 'Standalone'
function Wait-Ready([string]$Url, [System.Diagnostics.Process]$Process) {
    $deadline = (Get-Date).AddSeconds(90)
    while ((Get-Date) -lt $deadline) {
        $Process.Refresh()
        if ($Process.HasExited) { throw 'Application exited. See data\*.err.log and data\*.out.log.' }
        try { Invoke-RestMethod $Url -TimeoutSec 2 | Out-Null; return } catch { Start-Sleep -Milliseconds 500 }
    }
    throw "Startup timed out: $Url. See data logs."
}
try {
    foreach ($app in @('Backend','Agent')) {
        $directory = Join-Path $PSScriptRoot $app
        $process = Start-Process -FilePath (Join-Path $directory "FieldEventManagement.$app.exe") -WorkingDirectory $directory `
            -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $data "$app.out.log") -RedirectStandardError (Join-Path $data "$app.err.log")
        $process.Id | Set-Content (Join-Path $data "$app.pid")
        $port = if ($app -eq 'Backend') { 5501 } else { 5502 }
        Wait-Ready "https://localhost:$port/health/ready" $process
    }
    Write-Host 'Running: https://localhost:5501 . Accounts: data\ACCOUNTS.txt . Stop with Stop.cmd.'
    if (!$NoBrowser) { Start-Process 'https://localhost:5501' }
}
catch { & (Join-Path $PSScriptRoot 'Stop.ps1'); throw }
finally {
    Get-ChildItem Env: | Where-Object { $_.Name -match $pattern } | ForEach-Object { [Environment]::SetEnvironmentVariable($_.Name,$null,'Process') }
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key,$saved[$key],'Process') }
}
