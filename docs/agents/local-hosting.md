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

## Host data files

The API keeps its state in `FantasyFootball.Api/data/` in the live checkout (gitignored).
`dotnet run` starts in the project directory, so both path sources land there:
`PlayersStore:Directory` (`./data`, relative to the working directory) and
`IAppDataPathProvider` (`<ContentRoot>/data`).

| File | Contents |
| --- | --- |
| `players-nfl.json.gz`, `players-nfl.meta.json` | Sleeper players snapshot and its fetch metadata |
| `espn/espn-xwalk.json` | Learned ESPN→Sleeper crosswalk: ESPN id → internal id |
| `espn/leagues/<season>-<leagueId>-website.json` | Cached ESPN league responses |

Agents may read these, with care:

- `players-nfl.json.gz` is a large gzip snapshot: query it with `gzip -dc ... | jq`, never open
  it whole. A refresh deletes it and moves a `.tmp` file into place, so it can briefly be missing.
- The other files are rewritten in place while the API runs, so a read can catch a partial write;
  retry before treating invalid JSON as corruption.

Do not edit them, with one exception: remove a wrong learned crosswalk entry with
`scripts/xwalk-remove.sh <espnId>` from the live checkout. It needs jq; `--help` lists when it
refuses and how to stop and restart the API around it.

## Deploying

Run `scripts/deploy-local.sh` from the live checkout; `--help` lists its flags and steps. The
live checkout lags `origin/main` until someone deploys, so a merged PR is not live yet.

Deploy restarts an agent by unregistering it (`launchctl bootout`), waiting until launchd has
dropped it, then registering it again (`launchctl bootstrap`); it never uses `kickstart`.
Re-registering clears the stale registration a Homebrew node or dotnet upgrade leaves behind
(`spawn failed`, `last exit code = 78: EX_CONFIG`, `needs LWCR update`; #124), so re-running
deploy is the fix for it. To restart an agent by hand, use the same two commands.

When a smoke check fails, deploy exits non-zero and prints, for the failed agent only, its
`launchctl print` state, last exit code and properties, the tail of its log file, and a likely
fix. A failing site check points at the web agent; a failing `/api/health` at the API agent.
An agent logging to `/dev/null` shows `no log file` instead of a tail.
