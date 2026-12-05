import { test } from 'node:test'
import assert from 'node:assert/strict'
import { chmodSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { evaluate, keyChangedBlocks } from './comparer.mjs'
import { measureFiles, readComplexityReport } from './oxlint-adapter.mjs'

const webDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../web')
const file = 'web/src/x.ts'

/** Sources for `readComplexityReport`: one file with `text`. */
function sourcesOf(text) {
  return new Map([[file, Buffer.from(text)]])
}

/** An oxlint JSON report over `files` file(s) holding `diagnostics`. */
function report(diagnostics, files = 1) {
  return JSON.stringify({ diagnostics, number_of_files: files })
}

function complexity(message, offset, length, line) {
  return { message, code: 'eslint(complexity)', filename: file, labels: [{ span: { offset, length, line } }] }
}

// Real oxlint output, so an oxlint upgrade that changes it fails here, not silently in CI.
test('measures real oxlint output into blocks with UTF-16 positions and source text', () => {
  const text = 'const s = "é🎉";\nexport function f(a: number) {\n  return a ? 1 : 2;\n}\n'
  const blocks = measureFiles(webDir, new Map([['web/src/a.ts', Buffer.from(text)]]))

  assert.deepEqual(blocks.get('web/src/a.ts'), [
    {
      name: 'function `f`',
      complexity: 2,
      line: 2,
      column: 8,
      endLine: 4,
      endColumn: 2,
      fingerprint: 'function f(a: number) { return a ? 1 : 2; }',
    },
  ])
})

test('a file that does not parse fails, naming the file (#170)', () => {
  const sources = new Map([
    ['web/src/ok.ts', Buffer.from('export const ok = 1\n')],
    ['web/src/broken.tsx', Buffer.from('export function broken( {\n  return 1\n}\n')],
  ])
  assert.throws(() => measureFiles(webDir, sources), /web\/src\/broken\.tsx: oxlint could not parse/)
})

test('no changed files measures nothing without running oxlint', () => {
  assert.deepEqual(measureFiles(webDir, new Map()), new Map())
})

// #151 through the real adapter: oxlint names both callbacks "function", and removing one
// must not compare the other with its baseline.
test('removing one anonymous callback does not regress the other, measured by oxlint (#151)', () => {
  const nested = 'export const a = [1].map((x) => (x ? (x > 1 ? 1 : 2) : 0))\n'
  const simple = 'export const b = [1].map((y) => (y ? 1 : 0))\n'
  const base = measureFiles(webDir, new Map([[file, Buffer.from(nested + simple)]])).get(file)
  const head = measureFiles(webDir, new Map([[file, Buffer.from(simple)]])).get(file)

  assert.deepEqual(base.map((b) => b.name), ['function', 'function'])
  const keyed = keyChangedBlocks(file, base, head)
  assert.deepEqual(evaluate(keyed.base, keyed.head), [])
})

/** A web dir whose oxlint prints `stdout` and exits `status`. */
function fakeWebDir(stdout, status) {
  const dir = mkdtempSync(path.join(os.tmpdir(), 'fake-web-'))
  mkdirSync(path.join(dir, 'node_modules', '.bin'), { recursive: true })
  const bin = path.join(dir, 'node_modules', '.bin', 'oxlint')
  writeFileSync(bin, `#!/bin/sh\necho '${stdout}'\necho 'config broke' >&2\nexit ${status}\n`)
  chmodSync(bin, 0o755)
  return dir
}

test('oxlint exiting non-zero fails even when its report reads clean', () => {
  const dir = fakeWebDir(report([]), 2)
  assert.throws(() => measureFiles(dir, sourcesOf('x')), /oxlint exited 2: config broke/)
  rmSync(dir, { recursive: true })
})

test('a missing oxlint fails', () => {
  const dir = mkdtempSync(path.join(os.tmpdir(), 'no-oxlint-'))
  assert.throws(() => measureFiles(dir, sourcesOf('x')), /could not run oxlint/)
  rmSync(dir, { recursive: true })
})

test('a fatal parse diagnostic fails, naming the file (#170)', () => {
  const parseError = { message: 'Expected `:` but found `decimal`', severity: 'error', filename: file, labels: [{ span: { offset: 0, length: 1, line: 1, column: 1 } }] }
  assert.throws(
    () => readComplexityReport(report([parseError]), sourcesOf('x')),
    /web\/src\/x\.ts: oxlint could not parse: Expected `:` but found `decimal` \(line 1, column 1\)/
  )
})

test('a complexity message the adapter cannot read fails, quoting it (#170)', () => {
  const reworded = complexity('function `f` scores 2 on complexity.', 0, 1, 1)
  assert.throws(
    () => readComplexityReport(report([reworded]), sourcesOf('x')),
    /unreadable complexity diagnostic: .*scores 2 on complexity/
  )
})

test('a complexity diagnostic without a span fails', () => {
  const noSpan = { ...complexity('function `f` has a complexity of 2.', 0, 1, 1), labels: [] }
  assert.throws(() => readComplexityReport(report([noSpan]), sourcesOf('x')), /unreadable complexity diagnostic/)
})

test('a diagnostic from another rule fails, since the ratchet config enables only complexity', () => {
  const other = { message: 'unused', code: 'eslint(no-unused-vars)', filename: file, labels: [] }
  assert.throws(
    () => readComplexityReport(report([other]), sourcesOf('x')),
    /oxlint unexpected eslint\(no-unused-vars\): unused/
  )
})

test('output that is not JSON fails, quoting it', () => {
  assert.throws(
    () => readComplexityReport('Failed to parse config', sourcesOf('x'), ''),
    /oxlint output is not JSON: Failed to parse config/
  )
})

test('a report that did not lint every file fails', () => {
  assert.throws(() => readComplexityReport(report([], 0), sourcesOf('x')), /linted 0 file\(s\), expected 1/)
})

test('a diagnostic for a file that was not passed fails', () => {
  const stray = { ...complexity('function has a complexity of 2.', 0, 1, 1), filename: 'other.ts' }
  assert.throws(() => readComplexityReport(report([stray]), sourcesOf('x')), /unknown file/)
})

test('a span that splits a character fails', () => {
  // '🎉' is four bytes; offset 3 falls inside it.
  const split = complexity('function has a complexity of 2.', 3, 1, 1)
  assert.throws(() => readComplexityReport(report([split]), sourcesOf('🎉 x')), /offset 3 is not a character boundary/)
})

test('a span whose offset disagrees with its line fails', () => {
  const wrongLine = complexity('function has a complexity of 2.', 2, 1, 1)
  assert.throws(() => readComplexityReport(report([wrongLine]), sourcesOf('a\nb')), /offset 2 is line 2, oxlint says 1/)
})
