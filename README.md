# FantasyFootballTracker

Tracks fantasy football rosters, waivers, and player ownership across multiple leagues and providers
(Sleeper + ESPN), normalizing every provider's players onto a single canonical player id.

- **Backend** — ASP.NET Core Web API (.NET 11), clean-architecture layers: `FantasyFootball.Api`,
  `FantasyFootball.Application`, `FantasyFootball.Infrastructure`.
- **Frontend** — React + Vite + TanStack Query (`web/`).

For domain vocabulary see [`GLOSSARY.md`](GLOSSARY.md); for design decisions see [`docs/adr/`](docs/adr/).

## Prerequisites

- **.NET 11 SDK** (`dotnet --version` → `11.0.x`)
- **Node.js 20+** and **npm**

## Quick start

Two processes: the API and the web dev server. Run each in its own terminal.

### 1. API

```bash
dotnet run --project FantasyFootball.Api
```

- Serves on **http://localhost:5231** (the `http` launch profile; `ASPNETCORE_ENVIRONMENT=Development`).
- Swagger UI at **http://localhost:5231/swagger** (Development only).
- On first run it downloads the Sleeper players payload into `FantasyFootball.Api/data/` and caches it
  (refreshed every 24h — `PlayersStore` in `appsettings.Development.json`). No manual data seeding needed.

### 2. Web

```bash
cd web
npm install
npm run dev
```

- Serves on **http://localhost:5173**.
- No `web/.env.local` needed: Vite proxies `/api` to `http://localhost:5231` (`web/vite.config.ts`). If you
  change the API port, update the proxy target. (Setting `VITE_API_BASE` bypasses the proxy and then needs
  the API's CORS to allow `http://localhost:5173`.)
- To reach the server through another host name, set `WEB_ALLOWED_HOSTS` (comma-separated); unset,
  Vite accepts only its default local hosts.

Open http://localhost:5173.

#### Serving the built app

```bash
cd web
VITE_API_BASE= npm run build
npm run preview
```

`vite preview` serves `web/dist` on http://localhost:4173 and, like the dev server, proxies `/api` to
the backend at `http://localhost:5231` (`server.proxy` in `web/vite.config.ts`, inherited by preview).
The proxy is only active when `VITE_API_BASE` is empty, and the value is baked in at build time, so
build with it empty (`VITE_API_BASE= npm run build`) if `web/.env.local` sets it. Add
`http://localhost:4173` to the API's CORS `AllowedOrigins` if you use `VITE_API_BASE` instead.

The hosted app is this built app: `scripts/deploy-local.sh` builds it, and its launchd job runs
`vite preview` on port 5173 (see [`docs/agents/local-hosting.md`](docs/agents/local-hosting.md)).

## Configuration

Non-secret config lives in [`FantasyFootball.Api/appsettings.Development.json`](FantasyFootball.Api/appsettings.Development.json):

- **`Leagues`** — the leagues to track, keyed by provider:
  ```json
  "Leagues": {
    "sleeper": ["1000000000000000902", "1000000000000000903"],
    "espn": ["100901"]
  }
  ```
  To find a Sleeper league id, run `dotnet run scripts/sleeper-leagues.cs -- <username-or-user-id>`
  from the repo root. It prints one `id<TAB>name` line per league for the current season, using
  Sleeper's public API only (no login, no tracked files changed). The rollover keeps a configured id
  current, so you only need to look up each
  league's id once.
- **`Providers:Espn:Enabled`** — set to `false` to run Sleeper-only and skip ESPN entirely: its
  configured leagues are left out of the league list, and their league routes answer 400.
- **`Espn:Season`** — the ESPN season year. Optional: it defaults to the season in progress, which
  is the current year from March and the previous year in January and February (the playoffs).
- **`PlayersStore`** — where the Sleeper players cache lives and how long it's valid.
- **`MyTeams`** — marks which team is *yours* per provider so a player on your roster reads as
  owned-by-you. Optional and opt-in: leave it out and ownership reads exactly as before.
  ```json
  "MyTeams": {
    "sleeper": "your_handle_or_user_id"
  }
  ```
  The Sleeper value is either your `username` (readable, but editable; resolved once to your
  `user_id` through Sleeper's public API) or your numeric `user_id` (durable; no lookup). ESPN identity is derived automatically from the `Espn:Swid` credential you already
  supply, so there is no `MyTeams:espn` entry. See [`docs/adr/0005`](docs/adr/0005-identity-aware-ownership.md).

### FantasyPros API key (Waiver ranks)

Market's Waiver ranks view reads FantasyPros' weekly consensus rankings and needs an API key. It is a
secret, so set it with user-secrets:

```bash
cd FantasyFootball.Api
dotnet user-secrets set "FantasyPros:ApiKey" "<your key>"
```

A refresh is one call per position (QB, RB, WR, TE, DST), a second apart, at most once every 6
hours, so the first load after that takes a few seconds.

Without a key the view says it is not configured; the rest of the app works normally. See
[`docs/adr/0006`](docs/adr/0006-fantasypros-waiver-rankings-joined-by-sportradar-id.md).

### ESPN secrets (private leagues)

ESPN private leagues require your session cookies, `espn_s2` and `SWID`. These are secrets, so they are
**not** in `appsettings` — supply them via user-secrets (the Api project has a `UserSecretsId`):

```bash
cd FantasyFootball.Api
dotnet user-secrets set "Espn:EspnS2" "<your espn_s2 cookie value>"
dotnet user-secrets set "Espn:Swid" "{XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX}"
```

Get the values from your browser while logged in to `fantasy.espn.com` (DevTools → Application →
Cookies). On startup the API logs a masked confirmation that the cookies were loaded. Public ESPN
leagues don't need cookies; if you only track Sleeper, set `Providers:Espn:Enabled` to `false` and skip
this step.

> Environment-variable alternative: `Espn__EspnS2` / `Espn__Swid` (double underscore) work too, e.g. for CI.

## Tests

```bash
dotnet test
```

Runs the xUnit suites under `tests/` (Api, Application, Infrastructure).

Frontend lint:

```bash
cd web
npm run lint
```

## Ports

| Service        | URL                       | Notes                                  |
| -------------- | ------------------------- | -------------------------------------- |
| API (http)     | http://localhost:5231     | default `http` launch profile          |
| API (https)    | https://localhost:7193    | `https` launch profile                 |
| Swagger        | http://localhost:5231/swagger | Development only                   |
| Web dev server | http://localhost:5173     | Vite; talks to API via `VITE_API_BASE` |

## Troubleshooting

- **Web shows no data / CORS errors** — confirm the API is running on `:5231` and matches the Vite proxy target in `web/vite.config.ts`
  (if you set `VITE_API_BASE`, CORS `AllowedOrigins` in `appsettings.Development.json` must allow your web port).
- **ESPN leagues empty or 401** — cookies missing or expired. Re-pull `espn_s2` / `SWID` and re-set the
  user-secrets. Check the masked startup log line confirming cookies were configured.
- **Player names missing / mapping gaps** — the Sleeper players cache may be cold or stale. It auto-downloads
  on first request; delete `FantasyFootball.Api/data/` to force a fresh pull.
