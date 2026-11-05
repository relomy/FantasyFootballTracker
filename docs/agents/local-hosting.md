# Local hosting

The **live checkout** is the primary clone of this repo (not a worktree). Two launchd user agents
serve the app from it, and Tailscale exposes it on the tailnet. There is no deploy pipeline and no
build artifact: the working tree is what runs.

## What runs

| Agent label (`~/Library/LaunchAgents`) | Process | Port |
| --- | --- | --- |
| `com.relomy.fantasyfootball-web` | Vite **dev server** (`vite --host 127.0.0.1`) from `web/` | 5173 |
| `com.relomy.fantasyfootball-api` | `dotnet run --no-build` of `FantasyFootball.Api` | 5231 |

Both agents use `RunAtLoad` and `KeepAlive`, and log to `/dev/null`. Tailscale `serve` publishes
127.0.0.1:5173 (HTTPS, tailnet only) on a dedicated port; check it with `tailscale serve status`.

- Vite serves the working tree live and proxies `/api` to the API. Any file change in the live
  checkout reaches users immediately, including a checkout of another branch.
- `--no-build` means the API serves the last Debug build. Backend changes need a `dotnet build`
  and an API agent restart before they show up.

## Uncommitted host-config edits

The live checkout carries two modified tracked files that belong to this host, not the repo:

- `FantasyFootball.Api/appsettings.Development.json`: `Season` bumped to the current season.
- `web/vite.config.ts`: the tailnet host added to `server.allowedHosts`.

Agents keep the live checkout on `main` and leave these edits in place: no `git stash`, `reset`,
`checkout -- <file>` or commit there. Doing any of those drops the edits and breaks hosting.
Do feature work in a worktree.

## Deploying

Run `scripts/deploy-local.sh` from the live checkout; `--help` lists its flags and steps. The
live checkout lags `origin/main` until someone deploys, so a merged PR is not live yet.
