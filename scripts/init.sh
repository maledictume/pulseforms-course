#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
umask 077
if [[ -f .env ]]; then
  if ! grep -q '^GRAFANA_ADMIN_PASSWORD=' .env; then
    printf '\nGRAFANA_ADMIN_PASSWORD=%s\n' "$(openssl rand -hex 32)" >> .env
    echo 'Added Grafana admin secret; existing secrets preserved.'
  else echo '.env already exists; secrets preserved.'; fi
  exit 0
fi
for key in POSTGRES_PASSWORD API_DB_PASSWORD WORKER_DB_PASSWORD REALTIME_DB_PASSWORD RABBITMQ_PASSWORD JWT_KEY PRIVACY_KEY ADMIN_PASSWORD GRAFANA_ADMIN_PASSWORD; do
  printf '%s=%s\n' "$key" "$(openssl rand -hex 32)" >> .env
done
printf 'RABBITMQ_USER=pulseforms\nADMIN_LOGIN=admin\nPUBLIC_ORIGIN=http://localhost:8080\n' >> .env
echo 'Created .env. Administrator credentials are stored in this file. Do not commit it.'
