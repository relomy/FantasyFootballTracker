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

# Stopgap until software_factory #1033 is fixed, then remove: in the factory's model sandbox,
# parallel MSBuild nodes need /tmp and hang with no output. VERIFY_SINGLE_NODE=1 adds single-node
# flags to the restore, build, test and dotnet run steps, and the ratchet's own build. Unset, the commands are unchanged (CI).
NODE_FLAGS=
if [ "${VERIFY_SINGLE_NODE:-}" = 1 ]; then
    NODE_FLAGS='-m:1 -nodeReuse:false -p:UseSharedCompilation=false'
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

run_step 'SDK selected by global.json' dotnet --version
run_step 'Restore dependencies' dotnet restore FantasyFootballTracker.sln $NODE_FLAGS
run_step 'Restore tools' dotnet tool restore
run_step 'Build' dotnet build FantasyFootballTracker.sln --no-restore --configuration Release $NODE_FLAGS
run_step 'Complexity floor (cyclomatic complexity <= 20)' \
    dotnet build FantasyFootballTracker.sln --no-restore --configuration Release -warnaserror:S1541 $NODE_FLAGS
run_step 'Test' dotnet test FantasyFootballTracker.sln --no-build --configuration Release \
    --blame-hang-timeout "$HANG_TIMEOUT" $NODE_FLAGS
run_step 'Complexity ratchet unit tests' \
    dotnet test .github/ComplexityRatchet.Tests/ComplexityRatchet.Tests.csproj --configuration Release \
    --blame-hang-timeout "$HANG_TIMEOUT" $NODE_FLAGS
if [ -n "$VERIFY_BASE_REF" ]; then
    run_step 'Complexity ratchet (touched code)' \
        dotnet run --project .github/ComplexityRatchet --configuration Release $NODE_FLAGS -- --base "$VERIFY_BASE_REF"
else
    run_step 'Complexity ratchet (touched code)' \
        dotnet run --project .github/ComplexityRatchet --configuration Release $NODE_FLAGS
fi
run_step 'Format check' dotnet csharpier check .

printf '\nBackend verification passed: all steps ran.\n'
