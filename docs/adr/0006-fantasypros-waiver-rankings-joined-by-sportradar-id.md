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
