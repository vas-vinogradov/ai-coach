$ErrorActionPreference = "Stop"
. "$PSScriptRoot\dev-common.ps1"

Initialize-DevEnvironment

$backupDir = Join-Path $Script:RepoRoot "backups\personal"

Write-Host "Roadmap80 personal backups" -ForegroundColor Cyan
Write-Host "Directory: $backupDir"
Write-Host ""

if (-not (Test-Path $backupDir)) {
    Write-Host "No backups directory found."
    return
}

$backups = Get-ChildItem -Path $backupDir -Filter "*.dump" -File |
    Sort-Object LastWriteTime -Descending |
    Select-Object Name,
        @{ Name = "SizeMB"; Expression = { "{0:N2}" -f ($_.Length / 1MB) } },
        LastWriteTime,
        FullName

if ($backups.Count -eq 0) {
    Write-Host "No personal backups found."
    return
}

$backups | Format-Table -AutoSize
