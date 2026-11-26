#Requires -Version 7.4
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$workspaceRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$probeDirectory = Join-Path $workspaceRoot "artifacts/lint-probes/$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $probeDirectory -Force | Out-Null
[System.IO.File]::WriteAllText((Join-Path $probeDirectory 'LintProbe.csproj'), '<Project Sdk="Microsoft.NET.Sdk" />')
$probeSource = @'
namespace FieldEventManagement.LintProbe;

public static class CancellationProbe
{
    public static Task WaitAsync(CancellationToken cancellationToken)
    {
        return Task.Delay(1);
    }
}
'@
[System.IO.File]::WriteAllText((Join-Path $probeDirectory 'CancellationProbe.cs'), $probeSource)
$probeOutput = & dotnet build (Join-Path $probeDirectory 'LintProbe.csproj') --nologo 2>&1 | Out-String
if ($LASTEXITCODE -eq 0 -or $probeOutput -notmatch 'error CA2016') {
    throw "Roslyn must reject unforwarded cancellation as error CA2016. Output: $probeOutput"
}
Write-Output 'PASS Roslyn rejects unforwarded cancellation tokens as a build error.'
exit 0
