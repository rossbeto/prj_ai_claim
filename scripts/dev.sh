#!/usr/bin/env bash
# Run the API (dotnet watch, :17001) and the Angular dev server (:17000) with prefixed output.
# Ctrl-C stops both, including the whole process tree (dotnet watch doesn't forward signals).
# Needs `make up` (Postgres + Mongo) from Phase 002 on.
set -euo pipefail
cd "$(dirname "$0")/.."
eval "$(mise env -s bash)"
[[ -f .env ]] || cp .env.example .env
set -a; . ./.env; set +a
export ASPNETCORE_ENVIRONMENT=Development DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 NG_CLI_ANALYTICS=false
export MSBUILDDISABLENODEREUSE=1   # no MSBuild worker nodes outliving `make dev`
export ConnectionStrings__Postgres="Host=127.0.0.1;Port=${PG_PORT_HOST:-17432};Database=claims_assist;Username=claims_assist;Password=${POSTGRES_PASSWORD}"
export ConnectionStrings__Mongo="mongodb://127.0.0.1:${MONGO_PORT_HOST:-17017}"

# 1. Refuse to start over a previous run (two watchers racing on obj/ corrupt the build).
busy=$(ss -ltnpH 2>/dev/null | grep -E '127\.0\.0\.1:1700[01]\b' || true)
if [[ -n "$busy" ]]; then
  echo "Ports 17000/17001 are already in use (an earlier 'make dev' still running?):" >&2
  echo "$busy" | sed -E 's/.*(127\.0\.0\.1:[0-9]+).*users:\(\("([^"]+)",pid=([0-9]+).*/  \1  \2 (pid \3)/' >&2
  exit 1
fi

# 2. dotnet watch needs many inotify instances; this WSL allows 128 by default.
limit=$(cat /proc/sys/fs/inotify/max_user_instances 2>/dev/null || echo 0)
if (( limit < 512 )); then
  export DOTNET_USE_POLLING_FILE_WATCHER=1
  echo "note: fs.inotify.max_user_instances=$limit; dotnet watch falls back to polling." >&2
  echo "      To raise it: echo fs.inotify.max_user_instances=512 | sudo tee /etc/sysctl.d/60-inotify.conf && sudo sysctl --system" >&2
fi

# 3. Start both; on exit stop every descendant (SIGTERM first, SIGKILL after 5 s).
#    SIGTERM, not SIGINT: bash starts `&` jobs of a non-interactive script with SIGINT ignored,
#    so a forwarded SIGINT never reaches dotnet watch / ng serve.
descendants() { local c; for c in $(pgrep -P "$1" || true); do descendants "$c"; echo "$c"; done; }
# 3. Start each pipeline in its own process group so Ctrl-C kills every grandchild.
API_PGID=""
WEB_PGID=""

stop_all() {
  trap - EXIT INT TERM HUP
  for pgid in $API_PGID $WEB_PGID; do
    [[ -n "$pgid" ]] && kill -TERM -"$pgid" 2>/dev/null || true
  done
  sleep 1
  for pgid in $API_PGID $WEB_PGID; do
    [[ -n "$pgid" ]] && kill -KILL -"$pgid" 2>/dev/null || true
  done
}
trap stop_all EXIT INT TERM HUP

prefix() { local tag=$1 color=$2; while IFS= read -r line; do printf '\033[%sm%-4s|\033[0m %s\n' "$color" "$tag" "$line"; done; }

setsid bash -c 'exec dotnet watch --project src/ClaimsAssist.Api --non-interactive 2>&1' | prefix api 34 &
API_PGID=$(ps -o pgid= -p $! | tr -d ' ')

setsid bash -c 'exec pnpm -C web start 2>&1' | prefix web 35 &
WEB_PGID=$(ps -o pgid= -p $! | tr -d ' ')

wait -n || true