$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $projectRoot '.env'
function New-Secret {
  $bytes = New-Object byte[] 32
  $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
  try { $generator.GetBytes($bytes) } finally { $generator.Dispose() }
  [BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant()
}
if (Test-Path -LiteralPath $envFile) {
  if (-not (Select-String -LiteralPath $envFile -Pattern '^GRAFANA_ADMIN_PASSWORD=' -Quiet)) {
    [IO.File]::AppendAllText($envFile, "`nGRAFANA_ADMIN_PASSWORD=$(New-Secret)`n")
    Write-Output 'Added a Grafana admin secret; existing secrets were preserved.'
  }
  else { Write-Output '.env already exists. Secrets were preserved.' }
  return
}
$values = [ordered]@{
  POSTGRES_PASSWORD=(New-Secret); API_DB_PASSWORD=(New-Secret); WORKER_DB_PASSWORD=(New-Secret); REALTIME_DB_PASSWORD=(New-Secret)
  RABBITMQ_USER='pulseforms'; RABBITMQ_PASSWORD=(New-Secret); JWT_KEY=(New-Secret); PRIVACY_KEY=(New-Secret)
  ADMIN_LOGIN='admin'; ADMIN_PASSWORD=(New-Secret); PUBLIC_ORIGIN='http://localhost:8080'; GRAFANA_ADMIN_PASSWORD=(New-Secret)
}
[IO.File]::WriteAllLines($envFile, ($values.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }))
Write-Output 'Created .env with random secrets. Administrator credentials: ADMIN_LOGIN and ADMIN_PASSWORD in .env. Do not commit this file.'
