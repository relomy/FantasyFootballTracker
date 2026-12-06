---
name: run-ui
description: Run the web UI in a real browser. Use to check a UI change before merging (`npm run e2e`, mock data, no credentials), capture screenshots, or add the required Screenshots section to a UI PR (`npm run pr:screens`).
---

# Run the UI: browser checks and screenshots

Once per machine: `cd web && npm ci && npx playwright install chromium`.

## Pre-merge check for UI PRs (no API, no credentials)

`cd web && npm run e2e`. It starts the mock-data UI itself (port 5174), runs the Playwright specs
at 390px and 1440px in light and dark, and exits non-zero on any failure. It is not part of
`npm run verify`; run both before merging. Details and fixture rules: `docs/TESTING.md#browser-checks`.
Extend `web/e2e/` when the change adds UI, and break the new behaviour once to see its spec fail.

## Screenshots in the PR (required for UI PRs)

A UI PR's body has a `## Screenshots` section. The repo is private and GitHub's API cannot upload
attachments, so images live on the orphan branch `pr-screenshots` under `pr-<number>/`, and the
body embeds `![caption](https://github.com/<owner>/<repo>/blob/pr-screenshots/pr-<n>/<file>.png?raw=true)`.
The feature branch and main get no PNGs. Synthetic mock data only, never real data.

After opening the PR: `cd web && npm run pr:screens -- <pr-number> [/extra/route ...] --edit`.
It captures My team, Market, Players and Player detail at 390px and 1440px, light and dark, plus
the same four views of each extra route; pushes them through a temporary worktree (your checkout
never switches; an existing `pr-screenshots` branch is reused, a rejected push is fetched,
rebased and retried, never forced); and replaces the body's Screenshots section with `gh pr edit`.
Without `--edit` it prints the Markdown; `--dry-run` captures and pushes nothing. `gh` needs
unsandboxed access. Pass routes for the screens the PR changes, for example `/player?playerId=m-202`.
Re-run it after changing the UI. Look at the images before handing off.

## Screenshots, local

Mock data, one command: `cd web && npm run capture:ui -- --mock`.

Real data: start only what is not already up; stop only what you started.

1. API: `curl -s -o /dev/null -w '%{http_code}' localhost:5231/api/leagues` (any HTTP code means up). If down, from the repo root run `dotnet run --project FantasyFootball.Api` in the background and wait for :5231.
2. Vite: check `localhost:5173`. If down, `cd web && npm run dev` in the background. It proxies `/api` to :5231, so no `.env.local`.
3. `cd web && npm run capture:ui`. Env: `BASE_URL` (default `http://localhost:5173`).
4. Stop the API and Vite only if step 1 or 2 started them.

Both write PNGs to `OUT_DIR` (default `web/ui-captures/<date>`, gitignored). Done when the script prints the saved file list and exits 0; a failed step prints `FAIL` and exits 1. Read the PNGs to verify.

For before/after, run once on the base commit and once on your change with distinct `OUT_DIR`s.

Theme lives in localStorage key `fft-theme`, default dark. The script sets it per run (light and dark shots).
