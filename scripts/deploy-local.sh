#!/usr/bin/env bash
# Deploy the live checkout: fast-forward it, rebuild, write the launchd job files,
# rotate logs and restart launchd agents.
# See docs/agents/local-hosting.md. Run `scripts/deploy-local.sh --help` for details.
set -euo pipefail
# Bash 5.2 expands & in a ${var//pattern/replacement} replacement; job files need it literal.
shopt -u patsub_replacement 2>/dev/null || true

WEB_LABEL="com.relomy.fantasyfootball-web"
API_LABEL="com.relomy.fantasyfootball-api"
BASE_URL="http://127.0.0.1:5173"
API_ROUTE="/api/health"
# Gitignored host config file in the live checkout; host-config.example.env documents the keys.
HOST_CONFIG="host-config.env"
HOST_CONFIG_KEYS=("WEB_ALLOWED_HOSTS" "MyTeams__sleeper" "LEAGUE_IDS_SLEEPER" "LEAGUE_IDS_ESPN" "FantasyPros__ApiKey")
# Seconds to wait for a booted-out job to leave launchd; launchd itself waits 20s before SIGKILL.
UNLOAD_TIMEOUT=30
# A job's log rotates at deploy, while the job is stopped, once it reaches this size; rotation
# keeps this many files: <role>.log, <role>.log.1 and so on. LOG_KEEP must stay at least 2:
# rotation always moves the log to <role>.log.1.
LOG_MAX_MB=10
LOG_KEEP=3
# File in the log directory holding the commit the API was last built at.
BUILD_RECORD="api-built-commit"
# Present in the log directory while an npm ci has no successful deploy after it.
NPM_CI_MARKER="npm-ci-unrecorded"
# Paths whose change means the API needs a rebuild and restart.
BACKEND_PATHS=("FantasyFootball.Api" "FantasyFootball.Application" "FantasyFootball.Infrastructure" "*.sln" "*.slnx" "Directory.*.props" "global.json" "nuget.config")

usage() {
  cat <<USAGE
Usage: scripts/deploy-local.sh [--dry-run] [--help]

Deploys the live checkout (the primary clone served by launchd). Run it from there.

Flags:
  --dry-run   Run steps 1-2's checks and one read-only launchctl print of the API job, then
              print what each step would do without pulling, building, writing, rotating,
              restarting or smoke-checking. Compares HEAD with the already-fetched
              upstream, so run \`git fetch\` first for a current answer.
  --help      Show this text.

Steps:
  1. Refuse if git reports any modified tracked file (untracked files are ignored; never
     stashes, resets or commits), if ${HOST_CONFIG} is missing or has a line other than KEY=value with a known
     key (${HOST_CONFIG_KEYS[*]}; blank and # lines are allowed), or if node or dotnet
     is not on PATH.
  2. git fetch; refuse, saying how to install one, if no installed .NET SDK satisfies the
     upstream global.json (--dry-run: already-fetched upstream); git merge --ff-only.
  3. npm ci in web/, only if web/package-lock.json differs between the last deployed commit
     and the new HEAD, no deploy is recorded, or an npm ci had no successful deploy after it
     (file ${NPM_CI_MARKER}, same folder as step 4's record).
  4. dotnet build FantasyFootball.Api, only if backend files (${BACKEND_PATHS[*]}) differ
     between the last deployed commit and the new HEAD, or no deploy is recorded. A deploy
     that passes its smoke checks records its commit in
     ~/Library/Logs/FantasyFootballTracker/${BUILD_RECORD}.
  5. Build the web app into web/dist with an empty VITE_API_BASE, so /api stays same-origin.
     A failed build stops the deploy before any restart; the web agent keeps serving the
     old build.
  6. Write both job files, ~/Library/LaunchAgents/<label>.plist, from scripts/launchd/
     (api|web).plist.in: paths to node, dotnet, this checkout and the job's log file, plus
     every non-empty ${HOST_CONFIG} value as an environment variable. Each file is
     replaced atomically. Create the log directory, ~/Library/Logs/FantasyFootballTracker.
  7. Restart the API agent, only if backend files or its job file changed, or launchctl
     print shows it is not running or needs an LWCR update (as after a runtime upgrade).
     A print with no top-level state field counts as not running, with a warning.
  8. Always restart the web agent, which serves web/dist with vite preview. A restart is
     launchctl bootout gui/<uid>/<label>, a wait of up to ${UNLOAD_TIMEOUT}s for launchd to
     drop the job, rotating the job's log (api.log or web.log) once it has reached
     ${LOG_MAX_MB} MB, keeping ${LOG_KEEP} files, then launchctl bootstrap gui/<uid>
     ~/Library/LaunchAgents/<label>.plist. If the wait times out or bootstrap fails,
     deploy puts back the job file it replaced, registers that again after a failed
     bootstrap, and exits non-zero.
  9. Smoke check: ${BASE_URL}/ and a hashed asset under /assets/ that it references (web
     agent), and ${BASE_URL}${API_ROUTE} (API agent) must return 200. On failure, print
     the failed agent's launchd state, last exit code, log tail and likely fix.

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

# Step 2.
source "$(dirname "${BASH_SOURCE[0]}")/deploy-fast-forward.sh"

repo_root=$(git rev-parse --show-toplevel)
cd "$repo_root"

# 1. Dirty-tree guard (untracked files are ignored), then the host config file and runtimes.
unexpected=()
while IFS= read -r line; do
  [ -n "$line" ] || continue
  unexpected+=("${line:3}")
done < <(git status --porcelain --untracked-files=no)
if [ "${#unexpected[@]}" -gt 0 ]; then
  echo "Refusing to deploy: unexpected modified files:" >&2
  printf '  %s\n' "${unexpected[@]}" >&2
  echo "Resolve them yourself; this script never stashes, resets or commits." >&2
  exit 1
fi

host_config="${repo_root}/${HOST_CONFIG}"
if [ ! -f "$host_config" ]; then
  echo "Refusing to deploy: host config file ${host_config} is missing." >&2
  echo "Copy host-config.example.env to ${HOST_CONFIG} and fill in this host's values;" \
    "see docs/agents/local-hosting.md." >&2
  exit 1
fi
line_no=0
host_keys=()
host_values=()
while IFS= read -r line || [ -n "$line" ]; do
  line_no=$((line_no + 1))
  # A file saved with Windows line endings ends each line with a carriage return.
  line=${line%$'\r'}
  case "$line" in "" | "#"*) continue ;; esac
  known=0
  for key in "${HOST_CONFIG_KEYS[@]}"; do
    case "$line" in "${key}="*) known=1 ;; esac
  done
  if [ "$known" -eq 0 ]; then
    echo "Refusing to deploy: ${host_config} line ${line_no} is not KEY=value with a known key" \
      "(${HOST_CONFIG_KEYS[*]})." >&2
    exit 1
  fi
  # An empty value leaves the variable unset.
  if [ -n "${line#*=}" ]; then
    host_keys+=("${line%%=*}")
    host_values+=("${line#*=}")
  fi
done <"$host_config"

# The job files run node and dotnet by full path: Homebrew's stable symlink, when on PATH.
for tool in node dotnet; do
  if ! command -v "$tool" >/dev/null; then
    echo "Refusing to deploy: ${tool} is not on PATH; the launchd job files run it by its" \
      "full path." >&2
    exit 1
  fi
done
node_bin=$(command -v node)
dotnet_bin=$(command -v dotnet)

# 2. Sets old_head and new_head.
fast_forward

# Whether paths differ between a base commit and the new HEAD.
changed() {
  local base=$1
  shift
  if [ "$base" = "$new_head" ]; then return 1; fi
  if ! git cat-file -e "${base}^{commit}" 2>/dev/null; then
    echo "Commit ${base} is not in this checkout: treating as changed"
    return 0
  fi
  ! git diff --quiet "$base" "$new_head" -- "$@"
}

# Compare with the last deployed commit: this deploy's own pull misses changes pulled
# beforehand (#141, #298).
log_dir="${HOME}/Library/Logs/FantasyFootballTracker"
build_record="${log_dir}/${BUILD_RECORD}"
built_head=""
if [ -f "$build_record" ]; then built_head=$(head -n 1 "$build_record"); fi

# 3. Web dependencies. The marker covers a lockfile revert after a failed deploy.
npm_ci_marker="${log_dir}/${NPM_CI_MARKER}"
if [ -z "$built_head" ] || [ -f "$npm_ci_marker" ] ||
  changed "$built_head" web/package-lock.json; then
  if [ "$dry_run" -eq 0 ]; then
    mkdir -p "$log_dir"
    : >"$npm_ci_marker"
  fi
  (cd web && run npm ci)
else
  echo "web/package-lock.json unchanged: skipping npm ci"
fi

uid=$(id -u)
agents_dir="${HOME}/Library/LaunchAgents"

xml_escape() {
  local value=$1
  value=${value//&/&amp;}
  value=${value//</&lt;}
  printf '%s' "${value//>/&gt;}"
}

# The host config values as plist dict entries, for the templates' @HOST_ENV@ line.
host_env=""
indent=$'\n    '
for ((i = 0; i < ${#host_keys[@]}; i++)); do
  host_env+="${host_env:+$indent}<key>$(xml_escape "${host_keys[i]}")</key>"
  host_env+="${indent}<string>$(xml_escape "${host_values[i]}")</string>"
done

# Replace a file with stdin atomically: write a temporary file in the same directory, then mv it.
# The temporary name does not end in .plist, so launchd never loads it.
write_atomically() {
  local file=$1 tmp
  tmp=$(mktemp "$(dirname "$file")/.$(basename "$file").XXXXXX") || return 1
  if cat >"$tmp" && mv -f "$tmp" "$file"; then return 0; fi
  rm -f "$tmp"
  return 1
}

# Each job file deploy replaces is kept here until exit, so a failed restart can put it back.
previous_jobs=""
if [ "$dry_run" -eq 0 ]; then
  previous_jobs=$(mktemp -d)
  trap 'rm -rf "$previous_jobs"' EXIT
fi

# Stop the deploy because a job file could not be written: name the file and the failed step.
job_write_failed() {
  echo "FAILED to write job file $1: could not $2." >&2
  exit 1
}

# Fill scripts/launchd/<role>.plist.in, as of the deployed commit, with this host's details and
# write it as the job's launchd file. Succeeds when the content changed, fails when it did not.
# A caller tests the result, which turns set -e off in here, so each step that can fail exits.
write_job() {
  local label=$1 role=$2 template="scripts/launchd/$2.plist.in" plist="${agents_dir}/$1.plist"
  local content state=changed
  content=$(git show "${new_head}:${template}") ||
    job_write_failed "$plist" "read ${template} at ${new_head:0:7}"
  content=${content//@LABEL@/$(xml_escape "$label")}
  content=${content//@CHECKOUT@/$(xml_escape "$repo_root")}
  content=${content//@NODE@/$(xml_escape "$node_bin")}
  content=${content//@DOTNET@/$(xml_escape "$dotnet_bin")}
  content=${content//@LOG@/$(xml_escape "${log_dir}/${role}.log")}
  content=${content//@HOST_ENV@/$host_env}
  if [ -f "$plist" ] && [ "$(cat "$plist")" = "$content" ]; then state=unchanged; fi
  if [ "$dry_run" -eq 1 ]; then
    echo "[dry-run] write ${plist} from ${template} (${state})"
  else
    mkdir -p "$agents_dir" || job_write_failed "$plist" "create ${agents_dir}"
    if [ -f "$plist" ]; then
      cp -p "$plist" "${previous_jobs}/${label}.plist" ||
        job_write_failed "$plist" "keep a copy of the previous job file"
    fi
    printf '%s\n' "$content" | write_atomically "$plist" || job_write_failed "$plist" "replace it"
    echo "Wrote ${plist} from ${template} (${state})"
  fi
  [ "$state" = "changed" ]
}

# Put back the job file this deploy replaced. Fails when there is none or it is the same file.
restore_job() {
  local previous="${previous_jobs}/$1.plist" plist="${agents_dir}/$1.plist"
  [ -f "$previous" ] && ! cmp -s "$previous" "$plist" && write_atomically "$plist" <"$previous"
}

# Rotate <log_dir>/<role>.log once it has reached LOG_MAX_MB: shift .1 to .2 and so on, dropping the
# oldest, then move the log to .1. launchd creates a new log when the job starts.
rotate_log() {
  local log="${log_dir}/$1.log" i
  if [ "$dry_run" -eq 1 ]; then
    echo "[dry-run] rotate ${log} if it has reached ${LOG_MAX_MB} MB, keeping ${LOG_KEEP} files"
    return 0
  fi
  if [ ! -f "$log" ] || (($(wc -c <"$log") < LOG_MAX_MB * 1024 * 1024)); then return 0; fi
  for ((i = LOG_KEEP - 1; i > 1; i--)); do
    if [ -f "${log}.$((i - 1))" ]; then run mv "${log}.$((i - 1))" "${log}.${i}"; fi
  done
  run mv "$log" "${log}.1"
}

# Restart a job by unregistering it, waiting until launchd has dropped it, then registering
# it again. Re-registering, unlike restarting in place, also clears a registration gone stale
# after a Homebrew node or dotnet upgrade (#124). The job's log rotates in between, when no
# process holds it open.
restart() {
  local label=$1 role=$2 target="gui/${uid}/$1" plist="${agents_dir}/$1.plist" i
  # A job that is not registered fails bootout; the wait below still confirms it is gone.
  run launchctl bootout "$target" || true
  if [ "$dry_run" -eq 1 ]; then
    echo "[dry-run] wait up to ${UNLOAD_TIMEOUT}s until launchctl print ${target} finds no job"
  else
    for i in $(seq 1 "$UNLOAD_TIMEOUT"); do
      if ! launchctl print "$target" >/dev/null 2>&1; then break; fi
      if [ "$i" -eq "$UNLOAD_TIMEOUT" ]; then
        if restore_job "$label"; then
          echo "FAILED ${label} still registered ${UNLOAD_TIMEOUT}s after bootout; restored its" \
            "previous job file, which launchd still has registered." >&2
        else
          echo "FAILED ${label} still registered ${UNLOAD_TIMEOUT}s after bootout." >&2
        fi
        echo "Check launchctl print ${target}, then re-run this script." >&2
        exit 1
      fi
      sleep 1
    done
  fi
  rotate_log "$role"
  if run launchctl bootstrap "gui/${uid}" "$plist"; then return 0; fi
  if restore_job "$label" && run launchctl bootstrap "gui/${uid}" "$plist"; then
    echo "FAILED to register ${label} from ${plist}; restored its previous job file and" \
      "registered that, so ${label} is still serving from it. Fix scripts/launchd/${role}.plist.in," \
      "then re-run this script." >&2
  else
    echo "FAILED to register ${label} from ${plist}; the job is not running." >&2
  fi
  exit 1
}

# Print one top-level field ("state", "last exit code", ...) of a launchctl print dump: a
# "key = value" line one brace level deep, whatever its spacing. Nested blocks are not read.
print_field() {
  local dump=$1 key=$2 line depth=0 opens='\{[[:space:]]*$' closes='^[[:space:]]*\}'
  local field="^[[:space:]]*${key}[[:space:]]*=[[:space:]]*(.*[^[:space:]])[[:space:]]*$"
  while IFS= read -r line; do
    if [ "$depth" -eq 1 ] && [[ $line =~ $field ]]; then
      echo "${BASH_REMATCH[1]}"
      return 0
    fi
    if [[ $line =~ $opens ]]; then depth=$((depth + 1)); fi
    if [[ $line =~ $closes ]]; then depth=$((depth - 1)); fi
  done <<<"$dump"
  return 1
}

# Read a job's launchctl print dump into job_dump, and its condition into job_condition: running;
# stale, the registration a Homebrew node or dotnet upgrade leaves (#124); stopped; unregistered;
# or unknown, when the dump has no state field (warned once per deploy). Read-only, so dry runs
# check too.
format_warned=0
read_job() {
  local target="gui/${uid}/$1" state properties
  job_condition=unregistered
  job_dump=$(launchctl print "$target" 2>/dev/null) || return 0
  state=$(print_field "$job_dump" "state") || state=""
  properties=$(print_field "$job_dump" "properties") || properties=""
  if [[ $properties == *"needs LWCR update"* || $state == "spawn failed" ]]; then
    job_condition=stale
  elif [ "$state" = "running" ]; then
    job_condition=running
  elif [ -n "$state" ]; then
    job_condition=stopped
  else
    job_condition=unknown
    if [ "$format_warned" -eq 0 ]; then
      format_warned=1
      echo "WARNING: launchctl print ${target} shows no top-level state field; its format may" \
        "have changed. Treating $1 as not running." >&2
    fi
  fi
}

# 4. Backend build.
needs_api_build=0
if [ -z "$built_head" ] || changed "$built_head" "${BACKEND_PATHS[@]}"; then needs_api_build=1; fi
if [ "$needs_api_build" -eq 1 ]; then run dotnet build FantasyFootball.Api; fi

# 5. Web build, before any restart: a failed build stops here, and the running web job keeps
# serving the old build. An empty VITE_API_BASE keeps /api same-origin, through the proxy.
(cd web && run env VITE_API_BASE= npm run build)

# 6. Job files.
api_job_changed=0
if write_job "$API_LABEL" api; then api_job_changed=1; fi
# The web job restarts on every deploy, so whether its file changed doesn't matter.
write_job "$WEB_LABEL" web || true
# launchd does not create a job's log directory.
run mkdir -p "$log_dir"

# 7. API restart. Its launchd state is checked first, so a deploy with no changes still brings
# back an API job that a runtime upgrade broke.
read_job "$API_LABEL"
api_condition=$job_condition
if [ "$needs_api_build" -eq 1 ]; then
  restart "$API_LABEL" api
elif [ "$api_job_changed" -eq 1 ]; then
  echo "API job file changed: restarting the API without a build"
  restart "$API_LABEL" api
elif [ "$api_condition" != "running" ]; then
  echo "API job is unhealthy: restarting the API without a build"
  restart "$API_LABEL" api
else
  echo "No backend or API job file changes and the API job is healthy: skipping API build and" \
    "restart"
fi

# 8. Web restart.
restart "$WEB_LABEL" web

# 9. Smoke check.
if [ "$dry_run" -eq 1 ]; then
  echo "[dry-run] smoke check ${BASE_URL}/, a hashed asset it references and ${BASE_URL}${API_ROUTE}"
  exit 0
fi

# Explain why a job failed its smoke check: launchd state, last exit, log tail and the fix.
diagnose() {
  local label=$1 target="gui/${uid}/$1" plist="${agents_dir}/$1.plist" key value out err path
  local logs=()
  echo "Diagnostics for ${label} (launchctl print ${target}):"
  read_job "$label"
  if [ "$job_condition" = "unregistered" ]; then
    echo "  state: not registered (launchctl print found no job)"
    echo "Likely fix: re-run scripts/deploy-local.sh to register it from ${plist}."
    return 0
  fi
  for key in "state" "last exit code" "properties"; do
    value=$(print_field "$job_dump" "$key") || value="(not reported)"
    echo "  ${key} = ${value}"
  done
  out=$(print_field "$job_dump" "stdout path") || out=""
  err=$(print_field "$job_dump" "stderr path") || err=""
  # /dev/null is not a regular file, so a job logging there has no log to show.
  for path in "$out" "$err"; do
    if [ -f "$path" ] && [ "$path" != "${logs[0]-}" ]; then logs+=("$path"); fi
  done
  if [ "${#logs[@]}" -eq 0 ]; then echo "  log: no log file (stdout path = ${out:-not set})"; fi
  for path in ${logs[@]+"${logs[@]}"}; do
    echo "  log: last 20 lines of ${path}:"
    tail -n 20 "$path" | sed 's/^/    /'
  done
  case "$job_condition" in
    stale)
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
# The built page references hashed files under /assets/; the dev server's page does not.
page=$(curl -fsS "${BASE_URL}/") || page=""
asset_pattern='(/assets/[^"'"'"'[:space:]>]+)'
if ! [[ $page =~ $asset_pattern ]]; then
  echo "FAILED ${BASE_URL}/ references no hashed asset under /assets/; is it serving the build?" >&2
  diagnose "$WEB_LABEL" >&2
  exit 1
fi
check "${BASE_URL}${BASH_REMATCH[1]}" "$WEB_LABEL"
# The web job proxies /api, so once the site answers a failing health check points at the API.
check "${BASE_URL}${API_ROUTE}" "$API_LABEL"
# Record the commit only now, once the API is restarted and answering: a deploy that fails after
# its build must build and restart again next time.
mkdir -p "$log_dir"
echo "$new_head" | write_atomically "$build_record"
rm -f "$npm_ci_marker"
echo "Deployed ${new_head:0:7}"
