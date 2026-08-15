# Context Glossary

Canonical vocabulary for FantasyFootballTracker. Glossary only — no implementation detail.

## Players

**Canonical internal player id** — the app's single source-of-truth id for a player. Sourced from
the Sleeper players payload. Every provider's players are ultimately expressed in these ids.

**Player search hit (`PlayerLite`)** — the minimal player projection returned by search
(`/api/players/suggest`): id, full name, position, NFL team. Deliberately lightweight so
suggest payloads stay small; it does *not* carry enrichment fields.

**Player detail (`PlayerDetail`)** — the fuller per-id projection returned by
`/api/players/{id}`. Carries every **Player search hit** field plus Tier-1 enrichment: injury
status, bye week, and age/experience. Both are projections of the same catalog snapshot — search
projects to `PlayerLite`, detail-by-id projects to `PlayerDetail` — so the two never disagree on
the shared fields. Tier-1 fields are parsed from the already-downloaded bulk Sleeper payload; bye
week is not present there and is left unset pending a separate source.

**ESPN player reference** — what ESPN gives us for a player at a call site. Always carries an
**ESPN player id**; on rosters it also carries name, position, and pro team, but on waiver
transactions it carries the id *alone*. The available fields differ by call site, which is why
mapping cannot always fall back to name matching.

**Crosswalk** — the mapping from an **ESPN player id** to a **canonical internal player id**. Has
two sources of differing trust:

- **Authoritative crosswalk** — built from the Sleeper payload's `espn_id`. Ground truth.
- **Learned crosswalk** — mappings *discovered* by name-matching fallback. **Provisional**: each
  entry is an unverified guess that a name match was correct, not an asserted fact. A learned entry
  can be wrong (e.g. two players share a name) and, once written, is treated on later lookups exactly
  like an authoritative hit — a wrong guess becomes indistinguishable from truth.

The authoritative source always wins over the learned source on conflict.

**Unmapped player** — an **ESPN player reference** the protocol could not turn into a canonical
internal player (no crosswalk entry, and either no name to fall back on or name matching missed).
Unmapped players are *dropped* — they do not appear on the roster or waiver output at all. Line "every
provider's players are ultimately expressed in these ids" holds only for the *mapped* subset; the
unmapped remainder is silently absent, not represented by a placeholder id.

**Player mapping** — turning an **ESPN player reference** into a canonical internal player. The
full protocol is: crosswalk the id → resolve the internal id to player detail → (only when a name
is present) fall back to name matching → learn the discovered mapping back into the crosswalk.

**Waiver player set** — mapping a batch of ESPN player ids yields a *set of distinct canonical
players*, not a list of transactions. When two ESPN ids collapse to the same canonical player, the
duplicate is suppressed. The unit is "which players", not "how many moves" — a waiver batch is not a
faithful record of individual transactions.

## Two verbs, kept distinct

**Map** — ESPN player reference → canonical internal player id. The direction the crosswalk and the
`EspnPlayerMapper` work in.

**Resolve** — canonical internal player id → player detail (name/position/team), read from the
Sleeper snapshot. The direction `IPlayerResolver` works in.

Keeping *map* and *resolve* separate avoids two things both being called a "resolver."
