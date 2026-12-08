# No Docker installation or engine changes: orchestration dependencies below are simulated.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../scripts/docker-engine.ps1')
$shell = (Get-Process -Id $PID).Path
$probe = Invoke-LauncherNative -FilePath $shell -Arguments '-NoProfile -Command "[Console]::Write(''linux''); [Console]::Error.Write(''diagnostic'')"' -TimeoutSeconds 10
if ($probe.TimedOut -or $probe.ExitCode -ne 0 -or $probe.Output -ne 'linux' -or $probe.ErrorOutput -ne 'diagnostic') {
    throw 'Native probe must collect stdout/stderr without deadlock.'
}
Write-Host 'PASS native probe output'
$watch = [Diagnostics.Stopwatch]::StartNew()
$probe = Invoke-LauncherNative -FilePath $shell -Arguments '-NoProfile -Command "Start-Sleep -Seconds 30"' -TimeoutSeconds 1
if (-not $probe.TimedOut -or $watch.Elapsed.TotalSeconds -gt 10) { throw 'A frozen probe must have a bounded timeout.' }
Write-Host 'PASS native probe timeout'

function Get-DockerEngineType { param([string]$DockerPath) return $script:fakeEngine }
function Get-LauncherDockerDesktop { return $script:fakeDesktop }
function Start-LauncherDockerDesktop { param([string]$DesktopPath) $script:startCalls++ }
function Restart-LauncherDockerDesktop { param([string]$DesktopPath) $script:restartCalls++ }
function Wait-LauncherDockerEngine {
    param([string]$DockerPath, [int]$TimeoutSeconds)
    $result = $script:fakeWait[$script:waitCalls]
    $script:waitCalls++
    return $result
}
function Assert-LauncherCase {
    param([string]$Name, [string]$Engine, [bool]$Running, [bool]$Recent, [bool[]]$WaitResults,
        [int]$Starts, [int]$Restarts, [bool]$Fails = $false)
    $script:fakeEngine = $Engine
    $script:fakeDesktop = [pscustomobject]@{ Path = 'simulated-desktop'; Running = $Running; RecentlyStarted = $Recent }
    $script:fakeWait = @($WaitResults)
    $script:startCalls = 0; $script:restartCalls = 0; $script:waitCalls = 0
    $failed = $false
    try { Ensure-LauncherDockerEngine -DockerPath 'simulated-docker' -TimeoutSeconds 1 }
    catch { $failed = $true }
    if ($failed -ne $Fails -or $script:startCalls -ne $Starts -or $script:restartCalls -ne $Restarts -or $script:waitCalls -ne $WaitResults.Count) {
        throw "Launcher scenario failed: $Name (failed=$failed, start=$script:startCalls, restart=$script:restartCalls, wait=$script:waitCalls)."
    }
    Write-Host "PASS $Name"
}
Assert-LauncherCase -Name 'healthy engine stays running' -Engine linux -Running $true -Recent $false -WaitResults @() -Starts 0 -Restarts 0
Assert-LauncherCase -Name 'closed Docker starts automatically' -Engine '' -Running $false -Recent $false -WaitResults @($true) -Starts 1 -Restarts 0
Assert-LauncherCase -Name 'cold Docker boot is allowed to finish' -Engine '' -Running $true -Recent $true -WaitResults @($true) -Starts 0 -Restarts 0
Assert-LauncherCase -Name 'stale Desktop process does not prevent recovery' -Engine '' -Running $true -Recent $false -WaitResults @($false, $true) -Starts 0 -Restarts 1
Assert-LauncherCase -Name 'failed initial startup recovers once' -Engine '' -Running $false -Recent $false -WaitResults @($false, $true) -Starts 1 -Restarts 1
Assert-LauncherCase -Name 'permanent failure stops after one recovery' -Engine '' -Running $false -Recent $false -WaitResults @($false, $false) -Starts 1 -Restarts 1 -Fails $true
Assert-LauncherCase -Name 'Windows containers are not silently stopped' -Engine windows -Running $true -Recent $false -WaitResults @() -Starts 0 -Restarts 0 -Fails $true
Write-Host '9 launcher checks passed.'
