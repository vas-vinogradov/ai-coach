$ErrorActionPreference = "Stop"
. "$PSScriptRoot\dev-common.ps1"

Initialize-DevEnvironment

Write-Host "Roadmap80Coach environment status" -ForegroundColor Cyan
Write-Host ""

$saved = Get-SavedEnvironmentState
$apiInfo = Get-ApiEnvironmentInfo

Write-Host "Configured/Last Started" -ForegroundColor Green
if ($saved) {
    Write-Host "  Environment: $($saved.environment)"
    Write-Host "  Database:    $($saved.database)"
    Write-Host "  API URL:     $($saved.apiUrl)"
    Write-Host "  Web URL:     $($saved.webUrl)"
    Write-Host "  Updated:     $($saved.updatedAt)"
}
else {
    Write-Host "  No saved environment state found."
}

Write-Host ""
Write-Host "Running API" -ForegroundColor Green
if ($apiInfo) {
    Write-Host "  Environment: $($apiInfo.environment)"
    Write-Host "  Database:    $($apiInfo.database)"
}
else {
    Write-Host "  API environment endpoint unavailable."
}

Write-Host ""
Write-Host "Services" -ForegroundColor Green
Write-Host "  PostgreSQL:   $(Get-PostgresContainerStatus)"
Write-Host "  API running:  $(Test-PortListening -Port $Script:ApiPort)"
Write-Host "  Web running:  $(Test-PortListening -Port $Script:WebPort)"

Write-Host ""
Write-Host "Expected databases" -ForegroundColor Green
Write-Host "  Development: roadmap80_dev"
Write-Host "  Personal:    roadmap80_personal"
