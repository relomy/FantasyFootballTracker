# 4. A roster fetch failure throws; an empty roster means a league with no teams

Date: 2026-12-05

## Status

Accepted (decision and ownership consequence amended 2026-12-05, see Amendment)

## Context

`IFantasyProvider.GetRostersAsync` returns a `RosterDto`. Before this decision, a fetch failure and a
genuinely empty league could produce the same value:

- **ESPN** caught every exception from its client and returned `Teams=[]`.
- **Sleeper** returned `Teams=[]` when the rosters payload came back null (a 404 or a `null` body).
  Its HTTP and network errors already propagated as exceptions.

A swallowed failure therefore reached the **League roster snapshot** as `Teams=[]`,
`UnmappedRemainder=0`, which reads as `DataComplete` with zero owners. Both ownership readers then
reported the league as checked and the player as not owned. This contradicts **Availability** in
`GLOSSARY.md`: a league whose ownership could not be determined belongs in the unavailable count, not
the checked denominator (#53).

The snapshot already handles a thrown failure. `LeagueRosterSnapshots` catches a per-league exception
and records `DataAvailable: false`, and both readers treat that league as unavailable (#61). The gap
is only the failures that providers swallow.

Two contract shapes were considered:

1. **Throw on failure.** `GetRostersAsync` throws when it cannot load a league's rosters. A returned
   `RosterDto` always describes rosters that loaded.
2. **Flag on the result.** `RosterDto` gains a `DataAvailable` (or `FetchFailed`) field. Providers
   return an empty roster with the flag cleared.

## Decision

Adopt option 1.

- `GetRostersAsync` never returns an empty `RosterDto` to signal failure. An empty `Teams` means the
  league loaded and has no teams.
- When a provider detects the failure itself (ESPN's client threw; Sleeper's rosters payload is
  null), it throws `ProviderUnavailableException` from `FantasyFootball.Application.Errors`. The
  exception names the provider and league and wraps the cause. Other exceptions, such as Sleeper's
  HTTP errors, may still propagate unwrapped; every non-cancellation exception means "unavailable".
- Cancellation (`OperationCanceledException`) is never converted. It propagates unchanged. The one
  carve-out: a cancellation the caller did not request (an HttpClient timeout) is a failure, not
  cancellation. The shared `ReadTimeout` helper, used by the Sleeper and ESPN schedule readers,
  converts it to a `TimeoutException`, keeping the original as the inner exception; the caller's
  own cancellation still propagates unchanged. This
  holds for every provider catch-all, including the ones that degrade other failures to a fallback
  (league name, waivers, league website cache, ESPN player-name fallback); an architecture test
  enforces it.
- `LeagueRosterSnapshots` remains the single place that converts a per-league failure into
  `DataAvailable: false`. Ownership readers consult only that flag.

  > _Superseded in part by the Amendment (2026-12-05): readers consult the League availability
  > verdict, not the flag._

- The global exception handler maps `ProviderUnavailableException` to **502 Bad Gateway**
  ("Provider unavailable") instead of the generic 500.

Option 2 was rejected for three reasons:

- **It fails open.** Every consumer must remember to check the flag. A consumer that forgets
  reproduces this bug silently. With an exception, a consumer that forgets fails loudly.
- **It duplicates the existing mechanism.** Sleeper already throws on HTTP failure, and the snapshot
  already converts exceptions into availability. Option 2 would add a second failure channel beside
  that one.
- **It widens the wire contract.** The roster endpoint would need a new field, and the web client
  would need to read it, just to say "this response is not real".

## Consequences

- **Ownership:** during a provider outage, the trending **Ownership summary** counts the league as
  unavailable rather than checked. `GET /api/players/{id}/ownership` flags its entry
  `DataIncomplete`. Availability is no longer pushed toward "Available" by data that never loaded.

  > _Superseded in part by the Amendment (2026-12-05): the entry reports `leagueAvailability`,
  > not `DataIncomplete`._

- **Roster endpoint (user-visible):** during an ESPN outage, or when Sleeper returns no roster
  payload, `GET /api/leagues/{provider}/{leagueId}/roster` returns a 502 ProblemDetails instead of
  `200` with no teams. **My team** then shows its existing load-error message instead of an empty
  team list. Sleeper HTTP failures previously surfaced as 500 and still do; only the self-detected
  null payload maps to 502. A Sleeper 404 on rosters is such a null payload, so it changes from an
  empty `200` to a 502. This is accepted: the configured league could not be read. ESPN's malformed
  or missing `teams` array also maps to 502.
- **Users payload (not decided):** Sleeper's client turns a null users payload into an empty list,
  so rosters whose owner is not among the users are dropped. This ADR does not treat that as a
  failure.
- **Provider authors** must not catch-and-empty in `GetRostersAsync`. A new provider that does so
  reintroduces #53. Tests for each provider pin this contract.
- **Reversible at moderate cost:** returning to a flag would change one DTO, two providers, the
  snapshot, and the endpoint. No persisted data depends on this decision.

## Amendment (2026-12-05)

The **League roster snapshot** now decides **League availability** once per player per league, and
every ownership reader works from that verdict instead of the snapshot's flags (#142).

- A fetch failure, formerly `DataAvailable: false`, is League availability Unknown with reason
  **Unavailable league**.
- An incomplete roster without the player, formerly `DataIncomplete`, is League availability
  Unknown with reason **Incomplete roster**.
- `GET /api/players/{id}/ownership` reports each entry's verdict as `leagueAvailability`
  (`state`, plus `reason` when Unknown) in place of `DataIncomplete`.
- A player absent from a complete roster takes the per-league waiver status lookup's answer: Free
  agent, or On waivers with `waiverClearsAt` when known (#172). A lookup that throws, or gives no
  answer for a player, is League availability Unknown with reason **Waiver status unavailable**;
  the endpoint still answers 200. Cancellation propagates.
- ESPN leagues answer from ESPN's own `status` and `waiverProcessDate`: one status-filtered
  `kona_player_info` read of the league's free agents and players on waivers, mapped to canonical
  players through the ESPN player mapper in read-only lookup mode (it learns nothing into the
  crosswalk) and reused for 5 minutes. A player absent from that read,
  or claimed by two entries, gets no answer and reads Unknown (Waiver status unavailable). A 401 or
  other failure of the read is caught and gives no answer for every player; a failed league is not
  read again for a minute.
- The game-started signal (for **Game lock**) reads the lock flags from the same read and never
  throws: a failed read, a player absent from every ESPN league's read, or lock flags that disagree
  is unknown for that player, never "not started". Cancellation propagates.
- Sleeper leagues derive the answer from the league's waiver settings (kept an hour), its
  transactions for the current and previous NFL week (kept 5 minutes, shared with the waiver
  list), the schedule's game days for this week and last, and the game-started signal. Settings it
  cannot decode, a daily-waiver day coded 2 or 3, a transaction round Sleeper answers 404, or a
  game lock no source can tell gives no answer, so the player reads Unknown (Waiver status
  unavailable). A failed settings or transactions read throws to the snapshot, which catches it as
  above; a failed schedule or catalog read, a schedule timeout included (read as a failure, per
  the cancellation rule above), is caught and leaves only the game lock unknown (a
  release-based On waivers still holds). A failed schedule read, a timeout included, is remembered
  process-wide for 10 seconds, so the signal and the lookup share one fetch of a down feed across
  requests in that window. A read the caller itself cancelled is never remembered, and still
  propagates. Concurrent misses may each still fetch, as the cache documents.
- The postseason (`season_type` other than `regular`) applies no Game lock: only releases and the
  daily calendar do, as in the off-season. The schedule feed covers the regular season only.
- The Sleeper waiver list (`GetWaiversAsync`) starts its rounds from the state's `leg`, else its
  `week`, never below 1 (formerly `week`, else 1), so it follows the round Sleeper files
  transactions under.
- The activity feed (`GetActivityAsync`, `GET .../activity`) and the matchup (`GetMatchupAsync`, `GET .../matchup`) follow the same rule: a failed read
  throws and the route answers 502, never an empty feed (#206). A round Sleeper has no payload for
  (404) is a round with no transactions. ESPN's feed reads `mTransactions2` for the league's latest
  scoring period and the ones before it (`weeks` of them, never below the first), through
  `ReadTimeout`, and kept 2 minutes. A failing period fails the whole read with
  `ProviderUnavailableException`, and the route answers 502, and that failure is remembered for
  10 seconds (a read the caller cancelled never is), so a down ESPN is not asked on every poll.
  Sleeper keeps a trade of picks alone; ESPN transactions show no pick data (none observed), so an
  ESPN transaction with no player moves is left out.
- A transaction names its player by ESPN id alone, so the mapper names it from ESPN's public
  player list (`players_wl`, no credentials, kept 24 hours, a failed read remembered 1 minute and
  leaving the id unmapped, never failing the read), then runs its usual name, position and pro
  team fallback. The list loosens no matching rule.
- ESPN's waiver list (`GetWaiversAsync`) now fails rather than returning an empty list: a failed
  transactions read, one failing scoring period included, throws
  `ProviderUnavailableException` and the route answers 502. It reads through the shared
  `ReadTimeout` helper, so an unrequested cancellation is a failure and the caller's own
  cancellation propagates. **My team** shows an error rather than empty roster statuses.
- The game-started signal asks Sleeper's schedule feed about the players ESPN leaves unknown. A
  failed or unusable schedule read is unknown for those players and never throws.
- Sleeper's feed keeps a game `pre_game` after kickoff, so a kickoff guard wraps it (#199), with
  or without ESPN enabled: a player it reads NotStarted becomes Started when ESPN's public pro-team
  schedule (`proTeamSchedules_wl`, one outbound call kept an hour through its own HTTP client: no
  credentials, a 5 second timeout, no retries, no circuit breaker) gives their team a scheduled
  (not to-be-decided) kickoff this week that has passed. A kickoff still to come, a time to be
  decided, a team ESPN does not list (a bye included) or a failed read (kept 10 seconds) leaves
  the answer as read, never Free agent by it. Teams are joined across providers by code, ESPN's
  "Wsh" folded to Sleeper's WAS. A failed read, a timeout included (the 5 second policy timeout
  and an unrequested cancellation alike), is caught under the cancellation rule above; the
  caller's own cancellation propagates and is not remembered.

Preserved:

- **Throw on failure** and the 502 mapping are unchanged.
- `LeagueRosterSnapshots` is still the single place a per-league failure becomes "unavailable".
- Undeterminable ownership is never "not owned".

## Update (2026-12-16)

Update (2026-12-16): Decorations (injury status, bye week) never fail the roster request. When one cannot be determined, each affected player's value reports unknown with a reason, never a read negative. The route is `/roster`.

Update (2026-12-28): **Defense rank** is a decoration too, on `/roster` and `/matchup`. One step
turns a failed read, or one slower than 2 seconds, into unknown (#383).

## Update (2026-12-28)

The playoffs read (`GetPlayoffsAsync`, `GET .../playoffs`) follows the rule: a failed read, or a
payload or bracket shape the provider code doesn't understand, throws and the route answers 502. A
null bracket means the playoffs have not started or the provider shows none, never a failure.
Sleeper (#380) throws the same way; its HTTP failures still answer 500, as on its other routes.

The next matchup (`GET /api/players/{id}/next-matchup`, #385) is all decoration, so its source never
throws for a failed read: the answer is 200 with unknown (read failed, or team unmatched).
