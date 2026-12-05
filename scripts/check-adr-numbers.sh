#!/bin/sh
# Fail when two files in docs/adr/ share a numeric prefix, such as two 0003-*.md files.
# Leading zeros are ignored, so 3-foo.md and 0003-bar.md also collide.
set -u

repo_root=$(git rev-parse --show-toplevel 2>/dev/null) || {
  echo "Run this checker from inside a Git repository." >&2
  exit 2
}
cd "$repo_root" || exit 2

prefixes=$(ls docs/adr | sed -n 's/^0*\([0-9][0-9]*\)-.*/\1/p' | sort | uniq -d)
[ -n "$prefixes" ] || exit 0

for prefix in $prefixes; do
  echo "docs/adr: ADR number $prefix is used by more than one file:" >&2
  ls docs/adr | sed -n "s|^0*$prefix-.*|docs/adr/&|p" >&2
done
exit 1
