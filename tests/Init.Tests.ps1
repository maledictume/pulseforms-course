$ErrorActionPreference = 'Stop'
$tempBase = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$sandbox = Join-Path $tempBase ('PulseFormsInitTests-' + [Guid]::NewGuid().ToString('N'))
try {
    $scripts = Join-Path $sandbox 'scripts'
    New-Item -ItemType Directory -Path $scripts -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../scripts/init.ps1') -Destination (Join-Path $scripts 'init.ps1')
    $envFile = Join-Path $sandbox '.env'
    $original = "ADMIN_PASSWORD=existing-example-password`nJWT_KEY=existing-example-key"
    [IO.File]::WriteAllText($envFile, $original)
    & (Join-Path $scripts 'init.ps1')
    $upgraded = [IO.File]::ReadAllText($envFile)
    if (-not $upgraded.StartsWith($original) -or $upgraded -notmatch '(?m)^GRAFANA_ADMIN_PASSWORD=[0-9a-f]{64}\r?$') {
        throw 'Adding Grafana must preserve all existing secrets and add a separate random password.'
    }
    Write-Host 'PASS existing secrets preserved when Grafana is added'
    & (Join-Path $scripts 'init.ps1')
    if ([IO.File]::ReadAllText($envFile) -ne $upgraded) { throw 'Repeated init must not rotate secrets.' }
    Write-Host 'PASS repeated initialization does not rotate secrets'
    Remove-Item -LiteralPath $envFile -Force
    & (Join-Path $scripts 'init.ps1')
    $fresh = [IO.File]::ReadAllText($envFile)
    foreach ($key in @('ADMIN_PASSWORD','JWT_KEY','GRAFANA_ADMIN_PASSWORD')) {
        if ($fresh -notmatch "(?m)^${key}=[0-9a-f]{64}\r?$") { throw "Missing fresh random secret: $key" }
    }
    Write-Host 'PASS fresh initialization creates all required secrets'
}
finally {
    $resolved = [IO.Path]::GetFullPath($sandbox)
    if (-not $resolved.StartsWith($tempBase, [StringComparison]::OrdinalIgnoreCase) -or
        [IO.Path]::GetFileName($resolved) -notlike 'PulseFormsInitTests-*') { throw 'Unsafe test cleanup path.' }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
