$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$uiDir = Join-Path $repoRoot "tests\ui"
$webUrl = if ($env:ROADMAP80_WEB_URL) { $env:ROADMAP80_WEB_URL } else { "http://localhost:5001" }
$apiUrl = if ($env:ROADMAP80_API_URL) { $env:ROADMAP80_API_URL } else { "http://localhost:5000" }

function Write-UiInfo {
    param([string]$Message)
    Write-Host "[ui-test] $Message" -ForegroundColor Cyan
}

function Wait-HttpOk {
    param(
        [string]$Url,
        [int]$TimeoutSeconds = 20
    )

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        try {
            $response = Invoke-WebRequest -UseBasicParsing -Uri $Url -TimeoutSec 4
            if ($response.StatusCode -ge 200 -and $response.StatusCode -lt 500) {
                return $true
            }
        }
        catch {
            Start-Sleep -Seconds 1
        }
    } while ((Get-Date) -lt $deadline)

    return $false
}

if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
    throw "Node.js is required to run Playwright UI tests."
}

if (-not (Get-Command npm -ErrorAction SilentlyContinue)) {
    throw "npm is required to run Playwright UI tests."
}

if (-not (Wait-HttpOk -Url $webUrl)) {
    throw "Web app is not reachable at $webUrl. Start the dev stack first with .\scripts\start-dev.ps1."
}

if (-not (Wait-HttpOk -Url "$apiUrl/api/entries/recent?limit=1")) {
    throw "API is not reachable at $apiUrl. Start the dev stack first with .\scripts\start-dev.ps1."
}

try {
    $environmentInfo = Invoke-RestMethod -Uri "$apiUrl/api/environment" -TimeoutSec 4
}
catch {
    throw "Could not read API environment from $apiUrl/api/environment."
}

if ($environmentInfo.environment -ne "Development" -or $environmentInfo.database -ne "roadmap80_dev") {
    throw "Playwright smoke tests must run only against Development / roadmap80_dev. Current API reports '$($environmentInfo.environment)' / '$($environmentInfo.database)'."
}

Push-Location $uiDir
try {
    if (-not (Test-Path (Join-Path $uiDir "node_modules"))) {
        Write-UiInfo "Installing Playwright test dependencies..."
        npm install
    }

    Write-UiInfo "Ensuring Chromium browser is installed..."
    npx playwright install chromium

    Write-UiInfo "Running Playwright smoke tests against $webUrl and $apiUrl..."
    $env:ROADMAP80_WEB_URL = $webUrl
    $env:ROADMAP80_API_URL = $apiUrl
    npx playwright test
}
finally {
    Pop-Location
}
