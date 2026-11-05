# Testing and local checks

## Frontend verification

Run `npm run verify` in `web/`. `web/scripts/verify.mjs` is the step list, and CI's Frontend job
calls the same command, so change steps there only. It stops at the first failure and names any
step it skips (the touched-code ratchet skips without an `origin/main` ref). It has no `dotnet`
steps; backend checks live in CI's Backend job (see `docs/agents/dotnet-sandbox.md`).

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

Install the versioned pre-commit hook once per clone or worktree:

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
