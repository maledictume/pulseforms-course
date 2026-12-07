#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet restore --locked-mode
dotnet build --no-restore -c Release -warnaserror
dotnet test --no-build -c Release -p:CollectCoverage=true -p:CoverletOutputFormat=cobertura '-p:Include=[PulseForms.Domain]*' -p:Threshold=60 -p:ThresholdType=line -p:CoverletOutput=../../artifacts/coverage/
dotnet format whitespace --verify-no-changes --no-restore
cd web
npm ci
npm run lint
npm test
npm run build
