$ErrorActionPreference = "Stop"
. "$PSScriptRoot\dev-common.ps1"

Initialize-DevEnvironment
Set-RoadmapEnvironmentProfile -Profile Personal

Write-Host "Roadmap80Coach personal start" -ForegroundColor Cyan
Write-Host "Repository: $Script:RepoRoot"
Write-Host "Environment: $Script:RoadmapEnvironment"
Write-Host "Database: $Script:DatabaseName"
Write-Host "Personal data is never reset by this script." -ForegroundColor Yellow

Start-DockerCompose
Wait-PostgresRunning
Ensure-PostgresDatabase

if (Test-MatchingEnvironmentRunning) {
    Write-DevWarn "$Script:RoadmapEnvironment already appears to be running. Skipping migrations and duplicate app start."
    Write-DevUrls
    return
}

Assert-EnvironmentCanStart
Invoke-DatabaseMigrations
Save-EnvironmentState

Start-AppWindow -Name Api
Start-AppWindow -Name Web

Write-DevInfo "Waiting for API and Web health checks..."
$apiOk = Wait-HttpOk -Url "$Script:ApiLocalUrl/api/chat/messages" -TimeoutSeconds 60
$webOk = Wait-HttpOk -Url $Script:WebLocalUrl -TimeoutSeconds 60

if ($apiOk) {
    Write-DevOk "API health check passed."
}
else {
    Write-DevWarn "API health check did not pass within the timeout."
}

if ($webOk) {
    Write-DevOk "Web health check passed."
}
else {
    Write-DevWarn "Web health check did not pass within the timeout."
}

Write-DevUrls
