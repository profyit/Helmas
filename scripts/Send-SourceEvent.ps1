[CmdletBinding()]
param(
  [Parameter(Mandatory)][Uri]$AgentUrl,
  [Parameter(Mandatory)][string]$ExternalEventId,
  [Parameter(Mandatory)][string]$PayloadPath
)
$ErrorActionPreference = 'Stop'
if ($AgentUrl.Scheme -ne 'https') { throw 'AgentUrl must use HTTPS.' }
if ([string]::IsNullOrWhiteSpace($env:DEMO_SOURCE_API_KEY)) { throw 'Set DEMO_SOURCE_API_KEY in the caller environment.' }
if (Test-Path -LiteralPath $PayloadPath) {
  $json = Get-Content -LiteralPath $PayloadPath -Raw
  if (($json | ConvertFrom-Json).externalEventId -cne $ExternalEventId) { throw 'The fixture belongs to another external identity.' }
} else {
  $json = @{
    schemaVersion = 1
    externalEventId = $ExternalEventId
    type = 'simulation'
    title = 'Simulated field event ' + [Guid]::NewGuid().ToString('N')
    description = 'Source simulator verification fixture'
    priority = 2
    occurredAtUtc = [DateTimeOffset]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ss.fffZ')
  } | ConvertTo-Json
  New-Item -ItemType File -Path $PayloadPath -Value $json -ErrorAction Stop | Out-Null
}
# Reuse the saved payload verbatim: retries must preserve title/time as well as ID.
Invoke-RestMethod -Uri ([Uri]::new($AgentUrl, '/api/v1/source/events')) -Method Post `
  -Headers @{ 'X-Api-Key' = $env:DEMO_SOURCE_API_KEY } -ContentType application/json -Body $json
