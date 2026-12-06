#!/bin/sh
# Fail when a tracked text file holds a real-looking long numeric ID: a run of 15-20 digits, the
# shape of Sleeper user and league IDs. Fake fixture IDs are allowed: 19 digits, a 1, fifteen
# zeros and three more digits. Use those in tests and docs.
# Lockfiles and binaries are skipped. Short IDs (ESPN league IDs are 6 digits) and names cannot be
# caught by this rule. Checks every tracked file of the current Git repository.
set -u

repo_root=$(git rev-parse --show-toplevel 2>/dev/null) || {
  echo "Run this checker from inside a Git repository." >&2
  exit 2
}
cd "$repo_root" || exit 2

# -I skips binaries; -o prints only each match, as path:line:digits.
hits=$(git grep -nIoE '[0-9]{15,}' -- . \
  ':!*package-lock.json' ':!*pnpm-lock.yaml' ':!*yarn.lock' ':!*Cargo.lock' ':!*Gemfile.lock' \
  ':!*composer.lock' ':!*uv.lock' ':!*packages.lock.json')

# The fake prefix is a 1 and 15 zeros, spelled in pieces so this file holds no long digit run.
printf '%s\n' "$hits" | awk -F: -v fake_prefix="1""0000000""00000000" '
  NF >= 3 {
    id = $NF
    if (length(id) > 20 || (length(id) == 19 && substr(id, 1, 16) == fake_prefix)) next
    printf "%s:%s: real-looking long ID %s; use a fake ID (see docs/TESTING.md#long-ids).\n", $1, $2, id
    bad = 1
  }
  END { exit bad }
' >&2
