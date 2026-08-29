# No .NET SDK in the sandbox

Some agent sessions run in a cloud sandbox with no `dotnet` binary, no Docker daemon, and no
network path to get one: the .NET install CDN (`dotnet.microsoft.com`, `dotnetcli.azureedge.net`,
`builds.dotnet.microsoft.com`) is blocked by the sandbox's egress policy, and apt's
`dotnet-sdk-10.0`/`dotnet-sdk-8.0` packages 404 against the mirror it can reach. `nuget.org` itself
*is* reachable, but that alone doesn't get you a working `dotnet` CLI.

Practical effect: in that sandbox you cannot run `dotnet build`, `dotnet test`, `dotnet tool
restore`, or anything else that shells out to `dotnet`. This affects both of the backend CI gates
(see below) and the CSharpier formatter.

Check whether this applies before assuming it does: `which dotnet` (or just try `dotnet --version`).
Plenty of sessions — a teammate's laptop, a different cloud environment, CI itself — have a real SDK
and none of this is needed there.

## CSharpier: get a real GitHub Actions runner to do it

GitHub-hosted Actions runners have full internet access and `ci.yml`'s `backend` job already proves
`actions/setup-dotnet@v4` works there. So instead of formatting locally, push a **temporary**
workflow that runs the real `dotnet csharpier format .` on a runner and commits the result back:

```yaml
# .github/workflows/csharpier-format-oneoff.yml — delete this file once it's done its job
name: CSharpier format (one-off)

on:
  push:
    branches:
      - <your-branch-name>   # workflow_dispatch only works once a workflow file exists on the
                              # default branch, which isn't true yet for a feature branch — a
                              # push trigger scoped to the exact branch name fires from the
                              # branch's own commit instead, no registration needed.

permissions:
  contents: write

jobs:
  format:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
        with:
          fetch-depth: 0
      - uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '10.0.x'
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

Steps:

1. Commit this file to your branch and push — the `push` trigger fires immediately.
2. Poll the run (`actions_list` / `actions_get` MCP tools, or `gh run list`). A bot-authored push
   using the default `GITHUB_TOKEN` does **not** itself trigger new workflow runs (loop
   prevention), so the reformat commit won't show a CI result until your *next* real push.
3. `git fetch` + reset/pull to bring the reformat commit down locally.
4. Delete the one-off workflow file, add the permanent CI gate (`dotnet tool restore` +
   `dotnet csharpier check .` steps in the real `backend` job), commit, and push normally — that
   push *does* trigger CI, which now validates the reformat, the gate, and everything else
   together in one real `dotnet` run.
5. Confirm the run is green before treating the work as done. Don't skip this — it's the only real
   verification available for backend changes made from this sandbox.

Set `permissions: contents: write` explicitly; the default in this repo's other workflows is
`contents: read`.

### Fallback: WASM CSharpier via npm (no GitHub round-trip)

`@scalar/csharp-fmt` on npm bundles the actual CSharpier engine (not a reimplementation) plus
Roslyn and the .NET runtime, compiled to WebAssembly, and runs on plain Node — which *does* work in
this sandbox. Verify the bundled CSharpier version against `.config/dotnet-tools.json` before
relying on it (check `licenses/NOTICE.md` in the installed package):

```js
import { format } from '@scalar/csharp-fmt'
const out = await format(sourceText) // matches `csharpier format` defaults —
                                      // check .editorconfig / .csharpierrc.* for overrides first
```

Useful for a quick local check or an emergency reformat with no CI access, but the Actions
round-trip above is preferred when available: it's the real `dotnet csharpier`, not a WASM build of
it, so there's no boundary for behavior to ever drift across. Never add this package as a repo
dependency — it exists only as an agent-sandbox workaround, never as project tooling.

## Cyclomatic complexity gates: no workaround exists

Unlike formatting, there is currently **no fallback** for either backend complexity gate:

- The floor gate (`Complexity floor (cyclomatic complexity <= 20)`) is `dotnet build
  -warnaserror:S1541`, powered by the `SonarAnalyzer.CSharp` NuGet analyzer referenced in the three
  backend `.csproj` files.
- The touched-code ratchet (`.github/ComplexityRatchet`) doesn't calculate complexity itself — it
  checks out `base`/`head` into git worktrees, runs a real `dotnet build` on *each*, and parses
  SonarAnalyzer's own S1541 warnings out of the build output.

Both need a real `dotnet build`, and the ratchet needs two of them. There's no WASM or JS
equivalent to reach for. If you need to validate backend complexity changes from this sandbox,
either push and let GitHub CI check it, or use the same one-off-workflow trick as CSharpier above
(swap the `run:` steps for `dotnet build ... -warnaserror:S1541` / `dotnet run --project
.github/ComplexityRatchet`) if you need the result back before a full CI round-trip.

The frontend equivalents (ESLint's `complexity` rule, and `.github/complexity-ratchet-web/`) run on
plain Node and work natively in this sandbox — no workaround needed there.
