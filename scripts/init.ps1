$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $projectRoot '.env'
if (Test-Path -LiteralPath $envFile) { Write-Output '.env already exists. Secrets were preserved.'; return }
function New-Secret {
  $bytes = New-Object byte[] 32
  $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
  try { $generator.GetBytes($bytes) } finally { $generator.Dispose() }
  [BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant()
}
$values = [ordered]@{
  POSTGRES_PASSWORD=(New-Secret); API_DB_PASSWORD=(New-Secret); WORKER_DB_PASSWORD=(New-Secret); REALTIME_DB_PASSWORD=(New-Secret)
  RABBITMQ_USER='pulseforms'; RABBITMQ_PASSWORD=(New-Secret); JWT_KEY=(New-Secret); PRIVACY_KEY=(New-Secret)
  ADMIN_LOGIN='admin'; ADMIN_PASSWORD=(New-Secret); PUBLIC_ORIGIN='http://localhost:8080'
}
[IO.File]::WriteAllLines($envFile, ($values.GetEnumerator() | ForEach-Object { "$($_.Key)=$($_.Value)" }))
Write-Output 'Created .env with random secrets. Administrator credentials: ADMIN_LOGIN and ADMIN_PASSWORD in .env. Do not commit this file.'
