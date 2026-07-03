$ErrorActionPreference = "Stop"
. "$PSScriptRoot\dev-common.ps1"

Initialize-DevEnvironment
Set-RoadmapEnvironmentProfile -Profile Personal

$backupDir = Join-Path $Script:RepoRoot "backups\personal"
if (-not (Test-Path $backupDir)) {
    New-Item -ItemType Directory -Path $backupDir | Out-Null
}

Start-DockerCompose
Wait-PostgresRunning

$databaseExists = docker exec roadmap80coach-postgres psql -U coach -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname = '$Script:DatabaseName';" 2>$null
if ($LASTEXITCODE -ne 0 -or "$databaseExists".Trim() -ne "1") {
    throw "Personal database '$Script:DatabaseName' does not exist. Start Personal first with .\scripts\start-personal.ps1."
}

$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$fileName = "roadmap80_personal_$timestamp.dump"
$containerPath = "/tmp/$fileName"
$backupPath = Join-Path $backupDir $fileName

Write-Host "Backing up personal database without stopping the app..." -ForegroundColor Cyan
Write-Host "Database: $Script:DatabaseName"
Write-Host "Output:   $backupPath"

try {
    docker exec roadmap80coach-postgres pg_dump -U coach -d $Script:DatabaseName -Fc -f $containerPath
    if ($LASTEXITCODE -ne 0) {
        throw "pg_dump failed."
    }

    docker cp "roadmap80coach-postgres:$containerPath" $backupPath
    if ($LASTEXITCODE -ne 0) {
        throw "Could not copy backup from PostgreSQL container."
    }
}
finally {
    docker exec roadmap80coach-postgres rm -f $containerPath *> $null
}

$backup = Get-Item $backupPath
Write-Host "Backup complete." -ForegroundColor Green
Write-Host "File: $($backup.FullName)"
Write-Host ("Size: {0:N2} MB" -f ($backup.Length / 1MB))
