---
name: run-ui
description: Run the web UI in a real browser. Use to check a UI change before merging (`npm run e2e`, mock data, no credentials), capture screenshots, or add the required Screenshots section to a UI PR (`npm run pr:screens`).
---

# Run the UI: browser checks and screenshots

Once per machine: `cd web && npm ci && npx playwright install chromium`. All commands run in `web/`.
The contract (what the specs assert, mock-data mode, fixture rules) is in
`docs/TESTING.md#browser-checks`.

## Before merging a UI PR

Run `npm run verify` and `npm run e2e`. `e2e` starts the mock-data UI itself, needs no API or
credentials, and exits non-zero on any failure. `verify` does not include it.

When the PR adds or changes UI, extend `web/e2e/` and the fixtures in the same diff, then break the
new behaviour once and watch its spec fail.

## Screenshots in the PR (required for UI PRs)

A UI PR's body has a `## Screenshots` section. The repo is private and GitHub's API cannot upload
attachments, so images live on the orphan branch `pr-screenshots` under `pr-<number>/`, and the
body embeds `![caption](https://github.com/<owner>/<repo>/blob/pr-screenshots/pr-<n>/<file>.png?raw=true)`.
The feature branch and main get no PNGs. Mock data only, never real data.

After opening the PR: `npm run pr:screens -- <pr-number> [/extra/route ...] --edit`.

- It captures My team, Market, Players and Player detail (phone and desktop, light and dark), plus
  the same four views of each extra route. Add routes only for screens the PR changes that those
  four do not show.
- It pushes through a temporary worktree, so your checkout never switches. An existing
  `pr-screenshots` branch is reused; a rejected push is fetched, rebased and retried, never forced.
- `--edit` replaces the body's Screenshots section with `gh pr edit` (`gh` needs unsandboxed
  access). Without it the script prints the Markdown; `--dry-run` captures and pushes nothing, and
  cannot be combined with `--edit`.
- Re-run it after changing the UI, and look at the images before handing off.

## Screenshots, local

Mock data, one command: `npm run capture:ui -- --mock`. For a manual look, `npm run dev:mock`.

Real data: start only what is not already up; stop only what you started.

1. API: `curl -s -o /dev/null -w '%{http_code}' localhost:5231/api/leagues` (any HTTP code means up). If down, from the repo root run `dotnet run --project FantasyFootball.Api` in the background and wait for :5231.
2. Vite: check `localhost:5173`. If down, `npm run dev` in the background. It proxies `/api` to :5231, so no `.env.local`.
3. `npm run capture:ui`. Env: `BASE_URL` (default `http://localhost:5173`).
4. Stop the API and Vite only if step 1 or 2 started them.

Both write PNGs to `OUT_DIR` (default `web/ui-captures/<date>`, gitignored). Done when the script prints the saved file list and exits 0; a failed step prints `FAIL` and exits 1. Read the PNGs to verify.

For before/after, run once on the base commit and once on your change with distinct `OUT_DIR`s.

Theme lives in localStorage key `fft-theme`, default system. The scripts set it per run (light and dark shots).
