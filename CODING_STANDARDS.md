# Coding standards

Judgement-call rules for reviewing a diff. Report each breach as a finding that names the rule.
Tooling (`.editorconfig`, `Directory.Build.props`, eslint, Prettier, CSharpier, the verify
scripts, the token budget) enforces the mechanical rules; this file holds only what needs a reader.
Domain terms come from `CONTEXT.md`; decisions from `docs/adr/`; web visuals from
`docs/design-system.md`. Sources: PR numbers, ADRs, and pages in the agent wiki (`wiki:`).

## Domain and naming

- **Glossary terms.** Identifiers, test names, UI copy and PR text use `CONTEXT.md` terms, with
  *map* (ESPN reference → canonical id) and *resolve* (canonical id → detail) kept distinct. Drifting
  synonyms blur concepts the glossary separates. [CONTEXT.md "Two verbs"; docs/agents/domain.md]
- **One vocabulary per concept.** A concept carries one name and one value set across backend, web
  and copy (Market tab `"adds"|"drops"` beside `Delta.dir` `"add"|"drop"` was flagged). [#83;
  wiki: Issue 77 standards review]
- **Labels match contents.** A section or group title describes exactly what lands in it. "On the
  move" held only unknown data while its hint promised "mixed". [#83; wiki: Issue 77 spec review]

## Availability honesty

- **Unknown reads as unknown.** A provider failure, missing payload or unconfigured identity
  surfaces as unavailable or incomplete, distinct from a genuine empty result or "not owned". An
  outage that reads as "checked, nothing there" is a false negative. [#106; #108 (ADR 0004 on that
  branch); CONTEXT.md "Availability"]
- **Empty states name their cause.** UI copy separates truly none, not configured, failed and
  can't tell. "None of your players are being dropped" shown after a failed request was flagged.
  [#83; wiki: Issue 77 spec review; wiki: PR 83 bug bash fixes]
- **Owned-by-me `false` is neutral.** It never renders or reasons as "not your team". [ADR 0003
  Consequences; CONTEXT.md "Owned-by-me"]
- **Partial answers degrade visibly.** Leagues that could not be checked leave the denominator and
  appear as an unavailable count; a stale cache result carries a stale indicator. [CONTEXT.md
  "Availability"; ADR 0003 (Sleeper trending)]
- **Caps are visible and counts are real.** A top-N or first-N cut is stated in the UI, and totals
  come from the full set, not the display-limited list. [#83; wiki: Issue 77 spec review (first 10
  drops); wiki: PR 83 bug bash fixes (Targets count)]
- **Learned mappings stay provisional.** Name-match results are never treated as authoritative;
  authoritative wins on conflict, and low-confidence matches are not learned. [CONTEXT.md
  "Crosswalk"; ADR 0002; #109]

## Backend design

- **Providers surface, services decide.** Provider code exposes native data (identity tokens,
  rosters); ownership and "is this mine" decisions live in one application seam. Never infer
  identity from team order, display names or the first configured team. [ADR 0003 Decision 1-2]
- **Failure semantics follow the ADR.** A change to how an ADR-governed path fails (a new status
  code, a newly thrown case) updates that ADR in the same change; contradicting an ADR is stated,
  not silent. #108 mapped a Sleeper 404 to 502 without the ADR saying so. [wiki: Feature ideas
  survey; docs/agents/domain.md]
- **Sequence over flags.** Risky behaviour ships as ordered commits (measure, then act), never a
  runtime toggle; rollback is `git revert`. [ADR 0002 Decision 6]

## Tests

- **Red first.** A bug fix adds a test that failed before the fix, and the PR's Evidence names it.
  [#106; #108; #109; wiki: Token-budget review fixes]
- **Pin the neighbour.** When failure semantics change, a test pins the nearest valid case (a
  genuinely empty league stays empty and successful). [#108]
- **Every new branch is reached.** Each new failure branch and UI state (loading, empty, error,
  no team) has a test that reaches it; an unreachable check is dead code. [#83; wiki: Issue 77 spec
  review "Tests vs AC"; wiki: Feature ideas survey (#108 Sleeper users-null)]
- **Guard deliberate duplication.** Logic copied on purpose (the `index.html` theme bootstrap and
  `theme.ts`) has a test that fails when the copies drift. [#83; wiki: Issue 77 spec review;
  docs/design-system.md "Theme switching"]

## Web UI

- **Token roles.** `positive`/`negative`/`attention` carry product state, `destructive` only system
  failure, `primary` brand emphasis. Computed colours (per-league hues) go through one helper in
  `lib/`. [docs/design-system.md; #83; wiki: Issue 77 standards review]
- **Colour plus text.** Every status pairs colour with a label or icon. [docs/design-system.md
  "Accessibility"]
- **Shared primitives.** Reuse existing primitives and pickers (`TeamPicker`, `Select`) rather than
  a second, locally styled control. [#83; wiki: Issue 77 spec review (Falling "Viewing as" select)]
- **One "mine" path.** Every surface resolves the user's team the same way (Viewing-as pick, else
  owned-by-me) through the shared helpers. Being dropped once ignored Viewing as. [#83; wiki: PR 83
  bug bash fixes; wiki: Issue 77 standards review]
- **Validate stored data.** Values read from `localStorage` or `JSON.parse` pass a guard, and stored
  picks are checked against current data before use. [#83; wiki: Issue 77 standards review; wiki:
  PR 83 bug bash fixes]
- **Touch targets.** Mobile controls are at least 44×44px. [wiki: PR 83 bug bash fixes]

## Gates, scripts and docs

- **Pass gates honestly.** Meet a gate by changing the code. A rename, baseline edit or suppression
  that only makes a gate pass is a violation; fix resource lifetimes rather than suppress. [#83;
  wiki: Issue 77 standards review (rename past the ratchet); #99]
- **Fail loudly.** A script or check fails, or names what it skips, on input it cannot handle;
  silently passing (newline paths split and skipped) hides defects. [#74; wiki: Spec-axis review
  token-budget; #90]
- **One step list.** CI and local runs call the same script; docs point to it instead of restating
  its steps. [#90; #101; wiki: PR 83 bug bash fixes]
- **Docs move with behaviour.** A behaviour change updates the doc that owns it in the same diff.
  CI ran checks the docs never mentioned. [wiki: PR 83 bug bash fixes; #90]
