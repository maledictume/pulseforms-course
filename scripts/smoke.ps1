param(
  [string]$BaseUrl = 'http://localhost:8080',
  [string]$EnvFile = '.env',
  [string]$Origin = $BaseUrl,
  [ValidateRange(30,300)][int]$TimeoutSeconds = 150
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$values = @{}
Get-Content -LiteralPath $EnvFile | ForEach-Object { if ($_ -match '^([^#=]+)=(.*)$') { $values[$matches[1]] = $matches[2] } }
$headers = @{ Origin = $Origin }
$loginBody = @{ login = $values.ADMIN_LOGIN; password = $values.ADMIN_PASSWORD } | ConvertTo-Json
$null = Invoke-RestMethod "$BaseUrl/api/auth/login" -Method Post -ContentType 'application/json' -Body $loginBody -Headers $headers -SessionVariable session
$definition = @{
  title = 'Проверка стенда'; description = 'API → RabbitMQ → Worker → уведомление'
  questions = @(@{ id = 'q'; title = 'Метод чтения данных'; kind = 'SingleChoice'; required = $true
    choices = @(@{ id = 'a'; text = 'GET' }, @{ id = 'b'; text = 'POST' }); correctChoiceIds = @('a') })
  requireLogin = $true; isQuiz = $true; closesAt = [DateTimeOffset]::UtcNow.AddSeconds(15).ToString('O'); reportMinutes = 0
}
$created = Invoke-RestMethod "$BaseUrl/api/surveys/" -Method Post -ContentType 'application/json' -Body ($definition | ConvertTo-Json -Depth 8) -WebSession $session -Headers $headers
$id = $created.id
$null = Invoke-RestMethod "$BaseUrl/api/surveys/$id/status" -Method Post -ContentType 'application/json' -Body (@{ status = 'Published'; version = $created.version } | ConvertTo-Json) -WebSession $session -Headers $headers
$reply = Invoke-RestMethod "$BaseUrl/api/public/$id/responses" -Method Post -ContentType 'application/json' -Body (@{ answers = @(@{ questionId = 'q'; choiceIds = @('a'); text = $null; fileId = $null }) } | ConvertTo-Json -Depth 5) -WebSession $session -Headers $headers
$deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSeconds)
do {
  $inbox = Invoke-RestMethod "$BaseUrl/realtime/inbox" -WebSession $session
  $survey = Invoke-RestMethod "$BaseUrl/api/surveys/$id" -WebSession $session
  $notice = $inbox | Where-Object { $_.surveyId -eq $id -and $_.kind -eq 'vote' }
  if ($notice -and $survey.status -eq 'Closed') { break }
  Start-Sleep -Seconds 1
} while ([DateTimeOffset]::UtcNow -lt $deadline)
if (-not $notice -or $survey.status -ne 'Closed' -or $reply.score -ne 1) { throw "Smoke test failed: notification=$([bool]$notice), status=$($survey.status), score=$($reply.score), survey=$id." }
$result = Invoke-RestMethod "$BaseUrl/api/public/$id/results" -WebSession $session
[pscustomobject]@{
  checkedAt = [DateTimeOffset]::UtcNow.ToString('O'); baseUrl = $BaseUrl; adminAuthentication = 'pass'
  surveyId = $id; publish = 'pass'; response = 'pass'; quizScore = $reply.score; totalResponses = $result.totalResponses
  rabbitWorkerNotification = 'pass'; automaticClose = $survey.status; health = (Invoke-WebRequest "$BaseUrl/health/live").StatusCode
} | ConvertTo-Json
