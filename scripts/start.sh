#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
bash scripts/init.sh
docker compose up -d --build
echo 'Website: http://localhost:8080 | Admin credentials: .env | Traces: http://localhost:16686 | Metrics: http://localhost:9090 | Grafana: http://localhost:3000'
