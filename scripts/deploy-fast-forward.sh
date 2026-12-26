# shellcheck shell=bash disable=SC2034,SC2154
# Step 2 of scripts/deploy-local.sh, which sources this file and sets dry_run.

# Refuse unless an installed SDK satisfies a commit's global.json. dotnet applies rollForward
# itself: ask it from a temporary directory holding only that file. A commit without one is fine.
require_sdk() {
  local commit=$1 dir required output status=0
  git cat-file -e "${commit}:global.json" 2>/dev/null || return 0
  dir=$(mktemp -d)
  git show "${commit}:global.json" >"${dir}/global.json"
  output=$(cd "$dir" && dotnet --version 2>&1) || status=$?
  required=$(sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "${dir}/global.json" | head -n 1)
  rm -rf "$dir"
  if [ "$status" -eq 0 ]; then return 0; fi
  {
    echo "Refusing to deploy: no installed .NET SDK satisfies the incoming global.json," \
      "which requires ${required}."
    # dotnet's own text for a missing SDK repeats this and names the deleted copy.
    if [[ $output != *"A compatible .NET SDK was not found"* ]]; then
      echo "dotnet --version said:"
      printf '%s\n' "$output" | sed 's/^/  /'
    fi
    echo "SDKs installed for ${dotnet_bin}:"
    dotnet --list-sdks | sed 's/^/  /'
    # A private download directory: other accounts must not be able to swap what root installs.
    local file="dotnet-sdk-${required}-osx-arm64.pkg" pkg
    pkg="\"\$d/${file}\""
    local signer="Developer ID Installer: Microsoft Corporation (UBF8T346G9)"
    echo "Install it on this host (macOS arm64), then re-run this script. Paste all of these lines;"
    echo "they install only a package signed by ${signer}:"
    echo "  d=\$(mktemp -d) &&"
    echo "  curl -fLo ${pkg} https://builds.dotnet.microsoft.com/dotnet/Sdk/${required}/${file} &&"
    echo "  pkgutil --check-signature ${pkg} &&"
    echo "  pkgutil --check-signature ${pkg} | grep -F '${signer}' &&"
    echo "  sudo installer -pkg ${pkg} -target /"
  } >&2
  exit 1
}

# Fetch (not on a dry run), check the upstream commit's SDK pin, then fast-forward to exactly the
# commit checked. Sets old_head and new_head.
fast_forward() {
  old_head=$(git rev-parse HEAD)
  if [ "$dry_run" -eq 0 ]; then git fetch --quiet; fi
  new_head=$(git rev-parse '@{u}')
  require_sdk "$new_head"
  if [ "$dry_run" -eq 1 ]; then
    echo "[dry-run] git merge --ff-only (comparing ${old_head:0:7} with upstream ${new_head:0:7})"
  else
    git merge --ff-only "$new_head"
    new_head=$(git rev-parse HEAD)
  fi
}
