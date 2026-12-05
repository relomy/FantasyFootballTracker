# 2. ESPN crosswalk metadata drift — reject the hit on hard position drift

Date: 2026-08-15

## Status

Accepted

## Context

On a crosswalk hit, the mapper compares the ESPN reference's metadata (position, pro team) against
the resolved Sleeper player detail. When they disagree — the crosswalk says RB, the ESPN reference
says WR — the mapper today logs the mismatch at debug and **still returns the mapping as a clean
`CrosswalkHit`** (`EspnPlayerMapper.Map`).

Drift is a signal the crosswalk entry may be wrong. Two distinct failures wear the same symptom:

- **Recycled / wrong authoritative id.** Sleeper's `espn_id` payload points at the wrong player. The
  authoritative crosswalk is rebuilt from Sleeper every snapshot, so this is rare and self-healing —
  and not fixable locally beyond declining the hit.
- **Poisoned learned entry.** A prior name-match stuck the wrong same-named player into the learned
  sidecar (see the "Learned crosswalk" provisional entry in `GLOSSARY.md`). It is sticky and never
  self-corrects — the more dangerous case, owned by issue #21.

**The signal is not trustworthy as written.** ESPN maps team defenses to position `"DST"`
(`EspnApiClient.MapEspnPosition`, positionId 16); Sleeper stores them as `"DEF"`. The drift check is
raw `OrdinalIgnoreCase` string equality, so **every defense already logs a false mismatch today**, and
pro-team comparison adds more noise (free agents, byes, mid-week trades). Any action built on the raw
comparison would reject 100% of defenses. Normalizing the signal is therefore a prerequisite, not a
detail.

## Decision

Detection is source-agnostic; the *response* branches by provenance. In order:

1. **Normalize the drift signal first (prerequisite, no behavior change).** Collapse known-equivalent
   position classes (DST ≡ DEF; audit the rest of `MapEspnPosition`'s outputs against Sleeper's
   vocabulary) and canonicalize team codes. This ships on its own and removes the false-defense noise
   regardless of anything below.

2. **Define drift by position *class*.** Hard drift = the normalized position class changed. Team-only
   change is **soft** (log, never act). A **missing** `reference.Position` (id-only waiver references
   carry none) is **not drift** — "can't tell", never reject.

3. **The crosswalk reports provenance on a hit** — `{Authoritative | Learned}`. The distinction
   already exists inside `SleeperBackedPlayerIdCrosswalk` (catalog checked before the learned sidecar);
   the return signature currently discards it.

4. **On hard drift, reject the crosswalk hit and fall through to name matching** (same recovery path as
   ADR-0001's resolve-null case), routed by provenance:
   - **Learned** → quarantine / invalidate the sidecar entry (handed to #21's lifecycle), reject, run
     name fallback.
   - **Authoritative** → reject, run name fallback, **do not learn** the result (the authoritative
     entry returns next snapshot anyway, and the crosswalk already refuses to overwrite the catalog).
     Emit a distinct `drift.authoritative.rejected` signal — the only indicator that Sleeper's payload
     itself is wrong, which cannot be fixed in-app but may be reported upstream.

5. **Telemetry.** Add `drift.hard` / `drift.soft` counters tagged `source={authoritative|learned}`,
   plus `drift.authoritative.rejected` and `drift.learned.quarantined`. The existing
   fallback/unmapped counters carry the *recovery* outcome after a reject — do not double-count.

6. **No feature flag.** This app has a single operator who controls deploys; a runtime toggle would be
   standing indecision in the hot path. Rollback is `git revert`. The "measure before acting" value is
   bought by **sequencing**, not a flag: land step 1 (normalize + always-on metrics) first, watch the
   real `drift.hard` volume in the logs, then land the reject action (step 4) as a separate commit.
   That observation window is a deliberate manual pause between commits.

## Consequences

- **Fewer players mapped than log-only, by design.** After rejecting a drifting hit, a named reference
  whose name match also fails becomes `Unmapped` / `FallbackMiss` instead of a wrong `CrosswalkHit`.
  Accepted: a hit whose position class contradicts the reference and has no name match is exactly where
  trusting it is most dangerous. Id-only waiver references are unaffected — they carry no position, so
  step 2 never rejects them.
- **New interface surface.** The crosswalk lookup grows a provenance-bearing return shape. Small — the
  information already exists at the branch.
- **Interlocks with #21 but stays separable.** This ADR owns detection and the reject-to-fallback
  decision, which applies to *both* provenances. #21 owns the learned-entry lifecycle
  (quarantine / expiry / correction). They couple only at the "learned + hard drift → quarantine" seam;
  keeping them apart keeps each reversible.
- **Depends on the normalization work item.** Until step 1 lands, the drift signal is noise and none of
  the later steps are safe to build on.
