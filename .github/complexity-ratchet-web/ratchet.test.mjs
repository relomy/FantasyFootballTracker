import { test } from 'node:test'
import assert from 'node:assert/strict'
import { execFileSync, spawnSync } from 'node:child_process'
import {
  chmodSync,
  copyFileSync,
  mkdirSync,
  mkdtempSync,
  rmSync,
  symlinkSync,
  writeFileSync,
} from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

// Canary for the whole gate: ratchet.mjs, real git and real oxlint with web/oxlint.ratchet.json.
// The unit tests cover the adapter and comparer, but not how ratchet.mjs finds changed files;
// if that finds none, the ratchet prints "Ratchet passes" and CI stays green.
const here = path.dirname(fileURLToPath(import.meta.url))
const webDir = path.resolve(here, '../../web')

function git(cwd, ...args) {
  return execFileSync('git', ['-c', 'user.name=canary', '-c', 'user.email=canary@example.invalid', '-c', 'commit.gpgsign=false', ...args], { cwd, encoding: 'utf8' }).trim()
}

// Complexity 11: new code must be 10 or less.
const overLimitSource = (name) => {
  const ifs = Array.from({ length: 10 }, (_, i) => `  if (n === ${i}) return ${i}\n`).join('')
  return `export function ${name}(n: number) {\n${ifs}  return -1\n}\n`
}

/** A temp repo with one committed `web/src/a.ts` (the base); `body(repo, base)` runs the scenario. */
function withBaseRepo(body) {
  const repo = mkdtempSync(path.join(os.tmpdir(), 'ratchet-canary-'))
  try {
    git(repo, 'init', '--quiet')
    mkdirSync(path.join(repo, 'web/src/features'), { recursive: true })
    symlinkSync(path.join(webDir, 'node_modules'), path.join(repo, 'web/node_modules'))
    copyFileSync(path.join(webDir, 'oxlint.ratchet.json'), path.join(repo, 'web/oxlint.ratchet.json'))
    writeFileSync(path.join(repo, 'web/src/a.ts'), 'export const a = 1\n')
    git(repo, 'add', 'web/src')
    git(repo, 'commit', '--quiet', '-m', 'base')
    body(repo, git(repo, 'rev-parse', 'HEAD'))
  } finally {
    rmSync(repo, { recursive: true, force: true })
  }
}

function runRatchet(repo, ...args) {
  const result = spawnSync('node', [path.join(here, 'ratchet.mjs'), ...args], { cwd: repo, encoding: 'utf8' })
  return { result, output: `exit ${result.status}\n${result.stdout}\n${result.stderr}` }
}

function assertRejectsOverLimit(repo, ...args) {
  const { result, output } = runRatchet(repo, ...args)
  assert.equal(result.status, 1, output)
  assert.match(result.stdout, /Complexity ratchet FAILED \(1 violation\(s\)\):\n.*overLimit.*11/, output)
}

test('a new function over the limit fails the ratchet', () => {
  withBaseRepo((repo, base) => {
    writeFileSync(path.join(repo, 'web/src/features/b.tsx'), overLimitSource('overLimit'))
    git(repo, 'add', 'web/src')
    git(repo, 'commit', '--quiet', '-m', 'head')

    assertRejectsOverLimit(repo, '--base', base, '--head', 'HEAD')
  })
})

test('an uncommitted modification that adds an over-limit function fails the ratchet', () => {
  withBaseRepo((repo, base) => {
    writeFileSync(path.join(repo, 'web/src/a.ts'), `export const a = 1\n${overLimitSource('overLimit')}`)

    assertRejectsOverLimit(repo, '--base', base)
  })
})

test('a staged but uncommitted over-limit function fails the ratchet', () => {
  withBaseRepo((repo, base) => {
    writeFileSync(path.join(repo, 'web/src/a.ts'), `export const a = 1\n${overLimitSource('overLimit')}`)
    git(repo, 'add', 'web/src')

    assertRejectsOverLimit(repo, '--base', base)
  })
})

test('a new untracked file with an over-limit function fails the ratchet', () => {
  withBaseRepo((repo, base) => {
    writeFileSync(path.join(repo, 'web/src/features/b.tsx'), overLimitSource('overLimit'))

    assertRejectsOverLimit(repo, '--base', base)
  })
})

test('a clean working tree passes the ratchet', () => {
  withBaseRepo((repo, base) => {
    const { result, output } = runRatchet(repo, '--base', base)
    assert.equal(result.status, 0, output)
    assert.match(result.stdout, /No changed TS\/TSX files/, output)
  })
})

test('an untracked file under web/lint-rules/fixtures is skipped', () => {
  withBaseRepo((repo, base) => {
    mkdirSync(path.join(repo, 'web/lint-rules/fixtures'), { recursive: true })
    writeFileSync(path.join(repo, 'web/lint-rules/fixtures/bad.ts'), overLimitSource('overLimit'))

    const { result, output } = runRatchet(repo, '--base', base)
    assert.equal(result.status, 0, output)
    assert.match(result.stdout, /No changed TS\/TSX files/, output)
    assert.doesNotMatch(result.stdout, /fixtures/, output)
  })
})

test('an untracked file under a gitignored directory is ignored', () => {
  withBaseRepo((repo, base) => {
    writeFileSync(path.join(repo, '.gitignore'), 'web/dist/\n')
    mkdirSync(path.join(repo, 'web/dist'), { recursive: true })
    writeFileSync(path.join(repo, 'web/dist/x.ts'), overLimitSource('overLimit'))

    const { result, output } = runRatchet(repo, '--base', base)
    assert.equal(result.status, 0, output)
    assert.match(result.stdout, /No changed TS\/TSX files/, output)
    assert.doesNotMatch(result.stdout, /dist/, output)
  })
})

test('a deleted tracked file is skipped while other changed files are still measured', () => {
  withBaseRepo((repo, base) => {
    rmSync(path.join(repo, 'web/src/a.ts'))
    writeFileSync(path.join(repo, 'web/src/features/b.tsx'), overLimitSource('overLimit'))

    assertRejectsOverLimit(repo, '--base', base)
    const { result } = runRatchet(repo, '--base', base)
    assert.match(result.stdout, /Changed files \(2\):\n  web\/src\/a\.ts\n  web\/src\/features\/b\.tsx/)
  })
})

// chmod 000 does not stop root, and Windows has no POSIX modes, so neither can make a file unreadable.
const cannotMakeUnreadable = process.platform === 'win32' || process.getuid?.() === 0

test(
  'an unreadable file fails the ratchet instead of passing as deleted',
  { skip: cannotMakeUnreadable },
  () => {
    withBaseRepo((repo, base) => {
      const unreadable = path.join(repo, 'web/src/features/b.tsx')
      writeFileSync(unreadable, 'export const b = 2\n')
      chmodSync(unreadable, 0o000)
      try {
        const { result, output } = runRatchet(repo, '--base', base)
        assert.equal(result.status, 1, output)
        assert.match(result.stdout, /could not measure changed files.*EACCES/, output)
      } finally {
        chmodSync(unreadable, 0o644)
      }
    })
  }
)
