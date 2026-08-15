# 2. ESPN crosswalk metadata drift — log vs reject

Date: 2026-08-15

## Status

Proposed

## Context

On a crosswalk hit, the mapper compares the ESPN reference's metadata (position, pro team) against
the resolved Sleeper player detail. When they disagree — ESPN says WR/BUF, Sleeper says RB/NYJ — the
mapper logs the mismatch at debug and **still returns the mapping as a clean `CrosswalkHit`**
(`EspnPlayerMapper.Map`).

Drift is a signal that the crosswalk entry may be wrong. Two ways it goes wrong:

- **Recycled ESPN id.** ESPN reassigns a player id across seasons; the crosswalk still points at last
  season's canonical player. The resolved detail is a real, valid player — just the wrong one — so
  nothing downstream notices.
- **Bad learned entry.** A prior name-match mapped the wrong same-named player into the learned
  crosswalk (see the "Learned crosswalk" provisional entry in `CONTEXT.md`). Later lookups hit it as a
  clean `CrosswalkHit` and the drift is the only remaining tell.

The open question: **is a mapping that contradicts the reference's own position/team allowed to
stand?** Today the answer is yes (log only). The alternative is to treat sufficiently large drift as
a reason to reject the crosswalk hit and fall through to name matching (which re-derives the mapping
from the reference's own name + metadata).

## Decision

*Undecided.* Options on the table:

1. **Log only (status quo).** Drift is observability, never control flow.
2. **Reject on hard drift, fall back to name matching.** Treat a position class change (e.g. WR↔RB,
   or offense↔DST) as disqualifying: discard the crosswalk hit, run name fallback, and — because the
   original entry is suspect — do *not* trust the existing learned entry for it.
3. **Reject on hard drift and quarantine the entry.** As (2), plus mark the offending learned entry
   so it stops being served until re-verified.

Position-class drift is a stronger signal than pro-team drift (players change teams constantly;
players rarely change position). Any reject rule should key on position class, not team.

## Consequences

- Rejecting on drift is **hard to reverse in behavior**: once callers rely on drift-driven correction,
  loosening it silently re-admits wrong mappings. Hence an ADR rather than a quiet code change.
- Log-only keeps the mapper simple and never *loses* a mapping to an over-eager rule, at the cost of
  trusting entries the data itself contradicts.
- Rejecting interacts with the learned crosswalk's first-write-wins stickiness: without option (3),
  rejecting the hit fixes the current call but leaves the poisoned entry to mislead the next one.
  This ADR should be decided together with the learned-crosswalk correction work.
