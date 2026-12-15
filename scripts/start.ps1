
#requires -Version 5.1
[CmdletBinding()]
param(
    [switch]$Build,
    [switch]$NoBrowser,
    [switch]$GrafanaOnly,
    [ValidateRange(10, 600)][int]$TimeoutSeconds = 180
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$website = 'http://localhost:8080'

function Find-Docker {
    $command = Get-Command docker.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $candidate = Join-Path $env:ProgramFiles 'Docker\Docker\resources\bin\docker.exe'
    if (Test-Path -LiteralPath $candidate) { return $candidate }
    throw 'Install Docker Desktop with Linux containers, then run START.cmd again.'
}

function Invoke-Compose {
    param([string[]]$Arguments)
    $prefix = $script:composePrefix
    & $script:composePath @prefix --project-name pulseforms --project-directory $projectRoot -f (Join-Path $projectRoot 'compose.yaml') @Arguments
    if ($LASTEXITCODE -ne 0) { throw 'Docker Compose failed. Details are printed above. Your database volumes were preserved.' }
}

function Test-WebsiteReady {
    try {
        $response = Invoke-WebRequest -Uri "$website/health/ready" -UseBasicParsing -TimeoutSec 3
        return $response.StatusCode -eq 200
    }
    catch { return $false }
}

function Test-GrafanaReady {
    try { return (Invoke-WebRequest -Uri 'http://localhost:3000/api/health' -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200 }
    catch { return $false }
}

function Test-RealtimeReady {
    try {
        $response = Invoke-WebRequest -Uri "$website/realtime/hub/negotiate?negotiateVersion=1" -Method Post -UseBasicParsing -TimeoutSec 3
        return $response.StatusCode -eq 200
    }
    catch {
        # A 401 means that the protected SignalR endpoint has started.
        return $_.Exception.Response -and [int]$_.Exception.Response.StatusCode -eq 401
    }
}

try {
    . (Join-Path $PSScriptRoot 'docker-engine.ps1')
    $script:dockerPath = Find-Docker
    Write-Host '[1/4] Checking Docker Desktop...'
    Ensure-LauncherDockerEngine -DockerPath $script:dockerPath -TimeoutSeconds $TimeoutSeconds

    $script:composePath = $script:dockerPath
    $script:composePrefix = @('compose')
    $hasComposePlugin = $false
    try {
        & $script:dockerPath compose version *> $null
        $hasComposePlugin = $LASTEXITCODE -eq 0
    }
    catch { }
    if (-not $hasComposePlugin) {
        $command = Get-Command docker-compose.exe -ErrorAction SilentlyContinue
        $candidate = Join-Path (Split-Path -Parent $script:dockerPath) 'docker-compose.exe'
        if ($command) { $script:composePath = $command.Source }
        elseif (Test-Path -LiteralPath $candidate) { $script:composePath = $candidate }
        else { throw 'Docker Compose is missing. Update or repair Docker Desktop.' }
        $script:composePrefix = @()
    }

    Write-Host '[2/4] Preparing local configuration...'
    if (-not (Test-Path -LiteralPath (Join-Path $projectRoot '.env'))) {
        $existingData = $false
        try {
            & $script:dockerPath volume inspect pulseforms_postgres-data *> $null
            $existingData = $LASTEXITCODE -eq 0
        }
        catch { }
        if ($existingData) { throw 'The database exists but .env is missing. Restore your original .env before starting; do not generate new passwords for existing data.' }
    }
    & (Join-Path $PSScriptRoot 'init.ps1')

    if ($GrafanaOnly) {
        Write-Host '[3/4] Starting Prometheus and Grafana...'
        Invoke-Compose -Arguments @('up', '-d', '--no-build', 'prometheus', 'grafana')
        Write-Host '[4/4] Waiting for monitoring...'
        $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
        $ready = $false
        do {
            try {
                $prometheusReady = (Invoke-WebRequest -Uri 'http://localhost:9090/-/ready' -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200
                $ready = $prometheusReady -and (Test-GrafanaReady)
            }
            catch { $ready = $false }
            if (-not $ready) { Start-Sleep -Seconds 2 }
        } while (-not $ready -and [DateTime]::UtcNow -lt $deadline)
        if (-not $ready) {
            Invoke-Compose -Arguments @('ps', 'prometheus', 'grafana')
            throw 'Monitoring did not become ready. Check Docker Compose logs for prometheus and grafana.'
        }
        $dashboard = 'http://localhost:3000/d/pulseforms-overview'
        Write-Host "READY: $dashboard" -ForegroundColor Green
        Write-Host 'View without login. Admin password: GRAFANA_ADMIN_PASSWORD in the local .env file.'
        Write-Host 'For application metrics, start the website with START.cmd.'
        if (-not $NoBrowser) { Start-Process $dashboard }
        return
    }

    $applicationImages = @('pulseforms-api:local', 'pulseforms-worker:local', 'pulseforms-realtime:local', 'pulseforms-web:local')
    $haveImages = $false
    try {
        & $script:dockerPath image inspect @applicationImages --format '{{.Id}}' *> $null
        $haveImages = $LASTEXITCODE -eq 0
    }
    catch { }
    if ($Build -or -not $haveImages) {
        Write-Host '[3/4] Building and starting the application. First launch needs Internet access...'
        Invoke-Compose -Arguments @('up', '-d', '--build')
    }
    else {
        Write-Host '[3/4] Starting the existing application images...'
        Invoke-Compose -Arguments @('up', '-d', '--no-build')
    }

    Write-Host '[4/4] Waiting for the website, notifications and Grafana...'
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    $ready = $false
    do {
        if ((Test-WebsiteReady) -and (Test-RealtimeReady) -and (Test-GrafanaReady)) {
            $worker = @((Invoke-Compose -Arguments @('ps', '-q', 'worker')))
            if ($worker.Count -gt 0) {
                $running = & $script:dockerPath inspect --format '{{.State.Running}}' $worker[0]
                $ready = $LASTEXITCODE -eq 0 -and "$running".Trim() -eq 'true'
            }
        }
        if (-not $ready) { Start-Sleep -Seconds 2 }
    } while (-not $ready -and [DateTime]::UtcNow -lt $deadline)
    if (-not $ready) {
        Invoke-Compose -Arguments @('ps')
        throw 'The application did not become ready. Check docker-compose logs api worker realtime. Keep .env and database volumes.'
    }

    Write-Host "READY: $website" -ForegroundColor Green
    Write-Host 'Admin credentials: ADMIN_LOGIN and ADMIN_PASSWORD in the local .env file.'
    Write-Host 'Grafana dashboard: http://localhost:3000 (view without login; admin password: GRAFANA_ADMIN_PASSWORD in .env)'
    Write-Host 'To rebuild after changing code: START.cmd -Build'
    if (-not $NoBrowser) { Start-Process $website }
}
catch {
    Write-Host "ERROR: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
