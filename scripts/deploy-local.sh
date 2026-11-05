#!/usr/bin/env bash
# Deploy the live checkout: fast-forward it, rebuild what changed, restart launchd agents.
# See docs/agents/local-hosting.md. Run `scripts/deploy-local.sh --help` for details.
set -euo pipefail

WEB_LABEL="com.relomy.fantasyfootball-web"
API_LABEL="com.relomy.fantasyfootball-api"
BASE_URL="http://127.0.0.1:5173"
API_ROUTE="/api/health"
# Modified files the host legitimately carries; any other modification blocks the deploy.
HOST_CONFIG_FILES=("FantasyFootball.Api/appsettings.Development.json" "web/vite.config.ts")
# Paths whose change means the API needs a rebuild and restart.
BACKEND_PATHS=("FantasyFootball.Api" "FantasyFootball.Application" "FantasyFootball.Infrastructure" "*.sln" "*.slnx" "Directory.*.props" "global.json" "nuget.config")

usage() {
  cat <<USAGE
Usage: scripts/deploy-local.sh [--dry-run] [--help]

Deploys the live checkout (the primary clone served by launchd). Run it from there.

Flags:
  --dry-run   Run the dirty-tree check, then print what each step would do without
              pulling, building, restarting or smoke-checking. Compares HEAD with the
              already-fetched upstream, so run \`git fetch\` first for a current answer.
  --help      Show this text.

Steps:
  1. Refuse if git reports modified tracked files other than the host-config files
     (${HOST_CONFIG_FILES[*]}). Never stashes, resets or commits.
  2. git pull --ff-only.
  3. npm ci in web/, only if web/package-lock.json changed between old and new HEAD.
  4. dotnet build FantasyFootball.Api, then kickstart the API agent, only if backend
     files changed (${BACKEND_PATHS[*]}).
  5. Always kickstart the web agent: launchctl kickstart -k gui/<uid>/<label>.
  6. Smoke check: ${BASE_URL}/ and ${BASE_URL}${API_ROUTE} must return 200.

Launchd labels (variables at the top of the script):
  WEB_LABEL=${WEB_LABEL}
  API_LABEL=${API_LABEL}
USAGE
}

dry_run=0
for arg in "$@"; do
  case "$arg" in
    --dry-run) dry_run=1 ;;
    --help | -h)
      usage
      exit 0
      ;;
    *)
      echo "Unknown argument: $arg" >&2
      usage >&2
      exit 2
      ;;
  esac
done

run() {
  if [ "$dry_run" -eq 1 ]; then
    echo "[dry-run] $*"
  else
    echo "+ $*"
    "$@"
  fi
}

repo_root=$(git rev-parse --show-toplevel)
cd "$repo_root"

# 1. Dirty-tree guard (untracked files are ignored).
unexpected=()
while IFS= read -r line; do
  [ -n "$line" ] || continue
  path=${line:3}
  allowed=0
  for f in "${HOST_CONFIG_FILES[@]}"; do
    if [ "$path" = "$f" ]; then allowed=1; fi
  done
  if [ "$allowed" -eq 0 ]; then unexpected+=("$path"); fi
done < <(git status --porcelain --untracked-files=no)
if [ "${#unexpected[@]}" -gt 0 ]; then
  echo "Refusing to deploy: unexpected modified files:" >&2
  printf '  %s\n' "${unexpected[@]}" >&2
  echo "Resolve them yourself; this script never stashes, resets or commits." >&2
  exit 1
fi

# 2. Fast-forward.
old_head=$(git rev-parse HEAD)
if [ "$dry_run" -eq 1 ]; then
  new_head=$(git rev-parse '@{u}')
  echo "[dry-run] git pull --ff-only (comparing ${old_head:0:7} with upstream ${new_head:0:7})"
else
  git pull --ff-only
  new_head=$(git rev-parse HEAD)
fi

changed() {
  if [ "$old_head" = "$new_head" ]; then return 1; fi
  ! git diff --quiet "$old_head" "$new_head" -- "$@"
}

# 3. Web dependencies.
if changed web/package-lock.json; then
  (cd web && run npm ci)
else
  echo "web/package-lock.json unchanged: skipping npm ci"
fi

# 4. Backend.
uid=$(id -u)
if changed "${BACKEND_PATHS[@]}"; then
  run dotnet build FantasyFootball.Api
  run launchctl kickstart -k "gui/${uid}/${API_LABEL}"
else
  echo "No backend changes: skipping API build and restart"
fi

# 5. Web.
run launchctl kickstart -k "gui/${uid}/${WEB_LABEL}"

# 6. Smoke check.
if [ "$dry_run" -eq 1 ]; then
  echo "[dry-run] smoke check ${BASE_URL}/ and ${BASE_URL}${API_ROUTE}"
  exit 0
fi
check() {
  local url=$1 code="" i
  for i in $(seq 1 30); do
    code=$(curl -s -o /dev/null -w '%{http_code}' "$url" || true)
    if [ "$code" = "200" ]; then
      echo "OK 200 $url"
      return 0
    fi
    sleep 1
  done
  echo "FAILED $url returned ${code:-no response}" >&2
  return 1
}
check "${BASE_URL}/"
check "${BASE_URL}${API_ROUTE}"
echo "Deployed ${new_head:0:7}"
