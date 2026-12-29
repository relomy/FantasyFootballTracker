# Context Glossary

Canonical vocabulary for FantasyFootballTracker. Glossary only — no implementation detail.

## Players

**Canonical internal player id** — the app's single source-of-truth id for a player. Sourced from
the Sleeper players payload. Every provider's players are ultimately expressed in these ids.

**Player search hit** — the minimal player projection returned by search
(`/api/players/suggest`): id, full name, position, NFL team, and **Injury status**. Deliberately
lightweight so suggest payloads stay small; injury status is its only enrichment field.

**Player detail** — the fuller per-id projection returned by
`/api/players/{id}`. Carries every **Player search hit** field, injury status included, plus the
rest of the Tier-1 enrichment: bye week and age/experience. Both are projections of the same catalog snapshot — search
projects to `PlayerLite`, detail-by-id projects to `PlayerDetail` — so the two never disagree on
the shared fields. Age, experience and injury status are parsed from the already-downloaded bulk
Sleeper payload; **Bye week** comes from a separate source (below).

**Bye week** — the one NFL week a team does not play. ESPN's public pro-team schedule gives each
team its bye week; the chain is player → NFL team (catalog) → that team's bye week, with team
codes joined as the **Crosswalk** joins them. It is unknown, with a reason, when it cannot be
determined: the schedule read failed or the team is unmatched. A player with no team has no bye
week, and neither does any player in the offseason. Unknown is never shown as "no bye", and never
fails the request. Player detail shows it as "Bye N". A roster player is _on a bye this week_ only
in the regular season, when their team's bye week is Sleeper's current NFL week; Teams marks
them with the word "Bye" in the warning colour (a bye is not an injury severity), or "Bye not
known" in the dashed style when that cannot be determined.

**Defense rank** — how an NFL opponent ranks against a player's position, by the fantasy
points it has allowed to that position: 1st allows the fewest, 32nd the most. It is ESPN's
`positionAgainstOpponent` rating, so only ESPN leagues have it, for QB, RB, WR, TE, K and D/ST,
and only in the regular season's weeks. Whether it follows the league's own scoring is not
confirmed. It is not DVOA. A player on a bye, with no NFL team or at another position has none.
It is unknown, with a reason, when the read failed or was too slow, or the team is unmatched; it
never fails or holds up the request. This week shows
the opponent under each starter as "vs DAL", adding **Easy** for 25th to 32nd or **Tough** for 1st
to 8th; choosing the row shows the rank, the fantasy points a game the opponent allows to the
position and the average across defenses.

**Next matchup** — an NFL team's first game that hasn't kicked off, with its opponent's Defense
rank against the player's position. A kickoff still to be decided has not happened. It is this
week's game until kickoff, then a later week's; a bye that comes first is named. Shown in Player
details for every league in view, from the first configured ESPN league's ratings. There is none
with no NFL team, no game left or a position ESPN doesn't rank, and it is not offered in the
offseason or with no ESPN league. A failed read, or a team missing from ESPN's schedule, is unknown.

**Injury status** — a player's reported availability, as a short code normalized once on the
backend from Sleeper's raw `injury_status`. Healthy, blank or unrecognised values have
no injury status (null). Each code has a severity, _warn_ (may still play) or _serious_ (won't
play), and a label that spells it out. Roster players get it by catalog lookup on their
**canonical internal player id**, so ESPN players get it through the **Crosswalk**; a player not
in the catalog has none. On the roster it is unknown, with a reason, when the injury catalog
cannot be read; that is distinct from no reported status. Player detail's request fails when the
catalog cannot be read, so its injury status is never unknown.

| Sleeper      | Code | Severity | Label                        |
| ------------ | ---- | -------- | ---------------------------- |
| Questionable | Q    | warn     | Questionable                 |
| Doubtful     | D    | warn     | Doubtful                     |
| Out          | O    | serious  | Out                          |
| IR           | IR   | serious  | Injured reserve              |
| PUP          | PUP  | serious  | Physically unable to perform |
| Sus          | SUS  | serious  | Suspended                    |
| NA           | NA   | serious  | Not active                   |
| DNR          | DNR  | serious  | Did not report               |
| COV          | COV  | serious  | COVID-19 list                |

**ESPN player reference** — what ESPN gives us for a player at a call site. Always carries an
**ESPN player id**; on rosters it also carries name, position, and pro team, but on waiver
transactions it carries the id _alone_. The available fields differ by call site, which is why
mapping cannot always fall back to name matching.

**Roster slot** — where a rostered player sits in the lineup: Starter, Bench, Reserve (shown as "IR")
or Unknown. The provider sets it; when it cannot tell it is Unknown, never Bench, and the UI shows
nothing for Unknown. Distinct from **No roster slot**, which is about a league's lineup positions.

**Crosswalk** — the mapping from an **ESPN player id** to a **canonical internal player id**. Has
two sources of differing trust:

- **Authoritative crosswalk** — built from the Sleeper payload's `espn_id`. Ground truth.
- **Learned crosswalk** — mappings _discovered_ by name-matching fallback. **Provisional**: each
  entry is an unverified guess that a name match was correct, not an asserted fact. A learned entry
  can be wrong (e.g. two players share a name) and, once written, is treated on later lookups exactly
  like an authoritative hit — a wrong guess becomes indistinguishable from truth.

The authoritative source always wins over the learned source on conflict.

**Unmapped player** — an **ESPN player reference** the protocol could not turn into a canonical
internal player (no crosswalk entry, and either no name to fall back on or name matching missed).
Unmapped players are _dropped_ — they do not appear on the roster or waiver output at all. Line "every
provider's players are ultimately expressed in these ids" holds only for the _mapped_ subset; the
unmapped remainder is silently absent, not represented by a placeholder id.

**Player mapping** — turning an **ESPN player reference** into a canonical internal player. The
full protocol is: crosswalk the id → resolve the internal id to player detail → (only when a name
is present, a bare id being named first from ESPN's player list) fall back to name matching →
learn the discovered mapping back into the crosswalk.

**Waiver player set** — mapping a batch of ESPN player ids yields a _set of distinct canonical
players_, not a list of transactions. When two ESPN ids collapse to the same canonical player, the
duplicate is suppressed. The unit is "which players", not "how many moves" — a waiver batch is not a
faithful record of individual transactions.

**Activity entry** — one transaction in a league's **Recent activity**: a waiver claim, free-agent
add, drop, trade or commissioner move, complete or pending. Unlike the **Waiver player set**, it is
a faithful record of one transaction: its time, its type, the team each player moved to, a waiver
claim's bid and, on Sleeper, a trade's draft picks. Failed and cancelled transactions are not
entries. A move whose player cannot be mapped is left out, and a transaction left with no moves is
left out whole. Sleeper keeps a trade of picks alone, since its trades carry picks. ESPN's
transactions show no pick data (none observed), so an ESPN trade with no player moves is left out.

**Recent activity** — the feed of a league's **Activity entry**s from the current NFL week and the
one before, newest first, shown on the Teams page as the Moves tab of **Around the league**. The
Player page reads the same entries over the last 4 weeks across the configured leagues, filtered to
that player's moves. A provider read that fails leaves it unavailable, never empty. ESPN counts its
weeks as scoring periods back from the league's latest.

**Matchup** — the **Viewing as** team and its opponent in the provider's current matchup week,
shown in the This week tab of **Around the league** as both teams' starters by position, with team
scores for ESPN (an unknown one is never 0). Sleeper's week is the NFL state's; ESPN's is the
league's current matchup period. No pairing (no schedule yet, a bye, outside the season) is said as
such and is neutral, not an error. A failed read leaves it unavailable, never empty.

## Trending and ownership

**League roster snapshot** — the per-request, identity-agnostic indexed view of every configured
league's rosters. It captures each league once in parallel, retains every team's owner identity
tokens, indexes player ownership, and records whether each league's roster mapping is complete.

**Unavailable league** — a configured league whose roster fetch failed, so the snapshot holds no
teams for it. Distinct from a league that loaded with no teams: its ownership is unknown, never "not
owned". See `docs/adr/0004`.

**Trending player** — a canonical player returned by Sleeper's adds or drops activity signal for a
chosen lookback window. Trending describes Sleeper-market activity, not ownership in any configured
league.

**Trending activity count** — the number of Sleeper adds or drops represented by a trending-player
result for its selected lookback window. Adds and drops remain separate signals; they are not merged
into a net score.

**Configured league** — a league the tracker is explicitly set up to inspect for league metadata,
rosters, waivers, or ownership. A player can be owned in some configured leagues and unowned in
others.

**Ownership summary** — the compact cross-league statement of where a player is rostered, intended
for scanning a group of players. It is distinct from full ownership details, which identify the
league, team, and owner for each configured league.

**League availability** — the per-player, per-league ownership verdict, derived once from the
**League roster snapshot**. It is one league's answer; the **Ownership headline** summarizes them
across leagues. It takes one of five forms (the fifth is **No roster slot**):

- **Owned** — the player is on the league's roster. Carries the owning team. Whether that team is
  **Owned-by-me** is a separate answer, decided from the caller's identity and given alongside.
- **Free agent** — the league's roster is complete, the player is not on it, and the player can be
  added right now.
- **On waivers** — the league's roster is complete and the player is not on it, but the player can
  only be claimed. Carries the **Waiver clear time** when it is known.
- **Unknown** — the league's ownership cannot be determined, with a reason: an **Unavailable league**,
  an **Incomplete roster**, **Waiver status unavailable**, or an **Unmatched player**. Never
  reported as **Free agent**.

**Waiver clear time** — when an **On waivers** player stops being claim-only in a league and becomes
a **Free agent**.

**New injury** — an injury to one of your starters that is new, or worse, since this device last
looked at that team. With nothing remembered to compare with it is not new, and a status that
couldn't be read is never "no new injury".

**Waiver day** — a day on which a league's unrostered players can only be claimed. Each one ends
with a waiver run that processes its claims.

**Free-agent day** — a day on which a league's unrostered players can be added, except those
recently dropped or under a **Game lock**.

**Weekly waiver run** — the one waiver run each week, on the league's chosen weekday, that releases
every **Game lock**.

**Game lock** — a player whose NFL game kicked off after the league's last **Weekly waiver run** can
only be claimed, not added, until its next one: **On waivers**, even on a **Free-agent day**. A
player whose team had a bye has no game to lock them. When no source can tell whether the game
has kicked off, the player is never **Free agent**: on a **Free-agent day** they are **Unknown**
(**Waiver status unavailable**). A game whose kickoff time has passed has kicked off, even if the
schedule still says otherwise.

**Waiver status unavailable** — the player is absent from a complete roster, but whether they are a
**Free agent** or **On waivers** cannot be determined.

**Incomplete roster** — a league roster that loaded with **Unmapped player**s in it, so a player's
absence from it does not prove the player is free.

**Ownership headline** — the ownership summary's headline state, derived from each **Configured
league**'s **League availability**. It says only whether the player is rostered, never whether they
can be added; that is each league's **Free agent** or **On waivers** answer:

- **Unowned** — owned in zero of the checked leagues, including when every league that answered is
  **No roster slot**.
- **Owned in some** — owned in some, but fewer than all, checked leagues.
- **Owned** — owned in every checked league, and no league is **Unknown**.
- **Unknown** — no configured league's ownership could be determined. A **No roster slot** league
  counts as determined: it is known not to roster the player.

Leagues whose **League availability** is **Unknown** or **No roster slot** are excluded from the
denominator, so a partial answer is degraded honestly rather than hidden.
_Avoid_: Available, Available in some (they read as "can be added").

**No roster slot** — a **League availability** for a player whose position the league's lineup does
not use (e.g. a kicker in a league without a kicker slot). That league is left out of the player's
**Ownership headline** and its free-player lists.

**Drop hint** — the player a league suggests dropping to fit another: a bench player on the
Viewing-as team among Sleeper's most dropped. Never a starter, anyone in an IR spot or anyone with
IR status. When a failed read leaves that open, it is unknown rather than "nobody".

**Sleeper trending signal** — a market-activity signal sourced from Sleeper and enriched with
ownership information from the tracker's configured leagues, which may include other providers.

## Waiver rankings

**Expert panel** — a group of analysts whose consensus the app shows as **Waiver rankings**, e.g.
FantasyPros or The Fantasy Footballers. Each Expert panel's rankings are shown on their own, never
merged with another's.
_Avoid_: publisher, source, provider ("provider" already means a league platform)

**Waiver ranks** — the Market view of the current NFL week's recommended pickups, and the answer
behind it: one **Waiver ranking** per position, for one **Expert panel**.

**Waiver ranking** — an **Expert panel**'s consensus list of recommended pickups for one NFL week and
one position, in the panel's order. An expert opinion about who to claim, distinct from a
**Trending player**, which is market activity.
_Avoid_: Waiver wire rankings, WW, FAAB recommendation (use **FAAB range**)

**Waiver rank** — a player's place in a **Waiver ranking**, e.g. RB3. It is the **Expert panel**'s number
and stays the same when the app hides some of the players ranked above. An Expert panel that ranks all
positions in one list has its position number derived from its overall order.

**Expert note** — the analyst's write-up for one player in a **Waiver ranking**. Not every ranked
player has one.

**Unmatched player** — a player in a **Waiver ranking** who could not be joined to a canonical
internal player. Unlike an **Unmapped player**, they stay in the list, under the panel's name for them,
with every league's **League availability** Unknown.

**FAAB** — Free Agent Acquisition Budget: a league's season-long budget that managers bid from in
blind waiver claims; the highest bid wins the player.

**FAAB range** — an **Expert panel**'s suggested low–high **FAAB** bid for a player in a **Waiver
ranking**, in the panel's own numbers. Not every panel or player has one; a 0–0 range means "bid
nothing", and is distinct from having none.

## Two verbs, kept distinct

**Map** — an external provider's player id (an **ESPN player reference**'s, or a Sportradar id) →
canonical internal player id. The direction the crosswalk, the Sportradar lookup and the
`EspnPlayerMapper` work in.

**Resolve** — canonical internal player id → player detail (name/position/team), read from the
Sleeper snapshot. The direction `IPlayerResolver` works in.

Keeping _map_ and _resolve_ separate avoids two things both being called a "resolver."

## Ownership identity

**Owner identity token** — a provider-native string that identifies an owner of a team. For Sleeper
these are the `user_id` of its owner and each co-owner; for
ESPN it is an owner `SWID`. Tokens are _surfaced_ by providers on the team projection (`TeamDto`) and
never interpreted there; they are compared in one place only. See `docs/adr/0005`.

**Owned-by-me** — the state in which the caller's configured identity for a provider matches one of a
team's **owner identity tokens**. The caller's identity is configured for Sleeper (`MyTeams.sleeper`,
a `user_id`, or a handle resolved once to one and matched against the `user_id` tokens) and derived from the existing `Espn.Swid`
credential for ESPN. Owned-by-me is a plain boolean on each ownership entry and each roster team:
`true` only on a configured match, `false` otherwise. A `false` reads **neutral** — never as an
assertion that the team is _not_ mine, since an unconfigured or unmatched identity produces `false`
too.

**Viewing as** — the team the user treats as theirs in a league: the team they picked, if it is still
in the league; otherwise the league's one **Owned-by-me** team, if exactly one; otherwise none. A team
is never guessed.

## Standings

**Around the league** — the section of the Teams page about every team: Standings (ordered by wins,
then ties, then **Points for**; teams without a **Record** last), This week (**Matchup**), Playoffs
(**Playoff bracket**, once the playoffs start) and Moves (**Recent activity**). Choosing a team in
Standings views it in place of yours without changing **Viewing as**.

**Playoff bracket** — a league's elimination games toward its champion, as rounds in order. Shown in
the Playoffs tab of **Around the league** for providers that send one (ESPN). A game has a winner only
when the provider names one, never because one score is higher. A spot nobody holds yet names the
game that feeds it, or reads "To be decided".

**Seed** — a playoff team's starting position in the **Playoff bracket**, 1 the best.

**Playoff bye** — a round a top **Seed** sits out. Not a **Bye week**, which is an NFL team's.

**Placement game** — a playoff-week game between two playoff teams that are out of the **Playoff
bracket**, or that decides a place below first. It names the place (3rd, 5th) only when certain.
Games between teams that missed the playoffs are not shown.

**Record** — a team's overall wins, losses and ties as its provider reports them, shown as "7–3",
with "–1" added only when ties are above zero. It needs both wins and losses; without both it is
never shown as "0–0", and the standings say "No record yet".

**Points for** — a team's season points as its provider reports them, shown rounded to whole points
with a thousands separator, as "1,142" (halves round up). Sleeper reports it only when whole points
are present, even if hundredths are. When a value is missing the standings say "No points yet".
