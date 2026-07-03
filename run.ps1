param(
    [switch]$SkipDocker,
    [switch]$SkipMigrate,
    [switch]$RunTests,
    [int]$ApiPort = 5000
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $repoRoot

Write-Host "Roadmap80 Coach launcher" -ForegroundColor Cyan
Write-Host "Repository: $repoRoot"

# Ensure expected tool paths are available in this shell session.
$dockerBin = "C:\Program Files\Docker\Docker\resources\bin"
$dotnetRoot = Join-Path $env:USERPROFILE ".dotnet"
$dotnetTools = Join-Path $env:USERPROFILE ".dotnet\tools"

if (Test-Path $dockerBin) {
    $env:PATH = "$dockerBin;$env:PATH"
}
if (Test-Path $dotnetRoot) {
    $env:PATH = "$dotnetRoot;$env:PATH"
}
if (Test-Path $dotnetTools) {
    $env:PATH = "$dotnetTools;$env:PATH"
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "dotnet CLI not found in PATH. Install .NET 9 SDK and retry."
}

if (-not $SkipDocker) {
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        throw "docker CLI not found in PATH. Install Docker Desktop or use -SkipDocker."
    }

    Write-Host "Starting PostgreSQL via docker compose..." -ForegroundColor Yellow
    docker compose up -d
}

if (-not $SkipMigrate) {
    Write-Host "Applying EF Core migrations..." -ForegroundColor Yellow
    dotnet ef database update --project src/Roadmap80Coach.Infrastructure --startup-project src/Roadmap80Coach.Api
}

if ($RunTests) {
    Write-Host "Running tests..." -ForegroundColor Yellow
    dotnet test
}

$tailscaleIp = $null
if (Get-Command tailscale -ErrorAction SilentlyContinue) {
    $tailscaleIp = & tailscale ip -4 2>$null | Select-Object -First 1
    if ($null -ne $tailscaleIp) {
        $tailscaleIp = $tailscaleIp.Trim()
    }
}

if ([string]::IsNullOrWhiteSpace($tailscaleIp)) {
    throw "Tailscale IPv4 address not found. Start Tailscale and retry."
}

$apiUrl = "http://$tailscaleIp`:$ApiPort"

Write-Host "Starting API on $apiUrl" -ForegroundColor Green
Write-Host "Open this URL from your iPhone while connected to Tailscale." -ForegroundColor Green
Write-Host "Press Ctrl+C to stop." -ForegroundColor Green

dotnet run --project src/Roadmap80Coach.Api --urls $apiUrl
