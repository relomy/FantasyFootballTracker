# Coding standards

Judgement-call rules for reviewing a diff. Report each breach as a finding that names the rule.
Tooling (`.editorconfig`, `Directory.Build.props`, oxlint, Prettier, CSharpier, the verify
scripts, the token budget) enforces the mechanical rules; anything a fixed pattern can check
belongs in a check, not here. Each rule cites its source: a PR, an ADR or a repo doc.

## Domain and naming

- **Glossary terms.** Identifiers, test names, UI copy and PR text use `GLOSSARY.md` terms, per
  `docs/agents/domain.md`; synonyms blur concepts the glossary separates, such as *map* and
  *resolve*. A change that shows users a new concept adds its `GLOSSARY.md` entry in the same diff.
  [#281; GLOSSARY.md "Two verbs"]
- **One vocabulary per concept.** A concept carries one name and one value set across backend, web
  and copy. [#83]
- **Labels match contents.** A section or group title describes exactly what lands in it. [#83]

## Availability honesty

- **Unknown reads as unknown.** A provider failure, missing payload or unconfigured identity
  surfaces as unavailable or incomplete, distinct from a genuine empty result or "not owned". An
  outage that reads as "checked, nothing there" is a false negative. [#106; ADR 0004; GLOSSARY.md
  "League availability"]
- **Empty states name their cause.** UI copy separates truly none, not configured, failed and
  can't tell. [#83]
- **Owned-by-me `false` is neutral.** It never renders or reasons as "not your team". [ADR 0005
  Consequences; GLOSSARY.md "Owned-by-me"]
- **Partial answers degrade visibly.** Leagues that could not be checked leave the denominator and
  appear as an unavailable count; a stale cache result carries a stale indicator. [GLOSSARY.md
  "Ownership headline"; ADR 0003]
- **Caps are visible and counts are real.** A top-N or first-N cut is stated in the UI, and totals
  come from the full set, not the display-limited list. [#83]
- **Learned mappings stay provisional.** Name-match results are never treated as authoritative;
  authoritative wins on conflict, and low-confidence matches are not learned. [GLOSSARY.md
  "Crosswalk"; ADR 0002; #109]

## Backend design

- **Providers surface, services decide.** Provider code exposes native data (identity tokens,
  rosters); ownership and "is this mine" decisions live in one application seam. Never infer
  identity from team order, display names or the first configured team. [ADR 0005 Decision 1-2]
- **Failure semantics follow the ADR.** A change to how an ADR-governed path fails (a new status
  code, a newly thrown case) updates that ADR in the same change. [ADR 0004; docs/agents/domain.md]
- **Sequence over flags.** Follow ADR 0002 Decision 6 beyond the crosswalk: one operator controls
  deploys, so a runtime toggle is standing indecision. [ADR 0002 Decision 6]
- **Wire states build only valid.** A DTO whose states are mutually exclusive has a private
  constructor and one named factory per state, matching the web union, so no invalid combination
  can be built (`LeagueAvailabilityDto`). [#147]

## Tests

- **Red first.** A bug fix adds a test that failed before the fix, and the PR's Evidence names it.
  [#106; #108; #109]
- **Pin the neighbour.** When failure semantics change, a test pins the nearest valid case (a
  genuinely empty league stays empty and successful). [#108]
- **Every new branch is reached.** Each new failure branch and UI state (loading, empty, error,
  no team) has a test that reaches it; an unreachable check is dead code. [#83; #108]
- **Guard deliberate duplication.** Logic copied on purpose (the `index.html` theme bootstrap and
  `theme.ts`) has a test that fails when the copies drift. [#83; docs/design-system.md "Theme
  switching"]
- **Pin preserved guarantees.** When a change claims to keep an existing invariant (concurrency, ordering, a single fetch, a status mapping), a test must fail if that invariant breaks. [#125]

## Web UI

- **Design system.** Token roles, colour plus text and shared primitives follow
  `docs/design-system.md`; lint sees class names, not whether a colour's role fits the state it
  marks. Computed colours (per-league hues) go through one helper in `lib/`. [#83]
- **One "mine" path.** Every surface resolves the user's team the same way (Viewing-as pick, else
  owned-by-me) through the shared helpers. [#83]
- **Validate stored data.** Values read from `localStorage` or `JSON.parse` pass a guard, and stored
  picks are checked against current data before use. [#83]

## Gates, scripts, docs and PRs

- **Pass gates honestly.** Meet a gate by changing the code. A rename, baseline edit or suppression
  that only makes a gate pass is a violation; fix resource lifetimes rather than suppress. [#83;
  #99]
- **No URL literals in code (S1075).** External base addresses live in appsettings.json under
  `ExternalApis` and are read with `ExternalApiUrls.Require`. Do not split a literal
  (`UriBuilder`, `$""` without placeholders) or suppress S1075. Set the base on the named
  `HttpClient` and send relative paths; a host inside a placeholder string is still a literal.
  [#243]
- **Fail loudly.** A script or check fails, or names what it skips, on input it cannot handle;
  silently passing hides defects. [#74; #90]
- **Every gate has a canary.** A new or changed gate ships with a test that feeds the real tool a
  known violation and fails if the gate lets it pass; a green gate proves nothing alone. [#170; #175]
- **One step list.** CI and local runs call the same script; docs point to it instead of restating
  its steps. [#90; #101]
- **Docs move with behaviour.** A behaviour change updates the doc that owns it in the same diff,
  and re-reads each `GLOSSARY.md` definition it touches: the term existing is not the definition
  still holding. [#90; #147]
- **Call out contract changes.** A change to an existing endpoint's status code or response shape,
  or to user-facing UI text, is named under Merge Danger in the PR body. [#108; ADR 0004
  Consequences]
