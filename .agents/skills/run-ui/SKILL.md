---
name: run-ui
description: Run the web UI against the real API and capture screenshots. Use to visually verify a UI change or take before/after shots.
---

# Run the UI and capture screenshots

Start only what is not already up; stop only what you started.

1. API: `curl -s -o /dev/null -w '%{http_code}' localhost:5231/api/leagues` (any HTTP code means up). If down, from the repo root run `dotnet run --project FantasyFootball.Api` in the background and wait for :5231.
2. Vite: check `localhost:5173`. If down, `cd web && npm ci && npm run dev` in the background. It proxies `/api` to :5231, so no `.env.local`.
3. Browser, once per machine: `cd web && npx playwright install chromium`.
4. Capture: `cd web && npm run capture:ui`. Env: `BASE_URL` (default `http://localhost:5173`), `OUT_DIR` (default `web/ui-captures/<date>`, gitignored). Done when the script prints the saved file list and no unexpected `SKIP` lines; read the PNGs to verify.
5. Stop the API and Vite only if step 1 or 2 started them.

For before/after, run once on the base commit and once on your change with distinct `OUT_DIR`s.

Theme lives in localStorage key `fft-theme`, default dark. The script sets it per run (light and dark shots).
