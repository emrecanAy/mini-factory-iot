# Publishes one telemetry message to the local broker, as a device would.
# Works in Windows PowerShell 5.1 and PowerShell 7. Needs only Docker.
#   .\scripts\publish-sample.ps1
#   .\scripts\publish-sample.ps1 -Temperature 96.5
#   .\scripts\publish-sample.ps1 -MessageId demo-001   # run twice: the second one is a duplicate
param(
    [double] $Temperature = 78.4,
    [string] $MessageId = [guid]::NewGuid().ToString(),
    [long] $TotalProduced = 1250,
    [bool] $IsRunning = $true
)

$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

$payload = [ordered]@{
    messageId          = $MessageId
    machineId          = 'CONVEYOR-001'
    timestampUtc       = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    temperatureCelsius = $Temperature
    isRunning          = $IsRunning
    totalProduced      = $TotalProduced
    source             = 'manual-test'
} | ConvertTo-Json -Compress

# Piping the JSON in (-s = read the message from stdin) avoids PowerShell's quoting rules for native commands.
$payload | docker compose -f infrastructure/docker-compose.yml exec -T mosquitto `
    mosquitto_pub -t factory/line-1/conveyor-001/telemetry -q 1 -s
if ($LASTEXITCODE -ne 0) { throw "mosquitto_pub failed with exit code $LASTEXITCODE" }
Write-Host "Published $MessageId ($Temperature °C)"
