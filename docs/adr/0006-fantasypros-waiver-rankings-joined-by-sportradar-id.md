# 6. FantasyPros waiver rankings as a cached expert signal, joined by Sportradar id

Date: 2026-12-08

## Status

Accepted

## Decision

Market's waiver view shows FantasyPros' weekly consensus **Waiver ranking**s, fetched per position
(QB, RB, WR, TE, DST; PPR) for Sleeper's current NFL week through a server-side cache refreshed at
most every 6 hours, serving the last good copy with a stale flag when a refresh fails (as ADR 0003
does for trending). Ranked players are joined to the **Canonical internal player id** by FantasyPros'
`sportsdata_id`, which equals the Sleeper catalog's `sportradar_id`; team defenses join by team code.
Rankings are an expert-opinion signal, kept separate from Sleeper trending and never merged with it.

Having no ranking to show is not an HTTP error. As trending does, the endpoint answers 200 and names
the state:

- `ready`: any other set of position states, including a mix of `notPublished` and `unavailable`.
  `isStale` says some position serves a stale copy; `lastUpdatedUtc` is the oldest fetch time of the positions
  that have ranks, and is left out when none has.
- `notConfigured`: no API key. FantasyPros is not called.
- `offseason`: Sleeper has no current regular-season week. FantasyPros is not called.
- `notPublished`: every position is `notPublished`.
- `unavailable`: Sleeper's NFL state could not be read, or every position is `unavailable`.

Each position of a `ready` answer has its own state:

- `ready`: its ranking. A failed refresh serves the last good copy, with the position's `isStale`.
- `notPublished`: the ranking is empty, answers 404 or names another week. Last week's is never
  served as this week's.
- `unavailable`: the read failed (a payload naming no week included) and there is no good copy, or a
  refresh failed and the earlier copy ranked nobody.

A failed ranking read counts as that window's attempt: it is not retried for 6 hours.

## Considered Options

- **Parse publisher articles for FAAB bids** — rejected: no publisher offers FAAB as data, terms are
  ambiguous, and article markup changes weekly. The app shows no FAAB figures.
- **One overall list** — rejected: the free tier returns 10 players per call, so only per-position
  lists are complete enough; positions are not merged into an order the experts never gave.
- **Join by Yahoo id or name** — rejected: Sleeper's `yahoo_id` was null for most waiver-level
  players in the 2026-12-08 probe; name + team + position is only a fallback.

## Consequences

- The Sleeper catalog must keep `sportradar_id`.
- The free tier's 10-per-position cap and the 50-call daily quota bound the design; the `tag` field
  is ignored until its meaning is confirmed.
- A missing API key disables the view, not the app.
- The rankings keep their own cache, not the shared TTL cache: that one drops an expired value, so
  it cannot serve a stale copy, and lets concurrent misses each load, spending quota.
- The record of attempts is in memory, so each restart or deploy can cost up to 5 calls, within the
  quota.

## Amendment (2026-12-08): the Expert panel seam and reading the public page JSON

- Waiver ranks serves one **Expert panel** per request: FantasyPros (as above) and The Fantasy
  Footballers. The module reaches each through an internal Expert panel feed seam inside the module,
  not an Application-layer port. The module keeps the cache, the record of attempts (now per panel and
  week), stale copies, matching, availability and the states. `notConfigured` and every other state
  are per panel.
- The endpoint takes `?panel=` (`fantasyPros` or `fantasyFootballers`, any case). A missing value
  means FantasyPros, so existing callers keep working; an unknown value, including an empty or numeric
  one, is a 400 problem answered by the endpoint itself, before the module is called.
- The rejection of parsing publisher articles does not forbid reading the JSON that the Fantasy
  Footballers' public rankings page embeds for any visitor: it is structured data, not article markup,
  and an unreadable page reads as `unavailable` for that panel only.
- The Fantasy Footballers' list carries no ids, so name + team + position, normalised for accents,
  punctuation and suffixes, is its primary join. Matches stay provisional; an unmatched player is kept.
- The embedded page data is read at request time and cached in memory. It is never stored in the
  repo: fixtures are synthetic.
- Superseded: the sentence "The app shows no FAAB figures" (Considered Options) no longer holds for
  every Expert panel that offers one.
