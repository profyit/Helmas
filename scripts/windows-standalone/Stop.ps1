$ErrorActionPreference = 'Stop'
foreach ($app in @('Agent','Backend')) {
    $file = Join-Path $PSScriptRoot "data/$app.pid"
    if (!(Test-Path $file)) { continue }
    $processId = [int](Get-Content $file -Raw)
    $process = Get-Process -Id $processId -ErrorAction SilentlyContinue
    $expected = Join-Path $PSScriptRoot "$app/FieldEventManagement.$app.exe"
    if ($process -and $process.Path -eq $expected) { Stop-Process -Id $processId; $process.WaitForExit() }
    Remove-Item -LiteralPath $file
}
Write-Host 'POC processes stopped. Databases and credentials are retained.'
