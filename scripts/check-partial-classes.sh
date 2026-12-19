#!/bin/sh
# Fail when production C# (FantasyFootball.* projects, not tests) declares a partial type. Hand-written
# classes are not split across files to dodge the token budget: extract a collaborator instead.
# Allowed: a file using a source generator that needs partial ([GeneratedRegex], [LoggerMessage],
# [LibraryImport], [JsonSerializable]), Program.cs
# (WebApplicationFactory<Program>), and the baseline below, which may only shrink: a baseline file
# that no longer holds a partial type must be removed from it.
set -u

repo_root=$(git rev-parse --show-toplevel 2>/dev/null) || {
  echo "Run this checker from inside a Git repository." >&2
  exit 2
}
cd "$repo_root" || exit 2

baseline='
FantasyFootball.Infrastructure/Providers/ESPN/EspnApiClient.cs
FantasyFootball.Infrastructure/Providers/ESPN/EspnApiClient.PlayerPool.cs
FantasyFootball.Infrastructure/Providers/ESPN/EspnProvider.cs
FantasyFootball.Infrastructure/Providers/ESPN/EspnProvider.Activity.cs
'
pattern='\bpartial[[:space:]]+((sealed|static|abstract|readonly|ref|unsafe)[[:space:]]+)*(class|record|struct|interface)\b'

status=0
for file in $(git ls-files -- 'FantasyFootball.*/*.cs' | grep -v '/obj/'); do
  [ -f "$file" ] || continue
  holds=$(grep -vE '^[[:space:]]*//' "$file" | grep -cE "$pattern")
  in_baseline=$(printf '%s' "$baseline" | grep -cxF "$file")
  if [ "$in_baseline" -gt 0 ]; then
    if [ "$holds" -eq 0 ]; then
      echo "$file: no longer holds a partial type; remove it from the baseline in scripts/check-partial-classes.sh." >&2
      status=1
    fi
    continue
  fi
  [ "$holds" -gt 0 ] || continue
  case "$file" in */Program.cs) continue ;; esac
  grep -qE '\[(GeneratedRegex|LoggerMessage|LibraryImport|JsonSerializable)' "$file" && continue
  line=$(grep -nE "^[[:space:]]*[^/[:space:]].*$pattern" "$file" | head -1 | cut -d: -f1)
  echo "$file:$line: partial type hides which files read private state; extract a collaborator (own class, constructor, seam)." >&2
  status=1
done
exit "$status"
