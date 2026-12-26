# No .NET SDK in the sandbox

Some agent sessions have no `dotnet` binary and no way to get one: the .NET install CDN is blocked
by egress policy, and apt's `dotnet-sdk-*` packages 404 against the mirror that is reachable.
There's no Docker daemon either. `nuget.org` itself is reachable, but that alone doesn't produce a
working `dotnet` CLI.

Check before assuming this applies: `dotnet --version`. Plenty of sessions — a laptop, a different
cloud environment, CI itself — have a real SDK and need none of this.

Without one, `dotnet build`, `dotnet test`, and `dotnet tool restore` are all blocked — so are both
backend complexity gates and CSharpier.

## CSharpier: the runner round-trip

Push a **temporary** workflow that runs the real `dotnet csharpier format .` on a GitHub-hosted
runner (full internet access, and `ci.yml`'s `backend` job already proves `actions/setup-dotnet@v6`
works there) and commits the result back:

```yaml
# .github/workflows/csharpier-format-oneoff.yml — delete once it's done its job
name: CSharpier format (one-off)

on:
  push:
    branches:
      - <your-branch-name> # workflow_dispatch needs the file on the default branch first;
                            # a push trigger scoped to this branch fires without that

permissions:
  contents: write # this repo's other workflows default to contents: read

jobs:
  format:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
        with: { fetch-depth: 0 }
      - uses: actions/setup-dotnet@v6
        with: { global-json-file: global.json }
      - run: dotnet tool restore
      - run: dotnet csharpier format .
      - name: Commit and push if changed
        run: |
          if git diff --quiet; then exit 0; fi
          git config user.name "<repo owner's git name>"
          git config user.email "<repo owner's git email>"
          git add -A
          git commit -m "style(backend): reformat codebase with CSharpier"
          git push origin HEAD:${{ github.ref_name }}
```

1. Commit and push it — the `push` trigger fires immediately.
2. Poll the run. A bot push using the default `GITHUB_TOKEN` doesn't itself trigger CI (loop
   prevention), so the reformat commit shows no result until your *next* real push.
3. Fetch and pull the reformat commit down locally.
4. Delete the one-off workflow, add the permanent gate (`dotnet tool restore` +
   `dotnet csharpier check .` in the real `backend` job), and push for real.
5. **Done when** that push's CI run is green — the only verification available from this sandbox.

### Fallback: WASM CSharpier, no round-trip

`@scalar/csharp-fmt` on npm bundles the real CSharpier engine — not a reimplementation — plus
Roslyn and the .NET runtime, compiled to WebAssembly, running on plain Node. Match its bundled
version against `.config/dotnet-tools.json` first (`licenses/NOTICE.md` in the installed package
names it):

```js
import { format } from '@scalar/csharp-fmt'
const out = await format(sourceText) // CSharpier defaults — check .editorconfig / .csharpierrc.* first
```

Good for a quick check with no CI access. Prefer the runner round-trip when you have it: that's
`dotnet csharpier` itself, with no WASM boundary for behavior to drift across. Keep this package
out of the repo's dependency tree — it's a sandbox workaround, not project tooling.

## Complexity gates: no verified fallback

The floor gate (`SonarAnalyzer.CSharp`, via `dotnet build -warnaserror:S1541`) and the touched-code
ratchet (`.github/ComplexityRatchet`, which builds `base` and `head` in separate worktrees and
diffs SonarAnalyzer's own warnings) both need a real `dotnet build` — the ratchet needs two. No
WASM or JS build of either exists. To actually validate a change against these gates from this
sandbox, either push and let CI check it, or run the same runner round-trip with `dotnet build
... -warnaserror:S1541` / `dotnet run --project .github/ComplexityRatchet` in place of the
CSharpier steps.

### Rough estimate only: `lizard`

`pip install lizard` gets you a real, independent cyclomatic-complexity calculator with a C#
reader, runnable straight in this sandbox (`python3 -m lizard path/to/File.cs -l csharp`) — no
.NET involved.

Treat its numbers as a gut-check before pushing, never as a stand-in for the gate. It's a
tokenizer, not a Roslyn-based parser, so it doesn't have S1541's semantic understanding of the
code; on ordinary branching it should track closely, but nothing confirms it agrees with
SonarAnalyzer on switch expressions, pattern-matching `when` clauses, or other modern C#. There is
no known number it produces that CI is guaranteed to reproduce. Keep it out of the repo's
dependency tree, same as the CSharpier WASM fallback.

The frontend equivalents (oxlint's `complexity` rule, `.github/complexity-ratchet-web/`) run on
plain Node — no workaround needed.
