param(
    [switch]$StopDocker
)

$ErrorActionPreference = "Stop"
. "$PSScriptRoot\dev-common.ps1"

Initialize-DevEnvironment

Write-Host "Roadmap80Coach local development stop" -ForegroundColor Cyan

Stop-AppWindow -Name Web
Stop-AppWindow -Name Api

if ($StopDocker) {
    Write-DevInfo "Stopping docker compose services..."
    docker compose down
}
else {
    Write-DevInfo "Leaving PostgreSQL running. Use -StopDocker to stop docker compose."
}

Write-DevOk "Stop complete."
