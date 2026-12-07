$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
dotnet restore --locked-mode
if ($LASTEXITCODE) { throw 'Restore failed' }
dotnet build --no-restore -c Release -warnaserror
if ($LASTEXITCODE) { throw 'Build failed' }
dotnet test --no-build -c Release -p:CollectCoverage=true -p:CoverletOutputFormat=cobertura '-p:Include=[PulseForms.Domain]*' -p:Threshold=60 -p:ThresholdType=line -p:CoverletOutput=../../artifacts/coverage/
if ($LASTEXITCODE) { throw 'Tests or coverage threshold failed' }
dotnet format whitespace --verify-no-changes --no-restore
if ($LASTEXITCODE) { throw 'Formatting failed' }
Push-Location web
try { npm ci; if ($LASTEXITCODE) { throw 'npm ci failed' }; npm run lint; if ($LASTEXITCODE) { throw 'Frontend lint failed' }; npm test; if ($LASTEXITCODE) { throw 'Frontend tests failed' }; npm run build; if ($LASTEXITCODE) { throw 'Frontend build failed' } } finally { Pop-Location }
