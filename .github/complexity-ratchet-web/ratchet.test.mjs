import { test } from 'node:test'
import assert from 'node:assert/strict'
import { execFileSync, spawnSync } from 'node:child_process'
import { copyFileSync, mkdirSync, mkdtempSync, rmSync, symlinkSync, writeFileSync } from 'node:fs'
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

test('a new function over the limit fails the ratchet', () => {
  const repo = mkdtempSync(path.join(os.tmpdir(), 'ratchet-canary-'))
  try {
    git(repo, 'init', '--quiet')
    mkdirSync(path.join(repo, 'web/src/features'), { recursive: true })
    symlinkSync(path.join(webDir, 'node_modules'), path.join(repo, 'web/node_modules'))
    copyFileSync(path.join(webDir, 'oxlint.ratchet.json'), path.join(repo, 'web/oxlint.ratchet.json'))
    writeFileSync(path.join(repo, 'web/src/a.ts'), 'export const a = 1\n')
    git(repo, 'add', 'web/src')
    git(repo, 'commit', '--quiet', '-m', 'base')
    const base = git(repo, 'rev-parse', 'HEAD')

    // Complexity 11: new code must be 10 or less.
    const ifs = Array.from({ length: 10 }, (_, i) => `  if (n === ${i}) return ${i}\n`).join('')
    writeFileSync(path.join(repo, 'web/src/features/b.tsx'), `export function overLimit(n: number) {\n${ifs}  return -1\n}\n`)
    git(repo, 'add', 'web/src')
    git(repo, 'commit', '--quiet', '-m', 'head')

    const result = spawnSync('node', [path.join(here, 'ratchet.mjs'), '--base', base, '--head', 'HEAD'], { cwd: repo, encoding: 'utf8' })
    const output = `exit ${result.status}\n${result.stdout}\n${result.stderr}`
    assert.equal(result.status, 1, output)
    assert.match(result.stdout, /Complexity ratchet FAILED \(1 violation\(s\)\):\n.*overLimit.*11/, output)
  } finally {
    rmSync(repo, { recursive: true, force: true })
  }
})
