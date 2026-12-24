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

# 3. Run each service in its own detached session (setsid) so its PGID == its PID,
#    then kill the entire process group (-$PGID) on exit.
prefix() { local tag=$1 color=$2; while IFS= read -r line; do printf '\033[%sm%-4s|\033[0m %s\n' "$color" "$tag" "$line"; done; }

# setsid + > >(...): setsid makes dotnet watch the leader of a brand-new process group whose PGID equals $API_PGID—and because setsid detaches from the TTY, dotnet watch never freezes with SIGTTIN (unlike set -m).
setsid dotnet watch --project src/ClaimsAssist.Api --non-interactive > >(prefix api 34) 2>&1 &
API_PGID=$!

setsid pnpm -C web start > >(prefix web 35) 2>&1 &
WEB_PGID=$!

stop_all() {
  trap - EXIT INT TERM HUP
  kill -TERM -"$API_PGID" -"$WEB_PGID" 2>/dev/null || true
  for _ in {1..10}; do
    kill -0 -"$API_PGID" -"$WEB_PGID" 2>/dev/null || return 0
    sleep 0.5
  done
  echo "dev.sh: force-stopping leftovers" >&2
  kill -KILL -"$API_PGID" -"$WEB_PGID" 2>/dev/null || true
}
trap stop_all EXIT INT TERM HUP

echo "api $API_PGID" "web $WEB_PGID"
wait -n "$API_PGID" "$WEB_PGID" || true

