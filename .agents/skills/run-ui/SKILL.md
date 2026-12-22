---
name: run-ui
description: Run the web UI in a real browser. Use to check a UI change before merging (`npm run e2e`, mock data, no credentials), capture screenshots, or show a UI PR's screenshots (factory Review block, or `## Screenshots` via `npm run pr:screens`).
---

# Run the UI: browser checks and screenshots

Once per machine: `cd web && npm ci && npx playwright install chromium`. All commands run in `web/`.
The contract (what the specs assert, mock-data mode, fixture rules) is in
`docs/TESTING.md#browser-checks`.

## Before merging a UI PR

Run `npm run verify` and `npm run e2e`. `e2e` starts the mock-data UI itself and needs no API or
credentials.

When the PR adds or changes UI, extend `web/e2e/` and the fixtures in the same diff (rules for both,
and for proving a spec can fail: `docs/TESTING.md#browser-checks`).

## Screenshots in the PR (required for UI PRs)

Which section holds them depends on who opens the PR:

- **Factory PR:** the coordinator's Review screenshots block in `## Evidence` satisfies the
  requirement; there is no `## Screenshots` section. Do not run `pr:screens` for it.
- **Human PR:** a `## Screenshots` section, made with `pr:screens` below.

Theme: dark is required. Light is required only when the change touches theme code; humans may
capture both.

Evidence ladder, for each changed state (new states belong in the fixtures, `docs/TESTING.md`):

1. Show it on its real route from the mock fixtures.
2. When the fixtures cannot express the state, show an isolated render, labelled as isolated.
3. Otherwise the PR states the gap, and a factory run ends in human review.

For human PRs the repo is private and GitHub's API cannot upload attachments, so images live on the
orphan branch `pr-screenshots` under `pr-<number>/`, and the
body embeds `![caption](https://github.com/<owner>/<repo>/blob/pr-screenshots/pr-<n>/<file>.png?raw=true)`.
The feature branch and main get no PNGs.

After opening the PR: `npm run pr:screens -- <pr-number> [/extra/route ...] --edit`.

- It captures My team, Market, Players and Player detail (phone and desktop, light and dark; a human may drop light when no theme code changed), plus
  the same four views of each extra route. Add routes only for screens the PR changes that those
  four do not show.
- It pushes through a temporary worktree, so your checkout never switches. An existing
  `pr-screenshots` branch is reused; it replaces only the files it wrote in `pr-<n>/` and leaves
  subfolders (the factory's `pr-<n>/<run-id>/`) alone; a rejected push is fetched, rebased and retried, never forced.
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

Both write PNGs to `OUT_DIR` (default `web/ui-captures/<date>`, gitignored). Done when the script prints the saved file list and exits 0 (failure behaviour: `docs/TESTING.md#browser-checks`). Read the PNGs to verify.

For before/after, run once on the base commit and once on your change with distinct `OUT_DIR`s.

Theme lives in localStorage key `fft-theme`, default system. The scripts set it per run (light and dark shots).
