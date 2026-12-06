---
name: run-ui
description: Run the web UI in a real browser. Use to check a UI change before merging (`npm run e2e`, mock data, no credentials) or to capture screenshots and before/after shots.
---

# Run the UI: browser checks and screenshots

Once per machine: `cd web && npm ci && npx playwright install chromium`.

## Pre-merge check for UI PRs (no API, no credentials)

`cd web && npm run e2e`. It starts the mock-data UI itself (port 5174), runs the Playwright specs
at 390px and 1440px in light and dark, and exits non-zero on any failure. It is not part of
`npm run verify`; run both before merging. Details and fixture rules: `docs/TESTING.md#browser-checks`.
Extend `web/e2e/` when the change adds UI, and break the new behaviour once to see its spec fail.

## Screenshots

Mock data, one command: `cd web && npm run capture:ui -- --mock`.

Real data: start only what is not already up; stop only what you started.

1. API: `curl -s -o /dev/null -w '%{http_code}' localhost:5231/api/leagues` (any HTTP code means up). If down, from the repo root run `dotnet run --project FantasyFootball.Api` in the background and wait for :5231.
2. Vite: check `localhost:5173`. If down, `cd web && npm run dev` in the background. It proxies `/api` to :5231, so no `.env.local`.
3. `cd web && npm run capture:ui`. Env: `BASE_URL` (default `http://localhost:5173`).
4. Stop the API and Vite only if step 1 or 2 started them.

Both write PNGs to `OUT_DIR` (default `web/ui-captures/<date>`, gitignored). Done when the script prints the saved file list and exits 0; a failed step prints `FAIL` and exits 1. Read the PNGs to verify.

For before/after, run once on the base commit and once on your change with distinct `OUT_DIR`s.

Theme lives in localStorage key `fft-theme`, default dark. The script sets it per run (light and dark shots).
