#!/bin/bash
# macOS equivalent of Start-Demo.ps1. Requires: brew install mysql@8.4
# Usage: Scripts/start-demo.sh [--database-only | --stop]
set -euo pipefail
cd "$(dirname "$0")/.."
bin="$(brew --prefix mysql@8.4)/bin"
port=3307
local_dir="$PWD/.local"
data="$local_dir/mysql"
config="$local_dir/connection.json"
log="$local_dir/mysql-error.log"
init="$local_dir/bootstrap.sql"
pid="$local_dir/mysql.pid"
umask 077
mkdir -p "$local_dir"

if [ "${1:-}" = "--stop" ]; then
  if [ -f "$pid" ]; then kill "$(cat "$pid")" && echo "Stopping LeadTrack MySQL."; else echo "MySQL is not running."; fi
  exit 0
fi

if [ ! -f "$config" ]; then
  if [ -e "$data" ]; then echo "Existing data directory needs its matching .local/connection.json." >&2; exit 1; fi
  password="$(openssl rand -hex 32)"
  root_password="$(openssl rand -hex 32)"
  "$bin/mysqld" --no-defaults --initialize-insecure --datadir="$data" --log-error="$log"
  cat > "$init" <<SQL
ALTER USER 'root'@'localhost' IDENTIFIED BY '$root_password';
CREATE DATABASE leadtrack_demo CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
CREATE USER 'leadtrack_app'@'127.0.0.1' IDENTIFIED BY '$password';
GRANT SELECT, INSERT, UPDATE, CREATE, ALTER, INDEX, REFERENCES ON leadtrack_demo.* TO 'leadtrack_app'@'127.0.0.1';
SQL
  cat > "$config" <<JSON
{
  "ConnectionStrings": { "LeadTrack": "Server=127.0.0.1;Port=$port;Database=leadtrack_demo;User ID=leadtrack_app;Password=$password;SslMode=Preferred" },
  "LeadTrack": { "SeedDemo": true }
}
JSON
fi

ready() {
  MYSQL_PWD="$(sed -n 's/.*Password=\([^;]*\);.*/\1/p' "$config")" "$bin/mysql" --no-defaults --protocol=TCP \
    --host=127.0.0.1 --port=$port --user=leadtrack_app --database=leadtrack_demo --connect-timeout=1 \
    --execute='SELECT 1' >/dev/null 2>&1
}

if ! ready; then
  args=(--no-defaults --datadir="$data" --log-error="$log" --bind-address=127.0.0.1 --port=$port
        --socket="$local_dir/mysql.sock" --pid-file="$pid" --mysqlx=OFF --skip-log-bin)
  [ -f "$init" ] && args+=(--init-file="$init")
  nohup "$bin/mysqld" "${args[@]}" >/dev/null 2>&1 &
  for _ in $(seq 35); do ready && break; sleep 1; done
  ready || { echo "MySQL did not start on port $port. See $log" >&2; exit 1; }
fi
rm -f "$init"
echo "LeadTrack demo MySQL is ready on 127.0.0.1:$port."
[ "${1:-}" = "--database-only" ] && exit 0

export LeadTrack__SeedDemo=true
exec dotnet run --launch-profile http
