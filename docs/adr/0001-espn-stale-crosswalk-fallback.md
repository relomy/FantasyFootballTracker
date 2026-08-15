# 1. ESPN mapper falls back to name matching on a stale crosswalk hit

Date: 2026-08-14

## Status

Accepted

## Context

Mapping an ESPN player reference to a canonical internal player runs a protocol:
crosswalk the ESPN id → resolve the internal id to player detail → (when a name is present)
fall back to name matching → learn the discovered mapping.

The crosswalk can return an internal id that no longer exists in the current Sleeper snapshot — a
*stale* mapping (the snapshot was rebuilt and that id was retired or changed). Before the
`EspnPlayerMapper` extraction, the roster path treated a crosswalk hit as terminal: if resolving the
mapped id yielded nothing, the player was silently dropped as unmapped, even when a usable name was
available on the reference.

## Decision

When the crosswalk hits but resolving the mapped internal id returns null, and the reference carries
a name, the mapper falls back to name matching (same path as a crosswalk miss). The outcome is then
labeled from the fallback result (`FallbackHit` / `FallbackMiss`), not `Unmapped`.

## Consequences

- A stale crosswalk entry no longer drops a player that name matching could recover. Strictly more
  players mapped than the prior behavior.
- The recovery is **masking**: a stale crosswalk entry is silently worked around rather than
  surfaced. We accept reduced visibility into crosswalk drift in exchange for correct rosters. The
  per-player mapping metrics still distinguish crosswalk hits from fallback hits, so drift remains
  observable in aggregate.
- Id-only references (waivers, or rosters with a blank name) cannot recover this way and stay
  `Unmapped` — there is no name to match on.
