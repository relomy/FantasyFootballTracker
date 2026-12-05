# 5. Identity-aware ownership — provider-native identifiers, one decision seam

Date: 2026-08-16

## Status

Accepted (decision 2 amended 2026-12-05, see Amendment)

## Context

The tracker aggregates per-league ownership for a player (`PlayerOwnershipService`), but a rostered
player reads the same whether it sits on **my** team or a rival's. Across several leagues the user has
to remember, league by league, which team is theirs. We want a player on the user's own team to read
as **owned-by-me**, while every other case stays exactly as neutral as it is today.

The hard part is establishing *which team is mine* without guessing. Two temptations must be refused
outright: inferring identity from team order, from display names, or from "the first configured team".
None of those is evidence of ownership; each would mislabel a rival's team as mine the moment the
league's shape changed. Identity must come from each provider's **own native identifiers**.

The two supported providers are asymmetric, and that asymmetry is the crux of the feature:

- **Sleeper** is read over a public API with no credentials. The read path exposes *no* caller
  identity, so identity there must be **configured** once by the user.
- **ESPN** is read over a credentialed path: the user already supplies their personal `SWID` cookie to
  read their leagues at all. That credential *is* the user's ESPN identity, so it is **derived** — no
  extra configuration.

This asymmetry is intrinsic, not incidental. It is recorded here so it is a decision rather than
tribal knowledge.

Two Sleeper nuances shape the design:

- **Co-owners.** A Sleeper team can have co-owners (`co_owners` on the roster, currently dropped by
  our model). A co-owned team is still mine and must be recognised.
- **Handle mutability.** A Sleeper `username`/`display_name` is user-editable; only the numeric
  `user_id` is durable. Accepting *either* a handle or an id lets the user choose readability or
  durability, and a stale handle then fails safe (see Consequences).

## Decision

1. **Provider-native identity tokens on the team projection.** `TeamDto` gains an
   **owner identity token** collection — a list, to carry co-owners. Providers only *surface* these
   tokens; they never decide ownership.
   - **Sleeper** — a team's tokens are its `owner_id` plus each `co_owners` entry, and only the
     `user_id` is emitted (see the 2026-12-05 amendment: the per-league users payload has no
     `username`). This requires adding `co_owners` to the
     Sleeper roster model.
   - **ESPN** — a team's tokens are its owner `SWID`s. These are already fetched in the league-website
     metadata but discarded today after resolving a display name; they are threaded up to the team
     projection instead. No new network call.

2. **One decision seam.** The "is this team mine?" comparison lives solely in
   `PlayerOwnershipService`. Provider code stays free of identity logic. The service resolves the
   caller's identity for the entry's provider and sets owned-by-me when that identity is contained in
   the owning team's owner identity tokens.

   > _Superseded in part by the Amendment (2026-12-05): the comparison no longer lives in
   > `PlayerOwnershipService`; it lives in the Owned-by-me matcher._

3. **Identity sourcing is per provider, encapsulated once.** The caller's own identity token for a
   provider is resolved behind a single application seam (`IMyTeamIdentity`): Sleeper returns the
   configured `MyTeams.sleeper` user_id (a handle is first resolved to one); ESPN returns the existing `Espn.Swid` credential. This is the
   only place the Sleeper-configured / ESPN-derived asymmetry lives. The application layer defines the
   seam; the infrastructure layer implements it (it is the only layer that can see both the
   `MyTeams` config and the ESPN credential options).

4. **Additive configuration.** A new `MyTeams` section, sibling to `Leagues`, which is left untouched.
   For v1 it carries Sleeper only:

   ```jsonc
   "MyTeams": {
     "sleeper": "your_handle_or_user_id"   // a handle is resolved once to a user_id
   }
   // ESPN identity is taken from Espn.Swid; no MyTeams.espn entry for v1.
   ```

5. **Output contract — a plain boolean, no tri-state.** Each ownership entry
   (`PlayerOwnershipEntryDto`) gains a boolean **owned-by-me** flag (`true` only on a configured
   match, `false` in every other case) and surfaces the owning team's owner identity tokens. There is
   deliberately **no** nullable/tri-state: the disambiguating information (the raw tokens, plus
   whether an identity is configured for the provider) is already on the wire, so an out-of-scope
   future "available to me" filter can reconstruct mine/other/unknown without a data-model change.

6. **Failure handling — no-match is normal, not an error.** A configured identity that matches no team
   in a league is a neutral outcome, logged at `Information` for diagnosis of a typo or stale handle.
   No startup validation call is made against live leagues.

## Consequences

- **Adoption is opt-in and non-disruptive.** With no `MyTeams.sleeper` configured and (for ESPN) no
  credential, every entry's flag is `false` and the display is byte-for-byte what it is today.
  Aggregate phrasing ("Owned in 1 of 3 leagues") is unaffected — it never consulted identity.
- **A `false` flag is neutral, never an assertion of "not your team".** This is a binding UI
  constraint carried into implementation: the absence of a match is not evidence of non-ownership.
- **A stale Sleeper handle fails safe.** Rename your account and the configured handle stops matching:
  the team quietly reverts to neutral. It never mislabels another manager's team as mine, because a
  handle resolves to a user_id only while the handle still belongs to that account. Configuring the
  durable `user_id` avoids the revert entirely.
- **Small new interface surface.** `TeamDto` and `PlayerOwnershipEntryDto` each grow, the Sleeper
  roster model regains `co_owners`, and a one-method identity seam is added. Neither provider makes a new
  network call; the identity seam makes one (a Sleeper handle lookup, see the amendment).

## Amendment (2026-12-05)

Decision 2 is superseded in part. The "is this team mine?" comparison no longer lives in
`PlayerOwnershipService`. It moves into one dedicated Application module, the **Owned-by-me matcher**.
Both the ownership path and the roster path call it, so roster teams can carry owned-by-me too.

Reasons:

- The web's Viewing-as fallback (exactly one owned-by-me team in a league) could never fire. `TeamDto`
  carried no owned-by-me flag, so the web had nothing to count.
- The player-search "being dropped" view applied a looser rule than My team and Market. #46 ("never
  guess") requires one rule across views.

Preserved:

- **One decision seam.** The comparison still lives in exactly one place. The matcher replaces
  `PlayerOwnershipService` as that place; it is not a second one.
- **Provider code stays free of identity logic.**
- **Decision 5's plain-boolean contract** is unchanged.

## Amendment (2026-12-05): handles resolve to user_ids

Sleeper's `GET /v1/league/{id}/users` returns `user_id` and `display_name` but no `username`, so the
original "emit both user_id and username tokens" never matched a configured handle (#140). Decision 1
(Sleeper), 3 and 4 change; the matcher, the boolean contract and the one decision seam do not.

- **Teams carry only `user_id` tokens.** `display_name` is never a token: it is not unique and another
  manager can pick a team name that looks like your handle.
- **`IMyTeamIdentity` resolves the handle.** A numeric `MyTeams.sleeper` is a `user_id`, used as-is
  with no network call. Anything else is resolved once with `GET /v1/user/{handle}` and cached. A
  failed lookup logs a warning, reads as no identity (neutral) and is retried after 5 minutes; it is
  never treated as a permanent answer. The seam is therefore async (`GetIdentityTokenAsync`), as is the matcher's
  `ForAsync`. Providers still do not depend on the seam.
- **One small network call returns**, only for a configured handle, once per process. A failed or
  not-found lookup is remembered for 5 minutes (so one request does not look up per league and team),
  then retried. Timeouts and malformed bodies count as failures; caller cancellation still
  propagates. The lookup builds its HTTP client per call from `IHttpClientFactory`.
- **Resolved once per league, not per team.** The matcher's `ForAsync(provider)` awaits the seam
  once and returns a synchronous `MyIdentity` that judges any number of teams.
