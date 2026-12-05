#!/usr/bin/env bash
# Deploy the live checkout: fast-forward it, rebuild what changed, restart launchd agents.
# See docs/agents/local-hosting.md. Run `scripts/deploy-local.sh --help` for details.
set -euo pipefail

WEB_LABEL="com.relomy.fantasyfootball-web"
API_LABEL="com.relomy.fantasyfootball-api"
BASE_URL="http://127.0.0.1:5173"
API_ROUTE="/api/health"
# Seconds to wait for a booted-out job to leave launchd; launchd itself waits 20s before SIGKILL.
UNLOAD_TIMEOUT=30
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
  4. dotnet build FantasyFootball.Api, then restart the API agent, only if backend
     files changed (${BACKEND_PATHS[*]}).
  5. Always restart the web agent. A restart is launchctl bootout gui/<uid>/<label>, a
     wait of up to ${UNLOAD_TIMEOUT}s for launchd to drop the job, then launchctl bootstrap
     gui/<uid> ~/Library/LaunchAgents/<label>.plist.
  6. Smoke check: ${BASE_URL}/ (web agent) and ${BASE_URL}${API_ROUTE} (API agent) must
     return 200. On failure, print the failed agent's launchd state, last exit code,
     log tail and likely fix.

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

uid=$(id -u)
agents_dir="${HOME}/Library/LaunchAgents"

# Restart a job by unregistering it, waiting until launchd has dropped it, then registering
# it again. Re-registering, unlike restarting in place, also clears a registration gone stale
# after a Homebrew node or dotnet upgrade (#124).
restart() {
  local label=$1 target="gui/${uid}/$1" plist="${agents_dir}/$1.plist" i
  # A job that is not registered fails bootout; the wait below still confirms it is gone.
  run launchctl bootout "$target" || true
  if [ "$dry_run" -eq 1 ]; then
    echo "[dry-run] wait up to ${UNLOAD_TIMEOUT}s until launchctl print ${target} finds no job"
  else
    for i in $(seq 1 "$UNLOAD_TIMEOUT"); do
      if ! launchctl print "$target" >/dev/null 2>&1; then break; fi
      if [ "$i" -eq "$UNLOAD_TIMEOUT" ]; then
        echo "FAILED ${label} still registered ${UNLOAD_TIMEOUT}s after bootout." >&2
        echo "Check launchctl print ${target}, then re-run this script." >&2
        exit 1
      fi
      sleep 1
    done
  fi
  if ! run launchctl bootstrap "gui/${uid}" "$plist"; then
    echo "FAILED to register ${label} from ${plist}; the job is not running." >&2
    exit 1
  fi
}

# 4. Backend.
if changed "${BACKEND_PATHS[@]}"; then
  run dotnet build FantasyFootball.Api
  restart "$API_LABEL"
else
  echo "No backend changes: skipping API build and restart"
fi

# 5. Web.
restart "$WEB_LABEL"

# 6. Smoke check.
if [ "$dry_run" -eq 1 ]; then
  echo "[dry-run] smoke check ${BASE_URL}/ and ${BASE_URL}${API_ROUTE}"
  exit 0
fi
# Print one top-level field ("state", "last exit code", ...) of a launchctl print dump.
print_field() {
  local dump=$1 key=$2 line
  while IFS= read -r line; do
    case "$line" in
      $'\t'"$key = "*)
        echo "${line#*= }"
        return 0
        ;;
    esac
  done <<<"$dump"
  return 1
}

# Explain why a job failed its smoke check: launchd state, last exit, log tail and the fix.
diagnose() {
  local label=$1 target="gui/${uid}/$1" plist="${agents_dir}/$1.plist" dump key value out err path
  local logs=()
  echo "Diagnostics for ${label} (launchctl print ${target}):"
  if ! dump=$(launchctl print "$target" 2>&1); then
    echo "  state: not registered (launchctl print found no job)"
    echo "Likely fix: re-run scripts/deploy-local.sh to register it from ${plist}."
    return 0
  fi
  for key in "state" "last exit code" "properties"; do
    value=$(print_field "$dump" "$key") || value="(not reported)"
    echo "  ${key} = ${value}"
  done
  out=$(print_field "$dump" "stdout path") || out=""
  err=$(print_field "$dump" "stderr path") || err=""
  # /dev/null is not a regular file, so a job logging there has no log to show.
  for path in "$out" "$err"; do
    if [ -f "$path" ] && [ "$path" != "${logs[0]-}" ]; then logs+=("$path"); fi
  done
  if [ "${#logs[@]}" -eq 0 ]; then echo "  log: no log file (stdout path = ${out:-not set})"; fi
  for path in ${logs[@]+"${logs[@]}"}; do
    echo "  log: last 20 lines of ${path}:"
    tail -n 20 "$path" | sed 's/^/    /'
  done
  case "$dump" in
    *"state = spawn failed"* | *"needs LWCR update"*)
      echo "Likely fix: launchd could not start the job's program, as after a Homebrew node or" \
        "dotnet upgrade. Re-run scripts/deploy-local.sh to re-register it; if it fails again," \
        "check the program path in ${plist}."
      ;;
    *)
      echo "Likely fix: find the cause in the log above, fix it, then re-run" \
        "scripts/deploy-local.sh."
      ;;
  esac
}

check() {
  local url=$1 label=$2 code="" i
  for i in $(seq 1 30); do
    code=$(curl -s -o /dev/null -w '%{http_code}' "$url" || true)
    if [ "$code" = "200" ]; then
      echo "OK 200 $url"
      return 0
    fi
    sleep 1
  done
  echo "FAILED $url returned ${code:-no response}" >&2
  diagnose "$label" >&2
  return 1
}
check "${BASE_URL}/" "$WEB_LABEL"
# The web job proxies /api, so once the site answers a failing health check points at the API.
check "${BASE_URL}${API_ROUTE}" "$API_LABEL"
echo "Deployed ${new_head:0:7}"
