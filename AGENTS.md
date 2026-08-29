## Agent skills

### Issue tracker

Issues live as GitHub issues on `relomy/FantasyFootballTracker`, via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default vocabulary: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `CONTEXT.md` + `docs/adr/` at repo root. See `docs/agents/domain.md`.

### No .NET SDK in the sandbox

Some agent sessions can't run `dotnet` at all (no SDK, no Docker, no network path to install one).
This blocks CSharpier and both backend complexity gates locally. See `docs/agents/dotnet-sandbox.md`
for the GitHub Actions round-trip workaround and its limits.
