param(
    [Parameter(Mandatory = $true)]
    [string]$Backup,

    [Parameter(Mandatory = $true)]
    [string]$ConfirmText
)

$ErrorActionPreference = "Stop"
. "$PSScriptRoot\dev-common.ps1"

Initialize-DevEnvironment
Set-RoadmapEnvironmentProfile -Profile Personal

$RequiredConfirmation = "restore personal database"
if ($ConfirmText -ne $RequiredConfirmation) {
    throw "Refusing to restore. ConfirmText must be exactly '$RequiredConfirmation'."
}

$backupDir = Join-Path $Script:RepoRoot "backups\personal"
$backupPath = if ([System.IO.Path]::IsPathRooted($Backup)) {
    $Backup
}
else {
    Join-Path $backupDir $Backup
}

if (-not (Test-Path $backupPath)) {
    throw "Backup not found: $backupPath"
}

$resolvedBackup = (Resolve-Path $backupPath).Path
$resolvedBackupDir = if (Test-Path $backupDir) { (Resolve-Path $backupDir).Path } else { $backupDir }
if (-not $resolvedBackup.StartsWith($resolvedBackupDir, [StringComparison]::OrdinalIgnoreCase)) {
    throw "For safety, restore only accepts backups from $resolvedBackupDir."
}

Write-Host "WARNING: current personal data will be replaced." -ForegroundColor Yellow
Write-Host "Database: $Script:DatabaseName"
Write-Host "Backup:   $resolvedBackup"

Start-DockerCompose
Wait-PostgresRunning

$apiInfo = Get-ApiEnvironmentInfo
if ($apiInfo -and $apiInfo.environment -eq "Personal") {
    Write-DevWarn "Personal app is running. Stopping API/Web before restore to avoid active database connections."
    Stop-AppWindow -Name Web
    Stop-AppWindow -Name Api
}

$fileName = Split-Path -Leaf $resolvedBackup
$containerPath = "/tmp/$fileName"

try {
    docker cp $resolvedBackup "roadmap80coach-postgres:$containerPath"
    if ($LASTEXITCODE -ne 0) {
        throw "Could not copy backup into PostgreSQL container."
    }

    Write-DevInfo "Replacing '$Script:DatabaseName' from selected backup..."
    docker exec roadmap80coach-postgres psql -U coach -d postgres -v ON_ERROR_STOP=1 -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$Script:DatabaseName' AND pid <> pg_backend_pid();" *> $null
    if ($LASTEXITCODE -ne 0) {
        throw "Could not terminate active personal database connections."
    }

    docker exec roadmap80coach-postgres dropdb -U coach --if-exists $Script:DatabaseName
    if ($LASTEXITCODE -ne 0) {
        throw "Could not drop existing personal database."
    }

    docker exec roadmap80coach-postgres createdb -U coach -O coach $Script:DatabaseName
    if ($LASTEXITCODE -ne 0) {
        throw "Could not create personal database."
    }

    docker exec roadmap80coach-postgres pg_restore -U coach -d $Script:DatabaseName --no-owner --role=coach $containerPath
    if ($LASTEXITCODE -ne 0) {
        throw "pg_restore failed."
    }
}
finally {
    docker exec roadmap80coach-postgres rm -f $containerPath *> $null
}

Write-Host "Personal database restore complete." -ForegroundColor Green
Write-Host "Start Personal again with: .\scripts\start-personal.ps1"
