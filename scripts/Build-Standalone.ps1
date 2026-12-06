[CmdletBinding()]
param(
    [string]$OutputDirectory = 'artifacts/standalone',
    [string]$LatestDirectory = 'releases/windows'
)
$ErrorActionPreference = 'Stop'
$repository = Split-Path $PSScriptRoot -Parent
Push-Location $repository
try {
    $output = [IO.Path]::GetFullPath($OutputDirectory)
    $output = Join-Path $output ('Helmas-POC-' + (Get-Date -Format 'yyyy-MM-dd'))
    $sourceFiles = @((git -c core.quotepath=false ls-files --cached --others --exclude-standard) | Sort-Object -Unique)
    if ($LASTEXITCODE -ne 0) { throw 'Could not enumerate repository source files.' }
    $package = Join-Path $output ('Helmas-POC-win-x64-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    if (Test-Path $package) { throw 'Output already exists; choose another output directory.' }
    New-Item $package -ItemType Directory -Force | Out-Null
    foreach ($app in @('Backend','Agent')) {
        $restoreLock = $package + ".$app.packages.lock.json"
        Copy-Item "server/FieldEventManagement.$app/packages.lock.json" $restoreLock
        dotnet publish "server/FieldEventManagement.$app" -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false "-p:NuGetLockFilePath=$restoreLock" -o (Join-Path $package $app)
        if ($LASTEXITCODE -ne 0) { throw "$app publish failed." }
        foreach ($file in Get-ChildItem (Join-Path $package $app) -Filter 'appsettings.*.json' -File) {
            if (!$file.FullName.StartsWith($package + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Unexpected publish path.' }
            Remove-Item -LiteralPath $file.FullName
        }
    }
    Push-Location client
    try { npm run build -- --configuration production,standalone; if ($LASTEXITCODE -ne 0) { throw 'Standalone client build failed.' } }
    finally { Pop-Location }
    $webroot = Join-Path $package 'Backend/wwwroot'
    New-Item $webroot -ItemType Directory -Force | Out-Null
    Get-ChildItem 'client/dist/field-event-management-client/browser' | Copy-Item -Destination $webroot -Recurse
    Get-ChildItem 'scripts/windows-standalone' -File | Copy-Item -Destination $package
    Copy-Item scripts/Send-SourceEvent.ps1 (Join-Path $package 'Send-SourceEvent.ps1')
    $migrations = Join-Path $package 'migrations'
    New-Item $migrations -ItemType Directory | Out-Null
    $previous = $env:Backend__SqliteConnectionString
    $previousAgent = $env:ConnectionStrings__AgentDatabase
    try {
        $env:Backend__SqliteConnectionString = 'Data Source=' + (Join-Path $package 'data/backend.db') + ';Pooling=False;Default Timeout=30'
        $env:ConnectionStrings__AgentDatabase = 'Data Source=' + (Join-Path $package 'data/agent.db') + ';Pooling=False;Default Timeout=30'
        dotnet ef migrations script --configuration Release --no-build --context SqliteAppDbContext --project server/FieldEventManagement.Backend --output (Join-Path $migrations 'Backend.sql')
        if ($LASTEXITCODE -ne 0) { throw 'Backend migration export failed.' }
        dotnet ef migrations script --configuration Release --no-build --context AgentDbContext --project server/FieldEventManagement.Agent --output (Join-Path $migrations 'Agent.sql')
        if ($LASTEXITCODE -ne 0) { throw 'Agent migration export failed.' }
    }
    finally { $env:Backend__SqliteConnectionString = $previous; $env:ConnectionStrings__AgentDatabase = $previousAgent }
    $source = Join-Path $package 'Source'
    New-Item $source -ItemType Directory | Out-Null
    foreach ($relative in $sourceFiles) {
        if ($relative -match '(^|/)(\.git|artifacts|node_modules|bin|obj|dist|TestResults|certs|certificates|secrets|\.secrets)(/|$)' -or
            $relative -match '(^|/)\.env($|\.(?!.*example$))|appsettings\..*Local\.json$|\.(pfx|p12|key|pem|db|sqlite|sqlite3|zip)$|^releases/windows/SHA256SUMS\.txt$') { continue }
        $original = Join-Path $repository $relative
        if (!(Test-Path -LiteralPath $original -PathType Leaf)) { continue }
        if ((Get-Item -LiteralPath $original).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Source links are unsupported: $relative" }
        $target = Join-Path $source $relative
        New-Item (Split-Path $target -Parent) -ItemType Directory -Force | Out-Null
        Copy-Item -LiteralPath $original -Destination $target
    }
    if (Test-Path (Join-Path $package 'data')) { throw 'Distribution must not contain initialized data.' }
    if (Get-ChildItem $package -Recurse -File | Where-Object { $_.Extension -in @('.pfx','.key','.db','.sqlite') -or $_.Name -eq '.env' }) { throw 'Private/runtime files found in distribution.' }
    $files = @(Get-ChildItem $package -Recurse -File)
    $files | ForEach-Object {
        [pscustomobject]@{ Path = $_.FullName.Substring($package.Length + 1); SHA256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
    } | Export-Csv (Join-Path $package 'SHA256SUMS.csv') -NoTypeInformation
    $zip = $package + '.zip'
    Compress-Archive -LiteralPath $package -DestinationPath $zip -CompressionLevel Optimal
    $hash = Get-FileHash -LiteralPath $zip -Algorithm SHA256
    $hash | Format-List
    $latest = [IO.Path]::GetFullPath($LatestDirectory)
    New-Item $latest -ItemType Directory -Force | Out-Null
    $latestZip = Join-Path $latest 'Helmas-POC-win-x64-latest.zip'
    Copy-Item -LiteralPath $zip -Destination $latestZip -Force
    if ((Get-FileHash -LiteralPath $latestZip -Algorithm SHA256).Hash -ne $hash.Hash) { throw 'Latest ZIP copy checksum mismatch.' }
    ($hash.Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($latestZip)) |
        Set-Content (Join-Path $latest 'SHA256SUMS.txt') -Encoding ASCII
    Write-Host "Deployment ZIP: $zip"
    Write-Host "Latest distribution copy: $latestZip"
}
finally { Pop-Location }
