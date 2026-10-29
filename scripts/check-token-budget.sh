#!/bin/sh
# Check maintained text files against the repository's uniform token estimate.
# No arguments checks staged index blobs; paths check working-tree files; --tracked
# checks every tracked working-tree file for CI.
set -u

LIMIT=5000
MAX_BYTES=$((LIMIT * 4))
repo_root=$(git rev-parse --show-toplevel 2>/dev/null) || {
  echo "Run this checker from inside a Git repository." >&2
  exit 2
}
cd "$repo_root" || exit 2

mode=paths
check_one=0
if [ "$#" -eq 0 ]; then
  mode=staged
elif [ "$1" = "--check-path-staged" ] || [ "$1" = "--check-path-tracked" ]; then
  if [ "$#" -ne 2 ]; then
    echo "Usage: check-token-budget.sh --check-path-staged|--check-path-tracked repo-relative-path" >&2
    exit 2
  fi
  mode=${1#--check-path-}
  check_one=1
  shift
elif [ "$1" = "--tracked" ]; then
  if [ "$#" -ne 1 ]; then
    echo "Usage: check-token-budget.sh [--tracked | repo-relative-path ...]" >&2
    exit 2
  fi
  mode=tracked
  set --
fi

if { [ "$mode" = staged ] || [ "$mode" = tracked ]; } && [ "$check_one" -eq 0 ]; then
  paths_file=${TMPDIR:-/tmp}/token-budget-paths-$$
  (umask 077 && : > "$paths_file") || exit 2
  trap 'rm -f "$paths_file"' 0 HUP INT TERM
  if [ "$mode" = staged ]; then
    git diff --cached --name-only -z --diff-filter=ACMR \
      --find-renames --find-copies --find-copies-harder > "$paths_file" || exit 2
  else
    git ls-files -z > "$paths_file" || exit 2
  fi
fi

is_lockfile() {
  case $1 in
    */package-lock.json | package-lock.json | */npm-shrinkwrap.json | npm-shrinkwrap.json | \
    */yarn.lock | yarn.lock | */pnpm-lock.yaml | pnpm-lock.yaml | \
    */pnpm-lock.yml | pnpm-lock.yml | */bun.lock | bun.lock | */bun.lockb | bun.lockb | \
    */Cargo.lock | Cargo.lock | */Gemfile.lock | Gemfile.lock | */composer.lock | composer.lock | \
    */Pipfile.lock | Pipfile.lock | */poetry.lock | poetry.lock | */uv.lock | uv.lock | \
    */packages.lock.json | packages.lock.json | *.lock | *.lock.json)
      return 0
      ;;
    *) return 1 ;;
  esac
}

is_generated() {
  if [ "$mode" = staged ]; then
    attribute=$(git check-attr --cached linguist-generated -- "$1") || return 1
  else
    attribute=$(git check-attr linguist-generated -- "$1") || return 1
  fi
  case $attribute in *': linguist-generated: set' | *': linguist-generated: true') return 0 ;; esac
  return 1
}

is_binary_staged() {
  empty_tree=$(git hash-object -t tree /dev/null) || return 1
  stat=$(git diff --cached --numstat "$empty_tree" -- "$1" 2>/dev/null) || return 1
  case $stat in -*\ *) return 0 ;; esac
  return 1
}

failed=0
check_path() {
  path=$1
  is_lockfile "$path" && return 0
  is_generated "$path" && return 0

  if [ "$mode" = staged ]; then
    bytes=$(git cat-file -s ":$path" 2>/dev/null) || return 0
    [ "$bytes" -gt "$MAX_BYTES" ] || return 0
    is_binary_staged "$path" && return 0
  else
    [ -f "$path" ] && [ ! -L "$path" ] || return 0
    bytes=$(wc -c < "$path" | tr -d '[:space:]') || return 0
    [ "$bytes" -gt "$MAX_BYTES" ] || return 0
    case $(git diff --no-index --numstat -- /dev/null "$path" 2>/dev/null || :) in
      -*\ *) return 0 ;;
    esac
  fi

  tokens=$(((bytes + 3) / 4))
  echo "$path: estimated $tokens tokens, limit $LIMIT, over by $((tokens - LIMIT))" >&2
  failed=1
}

if { [ "$mode" = staged ] || [ "$mode" = tracked ]; } && [ "$check_one" -eq 0 ]; then
  [ -s "$paths_file" ] || exit 0
  xargs -0 -n 1 "$0" "--check-path-$mode" < "$paths_file"
  status=$?
  [ "$status" -ne 123 ] || exit 1
  exit "$status"
elif [ "$check_one" -eq 1 ]; then
  check_path "$1"
else
  for path do
    check_path "$path"
  done
fi

exit "$failed"
