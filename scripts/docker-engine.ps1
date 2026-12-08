# Windows PowerShell 5.1 compatible. Loading this file does not start or stop anything.
function Invoke-LauncherNative {
    param([string]$FilePath, [string]$Arguments, [int]$TimeoutSeconds = 5)
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.FileName = $FilePath
    $info.Arguments = $Arguments
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $process = New-Object System.Diagnostics.Process
    $process.StartInfo = $info
    try {
        $null = $process.Start()
        $output = $process.StandardOutput.ReadToEndAsync()
        $errors = $process.StandardError.ReadToEndAsync()
        $finished = $process.WaitForExit($TimeoutSeconds * 1000)
        if (-not $finished) {
            # Only the probe/control command we created, never the engine or other processes.
            try { $process.Kill(); $null = $process.WaitForExit(2000) } catch { }
        }
        $null = $output.Wait(1000)
        $null = $errors.Wait(1000)
        $exitCode = -1
        if ($process.HasExited) { $exitCode = $process.ExitCode }
        [pscustomobject]@{
            ExitCode = $exitCode
            TimedOut = -not $finished
            Output = $(if ($output.IsCompleted) { $output.Result } else { '' })
            ErrorOutput = $(if ($errors.IsCompleted) { $errors.Result } else { '' })
        }
    }
    finally { $process.Dispose() }
}

function Get-DockerEngineType {
    param([string]$DockerPath)
    try {
        $probe = Invoke-LauncherNative -FilePath $DockerPath -Arguments 'info --format "{{.OSType}}"'
        if (-not $probe.TimedOut -and $probe.ExitCode -eq 0) { return $probe.Output.Trim() }
    }
    catch { }
    return ''
}

function Get-LauncherDockerDesktop {
    $processes = @(Get-Process -Name 'Docker Desktop' -ErrorAction SilentlyContinue)
    $candidates = @(
        (Join-Path $env:ProgramFiles 'Docker\Docker\Docker Desktop.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Docker\Docker\Docker Desktop.exe')
    )
    foreach ($process in $processes) {
        try { if ($process.Path) { $candidates += $process.Path } } catch { }
    }
    $desktop = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    if (-not $desktop) { throw 'Docker Desktop is not installed. Install Docker Desktop with Linux containers first.' }
    $recent = $false
    if ($processes.Count -gt 0) {
        try {
            $oldest = $processes | Sort-Object StartTime | Select-Object -First 1
            $recent = $oldest.StartTime -gt [DateTime]::Now.AddSeconds(-90)
        }
        catch { }
    }
    [pscustomobject]@{ Path = $desktop; Running = $processes.Count -gt 0; RecentlyStarted = $recent }
}

function Start-LauncherDockerDesktop {
    param([string]$DesktopPath)
    Start-Process -FilePath $DesktopPath -WindowStyle Hidden | Out-Null
}

function Restart-LauncherDockerDesktop {
    param([string]$DesktopPath)
    $control = Join-Path (Split-Path -Parent $DesktopPath) 'DockerCli.exe'
    if (-not (Test-Path -LiteralPath $control -PathType Leaf)) {
        throw 'Docker Desktop control executable is missing; repair the Docker Desktop installation.'
    }
    $shutdown = Invoke-LauncherNative -FilePath $control -Arguments '-Shutdown' -TimeoutSeconds 30
    if ($shutdown.TimedOut -or $shutdown.ExitCode -ne 0) {
        throw 'Docker Desktop did not respond to its shutdown command. Restart Docker Desktop or Windows, then run START.cmd.'
    }
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    while ((Get-Process -Name 'Docker Desktop' -ErrorAction SilentlyContinue) -and [DateTime]::UtcNow -lt $deadline) {
        Start-Sleep -Milliseconds 500
    }
    # Reset only Docker's WSL VM if it survived Desktop shutdown. Never wsl --shutdown/unregister.
    $wsl = Get-Command wsl.exe -ErrorAction SilentlyContinue
    if ($wsl) {
        $list = Invoke-LauncherNative -FilePath $wsl.Source -Arguments '--list --running --quiet'
        if ($list.ExitCode -eq 0 -and (($list.Output.Replace("`0", '') -split '\r?\n') -contains 'docker-desktop')) {
            $reset = Invoke-LauncherNative -FilePath $wsl.Source -Arguments '--terminate docker-desktop' -TimeoutSeconds 15
            if ($reset.TimedOut -or $reset.ExitCode -ne 0) { throw 'Docker WSL VM could not restart. Restart Windows, then retry START.cmd.' }
        }
    }
    Start-LauncherDockerDesktop -DesktopPath $DesktopPath
}

function Wait-LauncherDockerEngine {
    param([string]$DockerPath, [int]$TimeoutSeconds)
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        $engine = Get-DockerEngineType -DockerPath $DockerPath
        if ($engine -eq 'linux') { return $true }
        if ($engine -eq 'windows') { throw 'Switch Docker Desktop to Linux containers, then run START.cmd.' }
        if ($timer.Elapsed.TotalSeconds -ge $TimeoutSeconds) { break }
        Start-Sleep -Seconds 2
    } while ($true)
    return $false
}

function Ensure-LauncherDockerEngine {
    param([string]$DockerPath, [int]$TimeoutSeconds = 180)
    $engine = Get-DockerEngineType -DockerPath $DockerPath
    if ($engine -eq 'linux') { return }
    if ($engine -eq 'windows') { throw 'Switch Docker Desktop to Linux containers, then run START.cmd.' }
    $desktop = Get-LauncherDockerDesktop
    $initialWait = $TimeoutSeconds
    if (-not $desktop.Running) {
        Write-Host 'Starting Docker Desktop automatically...'
        Start-LauncherDockerDesktop -DesktopPath $desktop.Path
    }
    elseif (-not $desktop.RecentlyStarted) { $initialWait = [Math]::Min(15, $TimeoutSeconds) }
    Write-Host 'Waiting for the Docker engine...'
    if (Wait-LauncherDockerEngine -DockerPath $DockerPath -TimeoutSeconds $initialWait) { return }
    Write-Host 'Docker engine is unavailable. Restarting Docker Desktop automatically (one attempt)...'
    Restart-LauncherDockerDesktop -DesktopPath $desktop.Path
    if (-not (Wait-LauncherDockerEngine -DockerPath $DockerPath -TimeoutSeconds $TimeoutSeconds)) {
        throw 'Docker engine did not recover. Docker Desktop may require a Windows/WSL update or a Windows restart. Images, volumes and .env were preserved.'
    }
}
