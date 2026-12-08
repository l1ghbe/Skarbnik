#!/bin/sh
# Runs once, when the Postgres volume is first initialised.
# The API connects as skarbnik_app, which cannot change the schema (AGENTS.md §5);
# migrations (step 1.1) run as the database owner in a separate step.
set -eu

psql -v ON_ERROR_STOP=1 \
  --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" \
  -v app_password="$APP_DB_PASSWORD" -v db="$POSTGRES_DB" <<'SQL'
CREATE ROLE skarbnik_app LOGIN PASSWORD :'app_password';
REVOKE ALL ON DATABASE :"db" FROM PUBLIC;
GRANT CONNECT ON DATABASE :"db" TO skarbnik_app;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
SQL
