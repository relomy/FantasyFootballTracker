Before committing web changes, run `npm run verify` in `web/`; CI's Frontend job runs the same command.

## Agent skills

### Issue tracker

Issues live as GitHub issues on `relomy/FantasyFootballTracker`, via the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

Default vocabulary: `needs-triage`, `needs-info`, `ready-for-agent`, `ready-for-human`, `wontfix`. See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` + `docs/adr/` at repo root. See `docs/agents/domain.md`.

### Code review

Reviewers apply the judgement rules in `CODING_STANDARDS.md` to every diff.

### No .NET SDK in the sandbox

Some sessions can't run `dotnet` at all — blocks CSharpier and both complexity gates. See `docs/agents/dotnet-sandbox.md`.

### Live checkout

To deploy, or before touching the primary clone that launchd serves, read `docs/agents/local-hosting.md` and run `scripts/deploy-local.sh`.

### Token budget

Keep maintained text files within the shared token budget; see `docs/TESTING.md#token-budget` for the policy and checks.

### Browser checks

Before merging a UI PR, also run `npm run e2e` in `web/`: Playwright specs against mock data, no
credentials or backend. It is not part of `npm run verify` (no CI job; it needs Chromium). See
`docs/TESTING.md#browser-checks`.

### PR screenshots

A UI PR's body must have a `## Screenshots` section. After the PR exists, run
`npm run pr:screens -- <pr-number> --edit` in `web/`; it captures mock-data views and publishes
them to the `pr-screenshots` branch (`gh` needs unsandboxed access). Details in the `run-ui`
skill.

### UI screenshots

To run the web UI and capture screenshots, use the `run-ui` skill: `.agents/skills/run-ui/SKILL.md`.
