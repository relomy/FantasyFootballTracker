# Free agent vs. on-waivers: API signals (Sleeper & ESPN)

Research for issue #69. Scope: what Sleeper's and ESPN's APIs actually expose that could
distinguish a "true free agent" (addable now) from a player "on waivers" (contested, clears
later), for both of the user's Sleeper leagues (rolling/continuous waivers).

**Note on this file's location**: `docs/` has no existing research-notes convention (only
`docs/adr/`, `docs/agents/`, `docs/design-system.md`). This file establishes
`docs/research/` as a new location for this kind of investigation.

**Access constraint that shaped this research**: this sandbox's egress proxy blocks
`docs.sleeper.com`, `docs.sleeper.app`, `support.sleeper.com`, `api.sleeper.app`,
`web.archive.org`, `rdrr.io`, `glama.ai`, and `sleeper-api-client.readthedocs.io` outright
(`EGRESS_BLOCKED` on every fetch attempt). Sleeper's official docs and support articles
could therefore **not** be read directly, live or archived. `raw.githubusercontent.com` and
the GitHub code-search API were reachable, so Sleeper findings below are corroborated via
(a) this repo's own Sleeper provider code (which already calls the live API) and its test
fixtures, and (b) multiple independent third-party open-source clients on GitHub that
reverse-engineer/wrap the same API, found via `mcp__github__search_code`. Where sources
disagree or a claim could not be confirmed against Sleeper's own docs, that is called out
explicitly — treat those as corroborated-but-unofficial, not gospel.

---

## 1. Sleeper

### 1.1 Transaction `type` and `status`

This repo's own client hits `GET v1/league/{league_id}/transactions/{week}` and only
special-cases `type == "waiver"`:
`/home/user/FantasyFootballTracker/FantasyFootball.Infrastructure/Providers/Sleeper/SleeperProvider.cs:158-162`.
The DTO (`/home/user/FantasyFootballTracker/FantasyFootball.Infrastructure/Providers/Sleeper/Models.cs:24-39`)
models `status` and `type` as plain strings with no enum, and the provider maps
`status == "complete"` → `"claimed"`, else → `"pending"`
(`SleeperProvider.cs:248-250`) — i.e. this codebase does not itself enumerate all possible
values.

Corroboration for the value set, since Sleeper's docs were unreachable:
- Sleeper's own test fixtures in this repo use `"type":"waiver"` and `"status":"complete"`
  (`/home/user/FantasyFootballTracker/tests/FantasyFootball.Infrastructure.Tests/SleeperProviderTests.cs:222`, `279`, `315`).
- Third-party code that talks to the live Sleeper API treats `type` as one of
  `trade` / `waiver` / `free_agent` — e.g. `TRANSACTION_TYPE_MAP` in
  `TheCiege23/allfantasy-v2-main` (`lib/decision-os/ingestion/sleeperActivityEmitter.ts`, per
  GitHub code search) and `weekly-plan.ts` in `chadnickbok/sleeper-caffeine`, both checking
  `type === "free_agent"` / `type === "trade"` against literal Sleeper payloads. One repo's
  ADR (`brandon-sanchez/Otto`, `docs/adr/0004-league-awareness.md`) also names a
  `commissioner` type ("trade, waiver, free agent, commissioner"), but this is a single
  secondary source and was not independently corroborated — treat `commissioner` as unverified.
- `status` values beyond `complete`/`pending`: no source found that enumerates a `failed`
  status for Sleeper transactions (unlike ESPN, see §2). Not confirmed either way.

### 1.2 `status_updated` / processed timestamp

Confirmed to exist as a field, via GitHub code search across independent Sleeper API clients
that model the raw JSON:
- `lum8rjack/sleeper-go` (Go client), `leagues.go` — the `Transaction` struct includes
  `StatusUpdated int64 \`json:"status_updated"\`` alongside `RosterIds`, `Settings`,
  `Status`, `TransactionID`, `Type`, `Created int64`, `Creator string`, `Leg int`,
  `Adds map[string]int`, `Drops map[string]int`, `Metadata`, `ConsenterIds []int`, and
  `WaiverBudget []struct{...}` (a list of FAAB-movement entries — distinct from the
  league-level `waiver_budget` setting). Confirmed via GitHub code search
  (`mcp__github__search_code`, query `status_updated transaction_id repo:lum8rjack/sleeper-go`).
- `RSadmin94/espn-fantasy-gm-tool`'s `sleeperAdapter.ts` and its test file independently model
  the same shape: `created: number; status_updated: number; leg: number;` with
  `settings: { waiver_bid: 7 }`.
- This repo's own model omits `status_updated` and `created` entirely
  (`Models.cs:24-34` only has `status`, `type`, `settings`, `leg`, `adds`, `drops`,
  `roster_ids`, `transaction_id`, `created`) — note `created` *is* modeled here
  (`Models.cs:33`) but `status_updated` is not currently deserialized by this codebase.

No source (official or third-party) was found describing `status_updated` as anything other
than "when the transaction's `status` field last changed" — i.e. it is a transaction-status
timestamp, not a per-player "waiver clears at" timestamp.

### 1.3 League waiver settings

Confirmed via `lum8rjack/sleeper-go`'s `leagues.go` `Settings` struct (GitHub code search,
query `waiver_type repo:lum8rjack/sleeper-go`):
```go
WaiverBudget    int `json:"waiver_budget"`
WaiverClearDays int `json:"waiver_clear_days"`
WaiverDayOfWeek int `json:"waiver_day_of_week"`
WaiverType      int `json:"waiver_type"`
```
This repo's own `SleeperLeague` model does not parse `settings` at all
(`Models.cs:4`: `SleeperLeague(string league_id, string name, int season, string sport)` —
no `settings` property), so today this codebase has no visibility into these fields.

**Meaning of `waiver_type`** — could not be confirmed against Sleeper's own docs (blocked).
Community sources largely agree on:
- `0` = rolling/priority waivers, `1` = reverse-standings-order waivers, `2` = FAAB —
  seen independently in `mstaubach/idp_FF_tools` (`types.ts`), `benyetra/YetAI`
  (`sleeper_fantasy_service.py`), `GlebSoftware/Sleeper-fantasy-draft-tool`
  (`draftadvisor/capture.py`), `dmksolution/sleeper-fantasy-agent` (`league.py`), and
  `Unity-Jester/AGS_Sleeper_Site` (`page.tsx`) — five independent repos agree on this mapping.
- However, `mistakia/league`'s `sleeper.mjs` adapter comments the *opposite* for 0/1:
  `0 = Reverse standings order (priority-based)`, `1 = Rolling list/FAAB (FAAB bidding)` —
  and `jviola1019/fantasy_football_dashboard`'s `faab.ts` also groups `0 = rolling, 1 = reverse
  standings, 2 = FAAB` in one comment but a nearby `Chewyyy/Sleeper-Shield` snippet reads
  `1 = 'FAAB'`. **These sources disagree on which of 0/1 is rolling vs. reverse-standings**;
  all agree `2 = FAAB`. Given the majority (5 independent repos) and that this is the value
  this repo's own two leagues would need distinguished, the most likely mapping is
  `0 = rolling, 1 = reverse standings, 2 = FAAB`, but this is **not confirmed against
  Sleeper's own documentation** and should be verified against a real league's `waiver_type`
  value plus its known settings-UI configuration before being relied on.
- `waiver_clear_days`: per a Sleeper Support Center article title surfaced by WebSearch
  ("Why was my waiver time pushed back?", "After Game Waivers & Custom Daily Waivers" —
  `support.sleeper.com`, unreachable to fetch the body directly) and the WebSearch tool's own
  synthesis of snippets, this represents how many days a dropped player sits on waivers
  before clearing. Not independently confirmed by reading the article itself.
- `waiver_day_of_week`: per the same WebSearch synthesis, used specifically with Sleeper's
  "Custom Daily Waivers" mode to pick the time of day claims process every 24 hours. Not
  independently confirmed by reading the article itself.

### 1.4 Is there a direct "on waivers" flag or per-player clears-at timestamp?

No such field was found anywhere — not in this repo's models, not in Sleeper's transaction or
league schema as modeled by any of the third-party clients read above, and Sleeper's roster
endpoint (`v1/league/{league_id}/rosters`) only returns player-ID arrays with no waiver
metadata (`SleeperApiClient.cs:65-92`; `SleeperRoster(int roster_id, string? owner_id,
List<string>? players, ...)` in `Models.cs:15-20`). Based on everything read, a
"this player is currently on waivers, clearing at time T" fact is **not exposed directly** by
Sleeper and would have to be computed client-side from: the most recent `drop`-containing
transaction for that player id (via its `status`/`status_updated`/`created`/`leg`) combined
with the league's `waiver_type`/`waiver_clear_days`/`waiver_day_of_week` settings. This repo
does not currently do that computation anywhere in `SleeperProvider.cs`.

### 1.5 Live fetch / fixtures

Direct WebFetch to `api.sleeper.app` was blocked by the sandbox's egress proxy
(`EGRESS_BLOCKED`), so no live response could be captured for this research. Per the task's
fallback instruction, this repo's own test fixtures were used as sample data instead:
`/home/user/FantasyFootballTracker/tests/FantasyFootball.Infrastructure.Tests/SleeperProviderTests.cs:220-234`
shows a real (if minimal) shape:
```json
{ "transaction_id":"t1", "type":"waiver", "status":"complete", "roster_id":2,
  "settings": { "waiver_bid":17 },
  "adds": { "w-303":"1" } }
```

---

## 2. ESPN

ESPN's fantasy football API is unofficial and has no ESPN-published documentation. Primary
source here is this repo's own client code (fully read), corroborated by
`cwendt94/espn-api` (a widely used open-source Python client that talks to the same
undocumented endpoints — read live from GitHub via `raw.githubusercontent.com`, treated as
corroboration, not gospel, per the task's instruction).

### 2.1 What this repo already parses

`/home/user/FantasyFootballTracker/FantasyFootball.Infrastructure/Providers/ESPN/Models.cs:139-176`,
`EspnTransaction`:
```csharp
Id, Type            // "WAIVER" | "FREEAGENT" | "ROSTER" | "TRADE_*" etc. (code comment)
Status               // "EXECUTED" | "FAILED_*" | etc. (code comment)
ExecutionType         // "PROCESS" | "EXECUTE" | null
IsPending             // bool?
TeamId, BidAmount     // FAAB bid, for WAIVER
ProposedDateMs        // json "proposedDate"
ProcessDateMs         // json "processDate"  <- the "waiver processing date" field
MemberId, ScoringPeriodId
Items: List<EspnTransactionItem>   // Type ADD|DROP|LINEUP, PlayerId, From/ToTeamId, From/ToLineupSlotId
```
This confirms and expands the `EspnTransaction`-with-`Type`/`BidAmount`/`ProcessDateMs` shape
referenced in the task prompt. It is fetched via
`GET .../leagues/{leagueId}?view=mTransactions2[&scoringPeriodId=N]`
(`/home/user/FantasyFootballTracker/FantasyFootball.Infrastructure/Providers/ESPN/EspnApiClient.cs:69-74`).

`EspnProvider.NormalizeStatus`
(`/home/user/FantasyFootballTracker/FantasyFootball.Infrastructure/Providers/ESPN/EspnProvider.cs:276-287`)
maps: `Status == "EXECUTED"` → `"claimed"`; `Status` starting with `"FAILED_"` → `"failed"`;
everything else (including `IsPending == true`) → `"pending"`. This is this codebase's own
inference from field shape, not an ESPN-documented enum.

`EspnLeague`/`EspnSettings` (`Models.cs:5-37`) currently parses only `Name` from `settings` —
no waiver/FAAB league settings (e.g. total FAAB budget, waiver processing day) are parsed by
this repo today.

### 2.2 Corroboration from `cwendt94/espn-api`

Read live from GitHub (`raw.githubusercontent.com/cwendt94/espn-api/master/...`):

- `espn_api/football/league.py`: `transactions()` calls the same
  `view=mTransactions2&scoringPeriodId=<week>` endpoint this repo uses, with a
  `x-fantasy-filter` header `{"transactions":{"filterType":{"value": types}}}`.
- `espn_api/football/constant.py`: `TRANSACTION_TYPES` set includes `DRAFT`, `FREEAGENT`,
  `WAIVER`, `TRADE_ACCEPT`, `TRADE_VETO`, `TRADE_PROPOSAL`, `TRADE_DECLINE`, and error
  variants — corroborating this repo's `Type` comment (`"WAIVER" | "FREEAGENT" | ... "TRADE_*"`).
- `constant.py`'s separate `ACTIVITY_MAP` (used by a *different* endpoint,
  `view=kona_league_communication`, i.e. the "recent activity" feed, not `mTransactions2`)
  maps message-type ids `178`→`FA ADDED`, `180`→`WAIVER ADDED`, `179`/`181`/`239`→`DROPPED`,
  `244`→`TRADED`. This is a separate representation of similar events, not additional fields
  on the structured transaction object.
- **Direct free-agent-vs-waivers signal, not currently used by this repo**:
  `league.py`'s `free_agents()` method queries a *different* view,
  `view=kona_player_info`, filtered via header
  `{"players":{"filterStatus":{"value":["FREEAGENT","WAIVERS"]}}}`. This means ESPN's player
  pool endpoint itself accepts/returns a **`FREEAGENT` vs `WAIVERS` player status** as a
  first-class filterable value — a much more direct "is this specific player currently on
  waivers" signal than reconstructing it from transaction history, but this repo's
  `EspnApiClient` (`GetRostersAsync`/`GetWaiversAsync`) never calls `kona_player_info` and so
  never surfaces this status today
  (`/home/user/FantasyFootballTracker/FantasyFootball.Infrastructure/Providers/ESPN/EspnApiClient.cs`
  only uses `view=mRoster`, `view=mTransactions2`, `view=mSettings&view=mTeam&view=mTeamOwners`).
- `espn_api/football/team.py`: team-level `waiver_rank` (`data.get('waiverRank', 0)`) and
  `acquisition_budget_spent` (`data['transactionCounter']['acquisitionBudgetSpent']`), plus
  `acquisitions`/`drops`/`trades`/`moveToIR` counters — see §3.
- `espn_api/football/player.py`: parses `acquisitionType`, `onTeamId`, `injuryStatus`,
  `injured`, and `ownership.percentOwned`/`percentStarted` from the player object. No
  `waiverProcessDate` or any per-player "clears at" field was found here either — corroborating
  that `ProcessDateMs` on the *transaction* object (§2.1) is the closest ESPN equivalent, and
  it is transaction-scoped (a specific claim's processing time), not a standing per-player
  attribute independent of an actual pending transaction.

### 2.3 Does ESPN's waiver model work like Sleeper's rolling waivers?

No official ESPN documentation exists to confirm this directly. Based only on the field shapes
above (not confirmed prose documentation): ESPN's model looks structurally different from
Sleeper's continuous/rolling model. ESPN transactions carry `ExecutionType` distinguishing
`"PROCESS"` from `"EXECUTE"` and a single `ProcessDateMs`/`ProposedDateMs` pair per claim,
consistent with claims being proposed and then executed in scheduled batch runs (ESPN leagues
commonly process waivers on a fixed day/time for the whole league) rather than each drop
starting its own independent N-day countdown per player as in Sleeper's rolling mode. This is
an inference from the data shape, not a confirmed behavioral statement — no ESPN source
documents the waiver-processing cadence itself.

---

## 3. Other "can I add this player right now" signals

- **Sleeper FAAB**: per-transaction `settings.waiver_bid`
  (`/home/user/FantasyFootballTracker/FantasyFootball.Infrastructure/Providers/Sleeper/Models.cs:36-39`,
  used at `SleeperProvider.cs:251`) is the winning bid amount for one claim, not a remaining
  budget. The league-level `waiver_budget` setting (§1.3) is the total FAAB pool size and, per
  `jaydengould/fantasy-football-helper` and `pderksen/fantasyforlife` code comments found via
  GitHub search, is reportedly populated by Sleeper even for non-FAAB leagues — so it cannot
  be used alone to infer FAAB is active; combine with `waiver_type == 2`. No source found for
  a per-roster "FAAB remaining" field on Sleeper's roster or league endpoints; it would need
  to be derived by summing `waiver_bid` across a roster's own past claims and subtracting from
  `waiver_budget`. No Sleeper waiver-priority/order field was found in any source read.
- **ESPN FAAB / priority**: `waiverRank` (team-level waiver priority/order number) and
  `acquisitionBudgetSpent` (spent-so-far counter within `transactionCounter`) are both
  team-level fields corroborated by `cwendt94/espn-api`'s `team.py` (§2.2). This repo does not
  currently parse either.
- **Roster locks**: not confirmed for either platform in this pass. `EspnStatus`
  (`Models.cs:39-55`) exposes `isActive`/scoring-period bounds but nothing identified as a
  per-transaction or per-roster lock flag; Sleeper's `SleeperState` model
  (`Models.cs:22`) only carries `season_type`/`week`. Neither was investigated further — flagged
  as an open question rather than answered.

---

## Sources

- This repo (fully read): `FantasyFootball.Infrastructure/Providers/ESPN/{Models.cs,IEspnClient.cs,EspnApiClient.cs,EspnProvider.cs}`, `FantasyFootball.Infrastructure/Providers/Sleeper/{Models.cs,SleeperApiClient.cs,SleeperProvider.cs}`, `tests/FantasyFootball.Infrastructure.Tests/SleeperProviderTests.cs`.
- `cwendt94/espn-api` (GitHub, read live): `espn_api/football/{league.py,constant.py,player.py,team.py}` — https://github.com/cwendt94/espn-api
- `lum8rjack/sleeper-go` (GitHub, code search): `leagues.go`, `leagues_test.go` — https://github.com/lum8rjack/sleeper-go
- Corroborating third-party repos found via GitHub code search (each cited inline above by repo name/path): `TheCiege23/allfantasy-v2-main`, `chadnickbok/sleeper-caffeine`, `brandon-sanchez/Otto`, `RSadmin94/espn-fantasy-gm-tool`, `mstaubach/idp_FF_tools`, `benyetra/YetAI`, `GlebSoftware/Sleeper-fantasy-draft-tool`, `dmksolution/sleeper-fantasy-agent`, `Unity-Jester/AGS_Sleeper_Site`, `mistakia/league`, `jviola1019/fantasy_football_dashboard`, `Chewyyy/Sleeper-Shield`, `jaydengould/fantasy-football-helper`, `pderksen/fantasyforlife`.
- Sleeper official docs/support (`docs.sleeper.com`, `docs.sleeper.app`, `support.sleeper.com`, `api.sleeper.app`): attempted, blocked by this sandbox's egress proxy on every domain (`EGRESS_BLOCKED`); not read directly. WebSearch snippet titles from `support.sleeper.com` are noted where used, explicitly flagged as unconfirmed by direct reading.
