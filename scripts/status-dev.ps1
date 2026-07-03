$ErrorActionPreference = "Stop"
. "$PSScriptRoot\dev-common.ps1"

Initialize-DevEnvironment

Write-Host "Roadmap80Coach local development status" -ForegroundColor Cyan
Write-Host ""

$dockerStatus = if (Test-CommandAvailable "docker") {
    docker info *> $null
    if ($LASTEXITCODE -eq 0) { "running" } else { "daemon unavailable" }
}
else {
    "docker CLI not found"
}

$postgresStatus = Get-PostgresContainerStatus
$apiListening = Test-PortListening -Port $Script:ApiPort
$webListening = Test-PortListening -Port $Script:WebPort
$tailscaleIp = Get-TailscaleIPv4

Write-Host "Services" -ForegroundColor Green
Write-Host "  Docker:       $dockerStatus"
Write-Host "  PostgreSQL:   $postgresStatus"
Write-Host "  API running:  $apiListening"
Write-Host "  Web running:  $webListening"
Write-Host ""

Write-Host "Listening Ports" -ForegroundColor Green
$listeners = @(Get-PortListeners -Port $Script:ApiPort) + @(Get-PortListeners -Port $Script:WebPort)
if ($listeners.Count -eq 0) {
    Write-Host "  No listeners found on $Script:ApiPort or $Script:WebPort."
}
else {
    $listeners | Format-Table -AutoSize | Out-String | Write-Host
}

Write-Host "Tailscale" -ForegroundColor Green
if ($tailscaleIp) {
    Write-Host "  IPv4: $tailscaleIp"
}
else {
    Write-Host "  IPv4: unavailable"
}

Write-Host ""
Write-Host "Open from local PC" -ForegroundColor Green
Write-Host "  API: $Script:ApiLocalUrl"
Write-Host "  Web: $Script:WebLocalUrl"

Write-Host ""
Write-Host "Open from another Tailscale device" -ForegroundColor Green
if ($tailscaleIp) {
    Write-Host "  API: http://$tailscaleIp`:$Script:ApiPort"
    Write-Host "  Web: http://$tailscaleIp`:$Script:WebPort"
}
else {
    Write-Host "  Tailscale IP unavailable. Start or sign in to Tailscale."
}
