#!/usr/bin/env bash
# Remove one learned ESPN crosswalk entry from the sidecar, keeping a timestamped backup.
# See docs/agents/local-hosting.md. Run `scripts/xwalk-remove.sh --help` for details.
set -euo pipefail

API_LABEL="com.relomy.fantasyfootball-api"
# Where the API keeps the learned crosswalk: <ContentRoot>/data/espn/espn-xwalk.json.
SIDECAR_REL_PATH="FantasyFootball.Api/data/espn/espn-xwalk.json"

usage() {
  cat <<USAGE
Usage: scripts/xwalk-remove.sh <espnId> [path]

Removes the key <espnId> from the learned ESPN crosswalk sidecar.
path defaults to <repo root>/${SIDECAR_REL_PATH}.

Steps:
  1. Refuse if the file is missing, is not a JSON object, or lacks the key.
  2. Refuse if the path is an API data sidecar and launchd has ${API_LABEL}
     loaded: the API caches the sidecar in memory and rewrites it whole on the
     next learned mapping, which would undo the edit. Stop it first:
       launchctl bootout gui/\$(id -u)/${API_LABEL}
     and start it again afterwards:
       launchctl bootstrap gui/\$(id -u) ~/Library/LaunchAgents/${API_LABEL}.plist
  3. Copy the file to <path>.bak-<timestamp> next to it.
  4. Write the file without the key, then check it is a JSON object without the
     key; on failure, restore the backup and exit non-zero.
  5. Print the removed entry and the backup path.

Needs jq.
USAGE
}

fail() {
  echo "xwalk-remove: $*" >&2
  exit 1
}

positional=()
for arg in "$@"; do
  case "$arg" in
    --help | -h)
      usage
      exit 0
      ;;
    -[0-9]*) positional+=("$arg") ;; # defense ids are negative, e.g. -16023
    -?*)
      echo "Unknown argument: $arg" >&2
      usage >&2
      exit 2
      ;;
    *) positional+=("$arg") ;;
  esac
done
if [ "${#positional[@]}" -lt 1 ] || [ "${#positional[@]}" -gt 2 ]; then
  usage >&2
  exit 2
fi

espn_id=${positional[0]}
if [ "${#positional[@]}" -eq 2 ]; then
  path=${positional[1]}
else
  path="$(git rev-parse --show-toplevel)/${SIDECAR_REL_PATH}"
fi

command -v jq >/dev/null || fail "jq is required"
[[ $espn_id =~ ^-?[0-9]+$ ]] || fail "ESPN id must be an integer, got '$espn_id'"
[ -f "$path" ] || fail "no such file: $path"
jq -e 'type == "object"' "$path" >/dev/null 2>&1 || fail "not a JSON object: $path"
jq -e --arg k "$espn_id" 'has($k)' "$path" >/dev/null || fail "key $espn_id not found in $path"

# 2. A running API would serve the entry from memory and write it back.
abs_path="$(cd "$(dirname "$path")" && pwd -P)/$(basename "$path")"
case "$abs_path" in
  */"$SIDECAR_REL_PATH")
    if launchctl print "gui/$(id -u)/${API_LABEL}" >/dev/null 2>&1; then
      fail "${API_LABEL} is loaded; stop it first (see --help)"
    fi
    ;;
esac

# 3. Backup.
value=$(jq -r --arg k "$espn_id" '.[$k]' "$path")
stamp="${path}.bak-$(date +%Y%m%dT%H%M%S)"
backup=$stamp
n=1
while [ -e "$backup" ]; do
  backup="${stamp}-${n}"
  n=$((n + 1))
done
cp -p "$path" "$backup"

# 4. Edit through a temp copy (cp -p keeps the file mode), then verify.
tmp=$(mktemp "${path}.tmp.XXXXXX")
trap 'rm -f "$tmp"' EXIT
cp -p "$path" "$tmp"
jq --arg k "$espn_id" 'del(.[$k])' "$path" > "$tmp"
mv "$tmp" "$path"
if ! jq -e --arg k "$espn_id" 'type == "object" and (has($k) | not)' "$path" >/dev/null 2>&1; then
  cp -p "$backup" "$path"
  fail "edit did not verify; restored $path from $backup"
fi

# 5. Report.
echo "Removed ${espn_id} -> ${value} from ${path}"
echo "Backup: ${backup}"
echo "Entries left: $(jq 'length' "$path")"
