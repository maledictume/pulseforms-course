#!/usr/bin/env bash
set -euo pipefail
psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<'SQL'
\getenv api_password API_DB_PASSWORD
\getenv worker_password WORKER_DB_PASSWORD
\getenv realtime_password REALTIME_DB_PASSWORD
SELECT format('CREATE ROLE pf_api LOGIN PASSWORD %L', :'api_password') \gexec
SELECT format('CREATE ROLE pf_worker LOGIN PASSWORD %L', :'worker_password') \gexec
SELECT format('CREATE ROLE pf_realtime LOGIN PASSWORD %L', :'realtime_password') \gexec
CREATE DATABASE pf_api OWNER pf_api;
CREATE DATABASE pf_worker OWNER pf_worker;
CREATE DATABASE pf_realtime OWNER pf_realtime;
REVOKE CONNECT ON DATABASE pf_api FROM PUBLIC;
REVOKE CONNECT ON DATABASE pf_worker FROM PUBLIC;
REVOKE CONNECT ON DATABASE pf_realtime FROM PUBLIC;
GRANT CONNECT ON DATABASE pf_api TO pf_api;
GRANT CONNECT ON DATABASE pf_worker TO pf_worker;
GRANT CONNECT ON DATABASE pf_realtime TO pf_realtime;
SQL
