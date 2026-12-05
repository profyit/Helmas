$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$key = (Get-Content (Join-Path $PSScriptRoot 'data/source-key.txt') -Raw).Trim()
$event = @{ schemaVersion=1; externalEventId=[Guid]::NewGuid().ToString('N'); type='presentation'; title='POC field event'; description='Submitted through the durable Agent'; priority=3; occurredAtUtc=[DateTimeOffset]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ss.fffZ') }
Invoke-RestMethod 'https://localhost:5502/api/v1/source/events' -Method Post -Headers @{'X-Api-Key'=$key} -ContentType 'application/json' -Body ($event | ConvertTo-Json)
Write-Host 'Accepted by Agent. Check the dispatcher event list for delivery.'
