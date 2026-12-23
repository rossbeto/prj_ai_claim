#!/usr/bin/env bash
# Tool versions, Docker, Ollama and port availability for this project (17000-17099).
set -uo pipefail
cd "$(dirname "$0")/.."
eval "$(mise env -s bash)"
echo "== tools"
echo "dotnet $(dotnet --version)"; echo "node   $(node --version)"; echo "pnpm   $(pnpm --version)"
docker --version; docker compose version
echo "== docker images"
for i in postgres:18 mongo:8 mcr.microsoft.com/dotnet/sdk:10.0 mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled node:24-slim; do
  docker image inspect "$i" >/dev/null 2>&1 && echo "ok      $i" || echo "missing $i (docker pull $i)"
done
echo "== ollama"
if tags=$(curl -s --max-time 3 http://127.0.0.1:11434/api/tags); then
  echo "$tags" | python3 -c "import sys,json; print('models:', ', '.join(m['name'] for m in json.load(sys.stdin)['models']))"
  ss -ltn | grep -q '0.0.0.0:11434\|\*:11434' && echo "listens on all interfaces (containers can reach it)" \
    || echo "WARNING: Ollama listens on loopback only; containers can't reach it (OLLAMA_HOST=0.0.0.0:11434)"
else
  echo "not reachable at 127.0.0.1:11434 (sudo systemctl start ollama)"
fi
echo "== inotify"
echo "fs.inotify.max_user_instances=$(cat /proc/sys/fs/inotify/max_user_instances)"
echo "== ports 17000-17099 (listening now)"
ss -ltnpH 2>/dev/null | grep -E ':170[0-9][0-9]\b' || echo "none in use"
ss -ltnH | grep -E ':17432\b' || echo "17432 free"
