# Context Glossary

Canonical vocabulary for FantasyFootballTracker. Glossary only — no implementation detail.

## Players

**Canonical internal player id** — the app's single source-of-truth id for a player. Sourced from
the Sleeper players payload. Every provider's players are ultimately expressed in these ids.

**ESPN player reference** — what ESPN gives us for a player at a call site. Always carries an
**ESPN player id**; on rosters it also carries name, position, and pro team, but on waiver
transactions it carries the id *alone*. The available fields differ by call site, which is why
mapping cannot always fall back to name matching.

**Crosswalk** — the mapping from an **ESPN player id** to a **canonical internal player id**. Has
two sources: the authoritative one built from the Sleeper payload's `espn_id`, and a *learned*
sidecar of mappings discovered by name-matching fallback.

**Player mapping** — turning an **ESPN player reference** into a canonical internal player. The
full protocol is: crosswalk the id → resolve the internal id to player detail → (only when a name
is present) fall back to name matching → learn the discovered mapping back into the crosswalk.

## Two verbs, kept distinct

**Map** — ESPN player reference → canonical internal player id. The direction the crosswalk and the
`EspnPlayerMapper` work in.

**Resolve** — canonical internal player id → player detail (name/position/team), read from the
Sleeper snapshot. The direction `IPlayerResolver` works in.

Keeping *map* and *resolve* separate avoids two things both being called a "resolver."
