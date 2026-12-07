#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if [[ -f .env ]]; then echo '.env already exists; secrets preserved.'; exit 0; fi
umask 077
for key in POSTGRES_PASSWORD API_DB_PASSWORD WORKER_DB_PASSWORD REALTIME_DB_PASSWORD RABBITMQ_PASSWORD JWT_KEY PRIVACY_KEY ADMIN_PASSWORD; do
  printf '%s=%s\n' "$key" "$(openssl rand -hex 32)" >> .env
done
printf 'RABBITMQ_USER=pulseforms\nADMIN_LOGIN=admin\nPUBLIC_ORIGIN=http://localhost:8080\n' >> .env
echo 'Created .env. Administrator credentials are stored in this file. Do not commit it.'
