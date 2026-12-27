# Testing and local checks

## Frontend verification

Run `npm run verify` in `web/`. `web/scripts/verify.mjs` is the step list, and CI's Frontend job
calls the same command, so change steps there only. It stops first if `web/node_modules` is
missing (run `npm ci`), then at the first failure. The touched-code ratchet needs a base:
`VERIFY_BASE_REF`, else `FACTORY_DIFF_BASE`, else `origin/main`. With none, verify fails before any
step; set `VERIFY_BASE_REF=<base commit>` or run `git fetch origin`. It has no `dotnet` steps;
backend checks live in CI's Backend job (see `docs/agents/dotnet-sandbox.md`).

## Browser checks

Playwright specs in `web/e2e/` check the UI in a real browser against mock data. What to run, and
when, is in the `run-ui` skill (`.agents/skills/run-ui/SKILL.md`); this section is the contract.

- **Not in `npm run verify`.** The specs need a Chromium and a dev server, and no CI job runs them
  (a decision on #169).
- **Projects.** A 390px phone and a 1440px desktop, each light and dark (`e2e/browser.ts` holds
  the viewports, mock ports and theme key, and the page setup the scripts share).
- **What a spec asserts.** Key text, injury badges and "W · {day}" waiver tags; that the main
  controls on My team, Market, Players, the league page and player detail can be clicked and do
  something; `scrollWidth <= innerWidth`; the applied theme. A page runs with the clock at
  `MOCK_NOW`, and fails on an uncaught page error or an `/api` answer of 400 or more.
- **A spec that cannot fail checks nothing.** Break the behaviour it covers, watch it fail, then
  restore.
- **`capture:ui`** (screenshots) prints `FAIL` and exits 1 when any step fails, and never skips one.

Mock-data mode is `VITE_USE_MOCK=true`, set by `web/.env.mock` (`vite --mode mock`). The dev
server answers `/api/*` from `web/src/mock/`. It is dev-server only: `vite build` fails while the
flag is set, and the server refuses a non-empty `VITE_API_BASE`. Each route's DTO is named in
`src/mock/routes.ts`, so a handler returning the wrong shape fails `tsc -b`. Fixture rules:

- Typed against `src/types/dtos.ts`, so a DTO change that leaves a fixture stale fails `tsc -b`.
- Named for the API contract: one file per endpoint family under `src/mock/fixtures/`. League
  states derive from the rosters; a variant is a minimal delta (one entry in `verdicts`), not a copy.
- Synthetic data only, in fixtures, screenshots and PR text: invented names, `mock-` league ids.
  Never a real league id, team, user or email.
- A path with no fixture answers a 404 that names it, and a spec fails on it.
- A new DTO field or availability state goes into the fixtures and a spec in the same diff.
- Screenshot evidence for a UI PR: its body shows each changed state. `pr:screens` adds them, and a
  body that already shows them satisfies the rule. Show dark; show light only when the change
  touches theme code. Show each changed state on its real route from the fixtures; when they can't
  express it, show an isolated render labelled as isolated; otherwise the PR states the gap.
- Scripts read pages and players from the fixtures (`defaultLeague`, `featuredPlayer`), never
  hard-code their ids.

`web/scripts/pr-screens.test.mjs` tests the PR-screenshot publisher's git logic against temporary
repos, including that it leaves `pr-<n>/<name>/` subfolders alone.

## Frontend lint rules

`npm run lint` runs oxlint, pinned exactly, with `web/.oxlintrc.json`. It extends ts-standard
(`web/package.json` pins the tag): the base (correctness, suspicious and perf at error, the
`quality/*` rules, `ts-standard/max-llm-tokens`, the five `no-unsafe-*` rules,
`no-floating-promises`, `no-misused-promises` and `await-thenable` on `.ts`/`.tsx`,
`no-unnecessary-type-assertion` on `.ts`, and outside tests 200 lines and complexity 40 per
function), the React
preset (rules-of-hooks, exhaustive-deps as a warning) and the Vite preset (only-export-components on
`.jsx`/`.tsx`). Local entries keep what `web/` enforced before: complexity 20, unicorn's correctness
rules, the type-aware correctness rules the base turns off (such as `unbound-method`),
`no-floating-promises` and `await-thenable` on `.js`/`.mjs`, and an
owned-by-me guard: `no-restricted-properties` allows `.ownedByMe` reads only in
`src/hooks/useViewingAs.ts`, the single Viewing-as rule (ADR-0005). Its message shows as `help:` in
the default output, not with `-f unix`. On `.ts`/`.tsx` it also enforces the rules ESLint did until
#167, with ESLint's options. The only exemptions are `no-await-in-loop` in
`scripts/capture-ui.mjs` and the CSS and jest-dom side-effect imports. ts-standard's
`max-llm-tokens` does not replace the token budget below, which is stricter.
`options.typeAware` runs the type-aware rules (such as `no-implied-eval`) through `oxlint-tsgolint`,
pinned exactly, against `web/tsconfig.json`; an invalid tsconfig shows as `tsconfig-error`. Fix the
code before disabling. `web/lint-rules/type-aware.test.js` lints floating-promise fixtures (`.ts`
and `.mjs`) in `web/lint-rules/fixtures/type-aware/` (excluded from `npm run lint`) and fails unless
the type-aware rule reports each. `web/lint-rules/preserved.test.js` does the same for the local rules
the presets
lack: the owned-by-me guard, the complexity floor of 20, `no-non-null-assertion` and the cast ban.
Both also fail if a rule reports below error, which `npm run lint` would pass.

`web/tsconfig.json` extends ts-standard's base tsconfig, including `noUncheckedIndexedAccess`, for
tests too: narrow or handle a missing element; tests can use vitest's `assert` to narrow. Prettier
uses ts-standard's config through the `prettier` key in `web/package.json`.

`web/lint-rules/local.js` holds the custom rules, loaded as the oxlint JS plugin `local` and tested
with oxlint's `RuleTester` in `local.test.js` (run by `npm run test:run`):

- `local/no-raw-colour`: no Tailwind palette classes or raw hex; use semantic tokens. Hex is flagged
  when a string is exactly a 6 or 8 digit hex, inside a bracketed class (`bg-[#fff]`, any length), or
  a 3, 4, 6 or 8 digit hex used as a JSX attribute value or object property value (`fill="#fff"`,
  `{ color: "#fff" }`). Other text such as "Rank #123" is not flagged.
- `local/require-disable-description`: every `eslint-disable` or `oxlint-disable` ends with
  ` -- <reason>`.
- `local/default-export-matches-file`: a `.tsx` default export under `src/` is named after its file.
- `consistent-type-assertions` set to never: no `as` outside tests (`as const` is fine).
- `no-non-null-assertion`: no `x!`, tests included. Throw a clear error on a missing value; tests
  narrow with vitest's `assert` or `src/test/dom.ts` (`closestOrThrow`, `parentOrThrow`).

The touched-code ratchet (`.github/complexity-ratchet-web/`) measures with oxlint and
`web/oxlint.ratchet.json`. It fails, naming the file, on a parse error, an unreadable complexity
report, or any other diagnostic, rather than measuring nothing. Like the backend ratchet, it
compares the working tree, staged, unstaged and untracked files included, with its merge-base with
`origin/main`, so `npm run verify` before committing answers as CI will; CI checks out a clean
commit, so there it reads the commit. `--head <rev>` compares a committed revision instead.
`ratchet.test.mjs` puts an over-limit function in a temporary repo, committed, uncommitted, staged
and in a new untracked file, and fails unless `ratchet.mjs` rejects each. The ratchet skips the
deliberate violations in `web/lint-rules/fixtures/`, as lint does.

## Backend correctness checks

Run the same backend verification command used by CI, from the repository root:

```sh
sh scripts/verify-backend.sh
```

`scripts/verify-backend.sh` owns the step list: audited dependency restore, tool restore, Release build, complexity
floor, script build (file-based scripts are in no solution), solution tests, complexity-tooling
tests, touched-code ratchet, and CSharpier check. It stops at the first failure and names the failed
step; it never skips a gate. A test that hangs for 2 minutes is aborted with a hang dump and fails
the test step; the bound is `HANG_TIMEOUT` in `scripts/verify-backend.sh`. Fetch `origin/main` first
if the clone lacks that ref, or set `VERIFY_BASE_REF` to the base commit; both verify scripts pass
it to their ratchet as `--base` (`.factory.json` does this with the factory's diff base). Full
verification is explicit; the pre-commit hook remains the fast staged token-budget check.

`global.json` declares the SDK baseline used locally and installed by CI's .NET setup step. It
allows newer stable patches within the same feature band, but excludes previews and newer feature
bands. Update the baseline there when upgrading; keep CI reading that file, not declaring
another version.
Dependabot checks it weekly: install the new SDK on the live host before merging such a PR, or
the deploy there fails.

`Directory.Build.props` applies nullable analysis, the .NET 11.0 analysis wave
(`AnalysisMode=Recommended`), and the pinned
SonarAnalyzer package to every project, including tests and complexity tooling, and sets
`TreatWarningsAsErrors`: warnings are errors, so any compiler or analyzer warning fails the build
and the Release build (the one `scripts/verify-backend.sh` and CI run) must have zero warnings. That includes nullable warnings and
BannedApiAnalyzers (RS0030) on symbols listed in `BannedSymbols.txt` (string-built
`ProcessStartInfo` arguments; use `ArgumentList`). `.editorconfig` additionally
sets these correctness diagnostics to error severity:

| Diagnostic | Defect checked |
| --- | --- |
| CA2000 | Owned disposable resources left undisposed |
| CA2012 | Incorrect consumption of `ValueTask` |
| CA2200 | Rethrowing an exception in a way that loses stack information |
| S2259 | Null dereferences |
| S2190 | Unconditional recursion |
| S1862 | Duplicate conditions in an `if`/`else if` chain |

Recommended mode warns on the rest of the SDK's recommended rules, and CA2016 (forward the
`CancellationToken`) is set to warning explicitly. Five noisy rules are off in `.editorconfig`, each
with its reason there: CA1707 (underscores; test names and Sleeper DTO members), CA1848 and CA1873
(logging performance), CA1861 (constant arrays) and CA1859 (concrete return types vs interface-first
seams). Fix any other finding at its root; add no `#pragma`, `SuppressMessage` or `NoWarn`.

Other diagnostics keep their severities; naming and style findings are advisory.
Fix resource ownership at the test or fixture lifetime, not by suppressing disposal checks. No
project category is exempt.

S1541 stays a warning in `.editorconfig` because the touched-code ratchet parses its warning output.
The ratchet's measurement builds pass `-p:TreatWarningsAsErrors=false`, since they lower S1541's
threshold to 1 and warn on nearly every method; base revisions predate the setting and are
unaffected. CI separately
enforces the whole-solution complexity floor with
`dotnet build FantasyFootballTracker.sln --configuration Release -warnaserror:S1541` and runs
`dotnet run --project .github/ComplexityRatchet --configuration Release` for the production-code
ratchet. CSharpier remains the formatter: run `dotnet tool restore` and `dotnet csharpier check .`.

The ratchet compares the working tree, uncommitted and untracked files included, with its
merge-base with `origin/main`; no commit is needed first. In changed production files it fails
when a block's complexity rises or a new block exceeds 10. Keys carry parameter types and generic
arity, so overloads are measured apart; a parameter rename keeps its key. A block whose parameters
changed is matched by name to the blocks it replaced and fails if it exceeds the highest of their
scores. Symbols still sharing a key take the highest score. When exactly one other block
disappeared from a file and exactly one appeared, it reads them as a rename and fails if the new
one is more complex. A block that fell
to complexity 1 still counts as present. Any other mix uses only the new-block limit. It also fails
when either build fails or reports no S1541 warning. `ComplexityFloorCanaryTests` builds a
method of complexity 21 under the repo's analyzer settings and fails unless the floor build rejects
it. `RatchetCanaryTests` runs the built ratchet on a temp repo where a commit grows a method, or an
overload beside a more complex one, under `FantasyFootball.Api/`, and fails unless the ratchet does,
so a filter that matches nothing cannot pass silently.

To verify enforcement after changing this policy, temporarily introduce a nullable dereference and
a caught-exception `throw exception;` in each project category. Each build must fail with CS8602
and CA2200, respectively. Remove the probes and repeat the builds; no probe belongs in a commit.

## NuGet vulnerability audit

`NuGetAudit.props` (all projects and `scripts/*.cs`, direct and transitive) fails restore on a high
(`NU1903`) or critical (`NU1904`) advisory; low and moderate only warn. Missing audit data also
fails: `NU1900` (a source is unreachable) or `NU1905` (the audit source in `nuget.config` gave no
data; an outage shows both). Re-run once nuget.org answers. The verify script restores with
`--force` and an empty HTTP cache, or NuGet may skip the audit or reuse old data. A plain local
build can do either. `.config/dotnet-tools.json` is **not audited**.

Canaries in `.github/ComplexityRatchet.Tests` cover this against a fake feed and audit source.

A new advisory can turn every branch red. To unblock:

1. Read the package and advisory URL in the error; `dotnet nuget why <project> <package>` shows
   what pulls it in.
2. Upgrade it (or its parent) in its own PR, merge that, then update the other branches. For a
   transitive package with no fixed parent, reference the fixed version directly.
3. With no fixed version, and the owner's approval, suppress that one advisory in
   `NuGetAudit.props`, with a comment giving the reason and when to remove it:
   `<ItemGroup><NuGetAuditSuppress Include="<advisory URL>" /></ItemGroup>`. Never use `NoWarn` or
   `NuGetAudit=false`.

## Deploy script

`tests/deploy_local_tests.py`, `tests/deploy_local_job_files_tests.py` (job files and logs) and
`tests/deploy_local_web_build_tests.py` (web build and preview server) and
`tests/deploy_local_build_record_tests.py` (build record) and `tests/deploy_local_sdk_tests.py` (SDK check) run `scripts/deploy-local.sh` against a temporary live checkout cloned from a temporary origin, after
one baseline deploy; `tests/deploy_local_harness.py` builds that setup. Fake `launchctl`, `npm`,
`dotnet`, `node`, `curl` and `sleep` come first on `PATH`, record each call in order, and can be
set per test to print output or fail; `HOME` is temporary too. Tests assert only on recorded calls,
exit codes, printed messages and the files deploy writes under `HOME`, so they never reach the
real launchd jobs, LaunchAgents folder, logs or live checkout. They need Python 3, Git and bash,
and CI's Deploy script job runs them on every workflow invocation. Run them from the repository
root:

```sh
python3 -m unittest tests.deploy_local_tests tests.deploy_local_job_files_tests \
  tests.deploy_local_web_build_tests tests.deploy_local_build_record_tests \
  tests.deploy_local_sdk_tests
```

A deploy behaviour change updates these tests in the same diff, test first.

## ADR numbering

Every file in `docs/adr/` has a unique numeric prefix, so `ADR-NNNN` citations are unambiguous. CI's
Token budget job runs `sh scripts/check-adr-numbers.sh`, which fails when two ADR files share a
prefix. Run it locally after adding an ADR; take the next free number from the highest existing one.

## Glossary headings

A `GLOSSARY.md` entry opens with its domain term in bold; code names stay out of that heading. The
same CI job runs `sh scripts/check-glossary.sh`, which fails on a term heading holding a code span.
Run it locally after editing the glossary. `python3 -m unittest tests.doc_checker_tests` feeds
both checkers a known violation; CI runs it in the same job.

## Long IDs

Real Sleeper user and league IDs are 15-20 digit numbers and must never be committed.
`sh scripts/check-long-ids.sh` fails when any tracked text file holds such a run of digits,
skipping lockfiles and binaries. The only allowlist is the fake fixture shape: 19 digits, a `1`,
fifteen zeros, then three digits (the fixtures already in the tests). Use those in tests, docs and
config examples. Spell the prefix in pieces if you must write it into a script. The rule cannot catch 6-digit ESPN league IDs or names; review diffs for
those. CI runs it in the token-budget job; `python3 -m unittest tests.long_id_checker_tests` tests it.

## Partial classes

`sh scripts/check-partial-classes.sh` fails on a partial type in production C#; its header lists the
exceptions and the shrinking baseline. CI runs it in the token-budget job;
`python3 -m unittest tests.partial_class_checker_tests` tests it.

## Commit subjects

Commit subjects and PR titles read `type(scope): lowercase imperative summary`, with an optional
scope and ` (#N)` suffix. PRs are squash-merged, so the title lands on `main`. The rule and its
allowed types are ts-standard's; see
[Commit subjects](https://github.com/relomy/ts-standard/blob/v0.9.0/README.md#commit-subjects).

The `.githooks/commit-msg` hook checks each commit with the copy installed in `web/`. Without that
copy (a fresh worktree, a .NET-only change, the software factory's hook replay) it warns that the
subject was not checked and lets the commit through; run `npm ci --prefix web` to check locally. The
PR title workflow, a required check, fetches the same file at the commit `web/package-lock.json`
pins. On Dependabot's own PRs it also accepts `chore: Bump ...`, which its NuGet updater hardcodes;
squash merging puts that subject on `main`. `web/scripts/commit-msg-hook.test.mjs` tests the hook.

## Token budget

Every maintained text file has a maximum of **5,000 estimated tokens**. The estimate is the
ceiling of file bytes divided by four: 20,000 bytes passes; 20,001 bytes is 5,001 tokens and fails.
The checker is `scripts/check-token-budget.sh` and needs only POSIX shell and Git.

Generated files, lockfiles, binaries, and deleted paths are excluded. Mark generated paths with the
Git `linguist-generated` attribute (for example, `generated/* linguist-generated` in
`.gitattributes`). Known dependency lockfiles such as `package-lock.json`, `pnpm-lock.yaml`,
`yarn.lock`, `Cargo.lock`, `Gemfile.lock`, `composer.lock`, `uv.lock`, and `packages.lock.json` are
excluded by filename. Binary files are identified by Git's binary diff detection. There are no
per-file limits, overrides, or grandfathered files.

Install the versioned hooks once per clone or worktree:

```sh
git config core.hooksPath .githooks
```

The hook checks the staged index contents before any slower pre-commit checks. To run it manually,
or to check only the staged set, run:

```sh
sh scripts/check-token-budget.sh
```

Pass one or more repository-relative paths to check their current working-tree contents, including
untracked files:

```sh
sh scripts/check-token-budget.sh FantasyFootball.Infrastructure/Players/SleeperPlayersCatalog.cs
```

CI runs the same checker in `--tracked` mode over every tracked file in its own standalone job on
every workflow invocation. It does not depend on the backend or frontend jobs or their runtimes.
Behavior-level CLI tests use temporary Git repositories and run with:

```sh
python3 -m unittest tests.token_budget_checker_tests
```

To change the shared budget, propose the reason and new limit in an issue and reviewable change.
Update the one shared limit in the checker and this document, adjust the boundary tests, and run the
checker against the complete tracked tree. Keep one uniform limit and split files along real
responsibility boundaries when they exceed it; do not add exceptions or grandfathered entries.
