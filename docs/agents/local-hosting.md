# Local hosting

The **live checkout** is the primary clone of this repo (not a worktree). Two launchd user agents
serve the app from it, and Tailscale exposes it on the tailnet. There is no deploy pipeline:
deploy builds in the live checkout, and the agents serve those builds.

## What runs

| Agent label (`~/Library/LaunchAgents`) | Process | Port |
| --- | --- | --- |
| `com.relomy.fantasyfootball-web` | Vite **preview server** (`vite preview --host 127.0.0.1 --port 5173 --strictPort`) serving the build in `web/dist` | 5173 |
| `com.relomy.fantasyfootball-api` | `dotnet run --no-build` of `FantasyFootball.Api` | 5231 |

Both agents use `RunAtLoad` and `KeepAlive`. Tailscale `serve` publishes 127.0.0.1:5173 (HTTPS,
tailnet only) on a dedicated port; check it with `tailscale serve status`.

A .NET upgrade removes the runtime a running API was started on. The API checks for it every
5 minutes and, once it is gone, logs a `Critical` line naming the folder and stops; `KeepAlive`
starts it on the new runtime. A shutdown still unfinished after a minute ends in `FailFast`. If the API does not come back, run `scripts/deploy-local.sh`.

Deploy writes both job files (`~/Library/LaunchAgents/<label>.plist`) on every run from the
templates `scripts/launchd/api.plist.in` and `web.plist.in`. Change a job there, not in
`~/Library/LaunchAgents`: deploy overwrites hand edits. A changed job file restarts its agent.

## Logs

Each agent sends stdout and stderr to its own log file:

| Agent | Log file |
| --- | --- |
| API | `~/Library/Logs/FantasyFootballTracker/api.log` |
| Web | `~/Library/Logs/FantasyFootballTracker/web.log` |

Read them with `tail -n 100 <file>`. Deploy creates the directory and rotates a log only while
its agent is stopped for a restart: once it reaches 10 MB it moves to `.1`, the old `.1` to `.2`,
and the old `.2` is deleted. Between deploys a log can grow past 10 MB, and the API's log only
rotates on deploys that restart the API.

- The preview server serves the last web build, built by deploy with an empty `VITE_API_BASE`, and
  proxies `/api` to the API. The web job also sets `VITE_API_BASE` empty, so a `web/.env.local`
  that defines it can't turn the proxy off. It takes the proxy and allowed hosts from `server` in
  `web/vite.config.ts`, so `npm run dev` and the hosted app share them. An edit in `web/` shows
  up only after the next deploy. With `--strictPort` the agent exits, rather than moving to
  another port, when 5173 is taken.
- `--no-build` means the API serves the last Debug build. Backend changes need a `dotnet build`
  and an API agent restart before they show up.

## Host config file

The **host config file** is `host-config.env` at the root of the live checkout. It is gitignored
and holds this host's values, which never enter the repo: one `KEY=value` per line, each key the
environment variable that carries the value. `host-config.example.env` documents every key with
placeholders; copy it to set up a new host.

| Key | Used by |
| --- | --- |
| `WEB_ALLOWED_HOSTS` | `web/vite.config.ts`: extra `server.allowedHosts` (the tailnet name), inherited by preview, comma-separated; unset adds none |
| `MyTeams__sleeper` | The API's `MyTeams:sleeper` (the My Teams Sleeper identity) |
| `LEAGUE_IDS_SLEEPER`, `LEAGUE_IDS_ESPN` | The API's `Leagues:sleeper` and `Leagues:espn`, comma-separated. A non-empty value replaces that provider's whole appsettings list (`Leagues__sleeper__0` keys would merge with it by index); empty keeps the appsettings list |
| `FantasyPros__ApiKey` | The API's `FantasyPros:ApiKey`, for Market's Waiver ranks; unset disables that view |

Deploy refuses to run when the file is missing or has a line with an unknown key. It writes every
non-empty value into both job files as an environment variable; an empty value leaves it unset.
The ESPN season needs no host value: it defaults to the season in progress.

Agents keep the live checkout clean on `main`: `git status` shows no modified tracked file, and
deploy refuses any. Only tracked changes block a deploy; it ignores untracked files. Don't edit tracked files there, and don't edit or delete `host-config.env`.
Do feature work in a worktree.

### First deploy (cutover)

Hosts set up before the host config file kept their values as uncommitted edits in the live
checkout, which deploy now refuses. To move one over (#135), in the live checkout:

1. Copy `host-config.example.env` to `host-config.env`. Move the values from the uncommitted edits
   into it: the tailnet host name from `server.allowedHosts` in `web/vite.config.ts` into
   `WEB_ALLOWED_HOSTS`, and the My Teams Sleeper identity from
   `FantasyFootball.Api/appsettings.Development.json` into `MyTeams__sleeper`. Drop any `Season`
   pin; the season now defaults.
2. Restore both files to HEAD with `git restore <file>`.
3. Run `scripts/deploy-local.sh`. It rewrites both job files from the templates.
4. Check, through the tailnet URL, that a hashed asset under `/assets/` and `/api/health` return
   200, and that the app shows the current ESPN season and the configured My Teams entries.
   Check that both log files are being written and that `git status` is clean.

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
A checkout pulled without a deploy (by hand or by T3 Code's Automatically pull) is ahead of the
deployed build, so its HEAD does not say what is live. The last successfully deployed commit is in
`~/Library/Logs/FantasyFootballTracker/api-built-commit`. After a failed deploy, parts of the newer commit may already be served; fix the
cause and deploy again.
`--dry-run` changes nothing: its only launchd call is one read-only `launchctl print` of the API
job.

Deploy restarts an agent by unregistering it (`launchctl bootout`), waiting until launchd has
dropped it, then registering it again (`launchctl bootstrap`); it never uses `kickstart`.
Re-registering clears the stale registration a Homebrew node or dotnet upgrade leaves behind
(`spawn failed`, `last exit code = 78: EX_CONFIG`, `needs LWCR update`; #124). The web agent
restarts on every deploy, and the API agent also restarts when `launchctl print` shows it not
running or needing an LWCR update, so re-running deploy is the fix for both. To restart an agent
by hand, use the same two commands.

`--help` step 8 says how deploy recovers when the wait times out or `bootstrap` fails.

Only a successful deploy writes that record; steps 3 and 4 of `scripts/deploy-local.sh --help` say
when it decides `npm ci` (#298) and the API build (#141). `--dry-run` never writes it.

Before the checkout moves, deploy checks that an installed SDK satisfies the incoming commit's
`global.json`. If none does, it exits non-zero with the required and installed versions and the
commands for Microsoft's macOS arm64 .pkg, which installs beside older SDKs in
`/usr/local/share/dotnet`: download to a fresh `mktemp -d` directory, check that Microsoft signed
it, then `sudo installer`. A failed step stops the rest. It installs nothing itself. `--dry-run` makes the same check
against the already-fetched upstream. A checkout already pulled (by hand or by auto-pull) holds the
new `global.json` even when deploy refuses, so install a new SDK before pulling. Homebrew and these pkg installs
do not update each other, and nothing updates the pkg SDK automatically.

Every deploy builds the web app (`npm run build` in `web/`) before restarting any agent. A failed
build stops the deploy there, and the web agent keeps serving the previous build.

When a smoke check fails, deploy exits non-zero and prints, for the failed agent only, its
`launchctl print` state, last exit code and properties, the tail of its log file, and a likely
fix. A failing site check, or a page that references no hashed asset under `/assets/` or whose
asset fails, points at the web agent; a failing `/api/health` at the API agent.
An agent whose log file doesn't exist, such as one that never started, shows `no log file`
instead of a tail.
