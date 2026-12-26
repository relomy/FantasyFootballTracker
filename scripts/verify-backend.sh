#!/bin/sh
# Shared local/CI backend checks. Run with: sh scripts/verify-backend.sh
set -eu

CDPATH= cd "$(dirname "$0")/.."

# Per-test hang bound for every test step (see docs/TESTING.md#backend-correctness-checks).
HANG_TIMEOUT=2m

# VERIFY_BASE_REF names the ratchet's base commit where no origin/main exists (a remote-less
# clone, such as an agent sandbox). Unset, the ratchet uses its merge-base with origin/main.
VERIFY_BASE_REF=${VERIFY_BASE_REF:-}
if [ -z "$VERIFY_BASE_REF" ] && ! git rev-parse --verify --quiet origin/main >/dev/null; then
    printf '%s\n' 'Backend verification requires origin/main; run git fetch origin first, or set VERIFY_BASE_REF.' >&2
    exit 1
fi

run_step() {
    step_name=$1
    shift
    printf '\n== %s\n' "$step_name"
    if "$@"; then
        return 0
    else
        step_status=$?
        printf '\nBackend verification FAILED at: %s\n' "$step_name" >&2
        return "$step_status"
    fi
}

# Restore is where NuGet audits (NuGetAudit.props). --force, because a restore with nothing to do
# skips the audit; an empty HTTP cache, because NuGet otherwise reuses advisory data for 30 minutes,
# even with --no-http-cache, and an unreachable audit source would look clean.
NUGET_HTTP_CACHE_PATH=$(mktemp -d)
export NUGET_HTTP_CACHE_PATH
trap 'rm -rf "$NUGET_HTTP_CACHE_PATH"' EXIT

run_step 'SDK selected by global.json' dotnet --version
run_step 'Restore dependencies' dotnet restore FantasyFootballTracker.sln --force
run_step 'Restore complexity tooling' \
    dotnet restore .github/ComplexityRatchet.Tests/ComplexityRatchet.Tests.csproj --force
# A file-based script is in no solution, so it is restored and built by name.
for script in scripts/*.cs; do
    run_step "Restore $script" dotnet restore "$script" --force
done
run_step 'Restore tools' dotnet tool restore
run_step 'Build' dotnet build FantasyFootballTracker.sln --no-restore --configuration Release
run_step 'Complexity floor (cyclomatic complexity <= 20)' \
    dotnet build FantasyFootballTracker.sln --no-restore --configuration Release -warnaserror:S1541
# No solution step above compiles the file-based scripts.
for script in scripts/*.cs; do
    run_step "Build $script" dotnet build "$script" --configuration Release
done
run_step 'Test' dotnet test FantasyFootballTracker.sln --no-build --configuration Release \
    --blame-hang-timeout "$HANG_TIMEOUT"
run_step 'Complexity ratchet unit tests' \
    dotnet test .github/ComplexityRatchet.Tests/ComplexityRatchet.Tests.csproj --configuration Release \
    --blame-hang-timeout "$HANG_TIMEOUT"
if [ -n "$VERIFY_BASE_REF" ]; then
    run_step 'Complexity ratchet (touched code)' \
        dotnet run --project .github/ComplexityRatchet --configuration Release -- --base "$VERIFY_BASE_REF"
else
    run_step 'Complexity ratchet (touched code)' \
        dotnet run --project .github/ComplexityRatchet --configuration Release
fi
run_step 'Format check' dotnet csharpier check .

printf '\nBackend verification passed: all steps ran.\n'
