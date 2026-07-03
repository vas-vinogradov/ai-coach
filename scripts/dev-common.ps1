$ErrorActionPreference = "Stop"

$Script:RepoRoot = Split-Path -Parent $PSScriptRoot
$Script:ApiPort = 5000
$Script:WebPort = 5001
$Script:ApiLocalUrl = "http://localhost:$Script:ApiPort"
$Script:WebLocalUrl = "http://localhost:$Script:WebPort"
$Script:ApiBindUrl = "http://0.0.0.0:$Script:ApiPort"
$Script:WebBindUrl = "http://0.0.0.0:$Script:WebPort"
$Script:StateDir = Join-Path $Script:RepoRoot ".dev"
$Script:ApiPidFile = Join-Path $Script:StateDir "api.pid"
$Script:WebPidFile = Join-Path $Script:StateDir "web.pid"
$Script:EnvStateFile = Join-Path $Script:StateDir "environment.json"
$Script:RoadmapEnvironment = "Development"
$Script:DatabaseName = "roadmap80_dev"
$Script:ConnectionString = "Host=localhost;Port=5432;Database=$Script:DatabaseName;Username=coach;Password=coach"

function Initialize-DevEnvironment {
    Set-Location $Script:RepoRoot
    if (-not (Test-Path $Script:StateDir)) {
        New-Item -ItemType Directory -Path $Script:StateDir | Out-Null
    }

    $dockerBin = "C:\Program Files\Docker\Docker\resources\bin"
    $dotnetRoot = Join-Path $env:USERPROFILE ".dotnet"
    $dotnetTools = Join-Path $env:USERPROFILE ".dotnet\tools"

    foreach ($path in @($dockerBin, $dotnetRoot, $dotnetTools)) {
        if ((Test-Path $path) -and -not (($env:PATH -split ';') -contains $path)) {
            $env:PATH = "$path;$env:PATH"
        }
    }
}

function Write-DevInfo {
    param([string]$Message)
    Write-Host "[dev] $Message" -ForegroundColor Cyan
}

function Write-DevWarn {
    param([string]$Message)
    Write-Host "[dev] $Message" -ForegroundColor Yellow
}

function Write-DevOk {
    param([string]$Message)
    Write-Host "[dev] $Message" -ForegroundColor Green
}

function Set-RoadmapEnvironmentProfile {
    param(
        [ValidateSet("Development", "Personal")]
        [string]$Profile
    )

    $Script:RoadmapEnvironment = $Profile
    $Script:DatabaseName = if ($Profile -eq "Personal") { "roadmap80_personal" } else { "roadmap80_dev" }
    $Script:ConnectionString = "Host=localhost;Port=5432;Database=$Script:DatabaseName;Username=coach;Password=coach"
}

function Test-CommandAvailable {
    param([string]$Command)
    return $null -ne (Get-Command $Command -ErrorAction SilentlyContinue)
}

function Get-TailscaleIPv4 {
    if (-not (Test-CommandAvailable "tailscale")) {
        return $null
    }

    $ip = & tailscale ip -4 2>$null | Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($ip)) {
        return $null
    }

    return $ip.Trim()
}

function Get-ProcessFromPidFile {
    param([string]$PidFile)

    if (-not (Test-Path $PidFile)) {
        return $null
    }

    $processIdText = Get-Content $PidFile -ErrorAction SilentlyContinue | Select-Object -First 1
    [int]$processId = 0
    if (-not [int]::TryParse($processIdText, [ref]$processId)) {
        return $null
    }

    return Get-Process -Id $processId -ErrorAction SilentlyContinue
}

function Get-PortListeners {
    param([int]$Port)

    Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue |
        Sort-Object OwningProcess -Unique |
        ForEach-Object {
            $process = Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue
            [pscustomobject]@{
                Port = $Port
                Address = $_.LocalAddress
                ProcessId = $_.OwningProcess
                ProcessName = if ($process) { $process.ProcessName } else { "unknown" }
            }
        }
}

function Test-PortListening {
    param([int]$Port)
    return $null -ne (Get-PortListeners -Port $Port | Select-Object -First 1)
}

function Wait-HttpOk {
    param(
        [string]$Url,
        [int]$TimeoutSeconds = 45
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
            Start-Sleep -Seconds 2
        }
    } while ((Get-Date) -lt $deadline)

    return $false
}

function Start-DockerCompose {
    if (-not (Test-CommandAvailable "docker")) {
        throw "docker CLI not found. Start Docker Desktop or install Docker Desktop."
    }

    docker info *> $null
    if ($LASTEXITCODE -ne 0) {
        throw "Docker daemon is not available. Start Docker Desktop and retry."
    }

    Write-DevInfo "Starting PostgreSQL with docker compose if needed..."
    docker compose up -d postgres
}

function Get-PostgresContainerStatus {
    if (-not (Test-CommandAvailable "docker")) {
        return "docker CLI not found"
    }

    docker info *> $null
    if ($LASTEXITCODE -ne 0) {
        return "docker daemon unavailable"
    }

    $status = docker inspect -f "{{.State.Status}}" roadmap80coach-postgres 2>$null
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($status)) {
        return "not found"
    }

    return $status.Trim()
}

function Wait-PostgresRunning {
    $deadline = (Get-Date).AddSeconds(45)
    do {
        $status = Get-PostgresContainerStatus
        if ($status -eq "running") {
            Write-DevOk "PostgreSQL container is running."
            return
        }

        Start-Sleep -Seconds 2
    } while ((Get-Date) -lt $deadline)

    throw "PostgreSQL container did not reach running state. Current status: $(Get-PostgresContainerStatus)"
}

function Ensure-PostgresDatabase {
    param([string]$DatabaseName = $Script:DatabaseName)

    if (-not (Test-CommandAvailable "docker")) {
        throw "docker CLI not found. Cannot ensure PostgreSQL database."
    }

    $exists = docker exec roadmap80coach-postgres psql -U coach -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname = '$DatabaseName';" 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw "Could not inspect PostgreSQL databases."
    }

    if ("$exists".Trim() -eq "1") {
        Write-DevOk "PostgreSQL database '$DatabaseName' exists."
        return
    }

    Write-DevInfo "Creating PostgreSQL database '$DatabaseName'..."
    docker exec roadmap80coach-postgres createdb -U coach $DatabaseName
    if ($LASTEXITCODE -ne 0) {
        throw "Could not create PostgreSQL database '$DatabaseName'."
    }
}

function Invoke-DatabaseMigrations {
    Write-DevInfo "Applying EF migrations to '$Script:DatabaseName'..."
    $previousConnection = $env:ConnectionStrings__CoachDb
    $previousRollForward = $env:DOTNET_ROLL_FORWARD
    try {
        $env:ConnectionStrings__CoachDb = $Script:ConnectionString
        $env:DOTNET_ROLL_FORWARD = "Major"
        dotnet ef database update --project src\Roadmap80Coach.Infrastructure --startup-project src\Roadmap80Coach.Api *> $null
        if ($LASTEXITCODE -ne 0) {
            throw "EF migrations failed for '$Script:DatabaseName'."
        }
    }
    finally {
        if ($null -eq $previousConnection) {
            Remove-Item Env:\ConnectionStrings__CoachDb -ErrorAction SilentlyContinue
        }
        else {
            $env:ConnectionStrings__CoachDb = $previousConnection
        }

        if ($null -eq $previousRollForward) {
            Remove-Item Env:\DOTNET_ROLL_FORWARD -ErrorAction SilentlyContinue
        }
        else {
            $env:DOTNET_ROLL_FORWARD = $previousRollForward
        }
    }

    Write-DevOk "Migrations are current for '$Script:DatabaseName'."
}

function Save-EnvironmentState {
    $state = [pscustomobject]@{
        environment = $Script:RoadmapEnvironment
        database = $Script:DatabaseName
        apiUrl = $Script:ApiLocalUrl
        webUrl = $Script:WebLocalUrl
        updatedAt = (Get-Date).ToString("o")
    }

    $state | ConvertTo-Json | Set-Content -Path $Script:EnvStateFile
}

function Get-SavedEnvironmentState {
    if (-not (Test-Path $Script:EnvStateFile)) {
        return $null
    }

    try {
        return Get-Content $Script:EnvStateFile -Raw | ConvertFrom-Json
    }
    catch {
        return $null
    }
}

function Get-ApiEnvironmentInfo {
    try {
        return Invoke-RestMethod -Uri "$Script:ApiLocalUrl/api/environment" -TimeoutSec 4
    }
    catch {
        return $null
    }
}

function Assert-EnvironmentCanStart {
    $apiListening = Test-PortListening -Port $Script:ApiPort
    $webListening = Test-PortListening -Port $Script:WebPort
    if (-not $apiListening -and -not $webListening) {
        return
    }

    $apiInfo = Get-ApiEnvironmentInfo
    if ($apiInfo -and $apiInfo.environment -eq $Script:RoadmapEnvironment -and $apiInfo.database -eq $Script:DatabaseName) {
        Write-DevWarn "$Script:RoadmapEnvironment already appears to be running. Not starting duplicates."
        return
    }

    $runningEnvironment = if ($apiInfo) { "$($apiInfo.environment) / $($apiInfo.database)" } else { "unknown environment" }
    throw "Ports $Script:ApiPort/$Script:WebPort are already in use by $runningEnvironment. Run .\scripts\stop-dev.ps1 before switching to $Script:RoadmapEnvironment."
}

function Test-MatchingEnvironmentRunning {
    $apiListening = Test-PortListening -Port $Script:ApiPort
    $webListening = Test-PortListening -Port $Script:WebPort
    if (-not $apiListening -and -not $webListening) {
        return $false
    }

    $apiInfo = Get-ApiEnvironmentInfo
    return [bool]($apiInfo -and $apiInfo.environment -eq $Script:RoadmapEnvironment -and $apiInfo.database -eq $Script:DatabaseName)
}

function Start-AppWindow {
    param(
        [ValidateSet("Api", "Web")]
        [string]$Name
    )

    $port = if ($Name -eq "Api") { $Script:ApiPort } else { $Script:WebPort }
    $pidFile = if ($Name -eq "Api") { $Script:ApiPidFile } else { $Script:WebPidFile }
    $launchFile = Join-Path $Script:StateDir "$($Name.ToLowerInvariant()).launch.ps1"
    $logFile = Join-Path $Script:StateDir "$($Name.ToLowerInvariant()).log"

    if (Test-PortListening -Port $port) {
        Write-DevWarn "$Name already appears to be listening on port $port. Not starting a duplicate."
        return
    }

    $project = if ($Name -eq "Api") {
        "src\Roadmap80Coach.Api\Roadmap80Coach.Api.csproj"
    }
    else {
        "src\Roadmap80Coach.Web\Roadmap80Coach.Web.csproj"
    }
    $url = if ($Name -eq "Api") { $Script:ApiBindUrl } else { $Script:WebBindUrl }
    $title = "Roadmap80Coach $Name $Script:RoadmapEnvironment"
    $apiBase = $Script:ApiLocalUrl
    $aspNetEnvironment = $Script:RoadmapEnvironment

    $launchContent = @"
`$ErrorActionPreference = 'Stop'
try {
    `$host.UI.RawUI.WindowTitle = '$title'
}
catch {
}

Set-Location '$Script:RepoRoot'
`$env:PATH = "`$env:USERPROFILE\.dotnet;`$env:USERPROFILE\.dotnet\tools;`$env:PATH"
`$env:ASPNETCORE_ENVIRONMENT = '$aspNetEnvironment'
`$env:CoachApi__BaseUrl = '$apiBase'
`$env:ConnectionStrings__CoachDb = '$Script:ConnectionString'
`$env:Roadmap80__Environment = '$Script:RoadmapEnvironment'
`$env:DOTNET_ROLL_FORWARD = 'Major'

`$localEnvPath = Join-Path (Get-Location) '.env.local'
if (Test-Path `$localEnvPath) {
    Get-Content `$localEnvPath | ForEach-Object {
        if (`$_ -match '^\s*([^#=]+)\s*=\s*(.*)\s*$') {
            `$key = `$matches[1].Trim()
            `$value = `$matches[2].Trim().Trim('"').Trim("'")
            if (`$key) {
                [Environment]::SetEnvironmentVariable(`$key, `$value, 'Process')
            }
        }
    }
}

if ('$Name' -eq 'Api' -and -not [string]::IsNullOrWhiteSpace(`$env:OPENAI_API_KEY)) {
    `$env:Roadmap80__AI__Enabled = 'true'
}

Start-Transcript -Path '$logFile' -Append | Out-Null
try {
    Write-Host 'Starting $Name on $url ($Script:RoadmapEnvironment / $Script:DatabaseName)' -ForegroundColor Green
    dotnet run --project '$project' --urls '$url'
}
catch {
    Write-Host ''
    Write-Host "Roadmap80Coach $Name failed to start:" -ForegroundColor Red
    Write-Host `$_.Exception.Message -ForegroundColor Red
    Write-Host ''
    Read-Host 'Press Enter to close this window'
}
finally {
    Stop-Transcript | Out-Null
}
"@

    Set-Content -Path $launchFile -Value $launchContent

    Write-DevInfo "Starting $Name on $url..."
    $process = Start-Process powershell -ArgumentList @("-NoExit", "-NoLogo", "-ExecutionPolicy", "Bypass", "-File", $launchFile) -PassThru
    Set-Content -Path $pidFile -Value $process.Id
}

function Stop-AppWindow {
    param(
        [ValidateSet("Api", "Web")]
        [string]$Name
    )

    $pidFile = if ($Name -eq "Api") { $Script:ApiPidFile } else { $Script:WebPidFile }
    $port = if ($Name -eq "Api") { $Script:ApiPort } else { $Script:WebPort }
    $process = Get-ProcessFromPidFile -PidFile $pidFile

    if ($null -eq $process) {
        Write-DevWarn "$Name process file is absent or stale."
    }
    else {
        Write-DevInfo "Stopping $Name PowerShell window (PID $($process.Id))..."
        if ($process.MainWindowHandle -ne 0) {
            [void]$process.CloseMainWindow()
            $process.WaitForExit(8000) | Out-Null
        }

        if (-not $process.HasExited) {
            Write-DevWarn "$Name did not exit after window close; stopping process."
            Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        }
    }

    Remove-Item $pidFile -ErrorAction SilentlyContinue

    $listeners = Get-PortListeners -Port $port
    foreach ($listener in $listeners) {
        if ($listener.ProcessName -in @("dotnet", "Roadmap80Coach.Api", "Roadmap80Coach.Web")) {
            Write-DevWarn "Stopping remaining $($listener.ProcessName) listener on port $port (PID $($listener.ProcessId))."
            Stop-Process -Id $listener.ProcessId -Force -ErrorAction SilentlyContinue
        }
    }
}

function Write-DevUrls {
    $tailscaleIp = Get-TailscaleIPv4

    Write-Host ""
    Write-Host "URLs" -ForegroundColor Green
    Write-Host "  Environment:    $Script:RoadmapEnvironment"
    Write-Host "  Database:       $Script:DatabaseName"
    Write-Host "  API URL:        $Script:ApiLocalUrl"
    Write-Host "  Web URL:        $Script:WebLocalUrl"
    Write-Host "  Localhost API:  $Script:ApiLocalUrl"
    Write-Host "  Localhost Web:  $Script:WebLocalUrl"

    if ($tailscaleIp) {
        Write-Host "  Tailscale IP:   $tailscaleIp"
        Write-Host "  Tailnet API:    http://$tailscaleIp`:$Script:ApiPort"
        Write-Host "  Tailnet Web:    http://$tailscaleIp`:$Script:WebPort"
    }
    else {
        Write-Host "  Tailscale IP:   unavailable"
    }
}
