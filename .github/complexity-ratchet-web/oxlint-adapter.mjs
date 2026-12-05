// Measures per-function complexity with oxlint, for the frontend ratchet. oxlint runs its
// 'eslint/complexity' rule at 1 (web/oxlint.ratchet.json), so every function above 1 is reported
// with its span. oxlint cannot read stdin, so each revision's files are written to a temp dir.
// Anything the adapter cannot read fails the ratchet: a gate that measured nothing must not pass.
import { spawnSync } from 'node:child_process'
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { sourceFingerprint } from './comparer.mjs'

const COMPLEXITY_CODE = 'eslint(complexity)'
const COMPLEXITY_MESSAGE = /^(.*) has a complexity of (\d+)\./

/**
 * Lints `sources` with oxlint and returns each file's blocks.
 *
 * @param {string} webDir holds node_modules/.bin/oxlint and oxlint.ratchet.json
 * @param {Map<string, Buffer>} sources relative path → file bytes
 * @returns {Map<string, import('./comparer.mjs').Block[]>}
 */
export function measureFiles(webDir, sources) {
  if (sources.size === 0) {
    return new Map()
  }

  const dir = mkdtempSync(path.join(os.tmpdir(), 'complexity-ratchet-web-'))
  try {
    for (const [file, bytes] of sources) {
      mkdirSync(path.dirname(path.join(dir, file)), { recursive: true })
      writeFileSync(path.join(dir, file), bytes)
    }

    const result = spawnSync(
      path.join(webDir, 'node_modules', '.bin', 'oxlint'),
      [
        '--config',
        path.join(webDir, 'oxlint.ratchet.json'),
        '--disable-nested-config',
        '--format',
        'json',
        ...sources.keys(),
      ],
      { cwd: dir, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 }
    )
    if (result.error) {
      throw new Error(`could not run oxlint: ${result.error.message}`)
    }

    // Parse errors are reported in the JSON and exit 1, so read the report before the status.
    const blocks = readComplexityReport(result.stdout, sources, result.stderr)
    if (result.status !== 0) {
      throw new Error(`oxlint exited ${result.status}: ${result.stderr.trim()}`)
    }
    return blocks
  } finally {
    rmSync(dir, { recursive: true, force: true })
  }
}

/**
 * Reads oxlint's `--format json` report into each file's blocks. Throws when the report is
 * unreadable, did not lint every file, or holds anything but readable complexity diagnostics:
 * the ratchet config enables only complexity, so any other diagnostic is a parse error or a
 * config the ratchet does not expect.
 *
 * @param {string} stdout
 * @param {Map<string, Buffer>} sources relative path → file bytes, as passed to oxlint
 * @param {string} [stderr]
 * @returns {Map<string, import('./comparer.mjs').Block[]>}
 */
export function readComplexityReport(stdout, sources, stderr = '') {
  let report
  try {
    report = JSON.parse(stdout)
  } catch {
    throw new Error(`oxlint output is not JSON: ${(stdout + stderr).trim().slice(0, 500)}`)
  }
  if (!Array.isArray(report?.diagnostics) || report.number_of_files !== sources.size) {
    throw new Error(
      `oxlint linted ${report?.number_of_files} file(s), expected ${sources.size}: ${stdout.slice(0, 500)}`
    )
  }

  const blocks = new Map([...sources.keys()].map((file) => [file, []]))
  for (const diagnostic of report.diagnostics) {
    const file = path.normalize(diagnostic.filename ?? '')
    if (!sources.has(file)) {
      throw new Error(`oxlint reported an unknown file: ${JSON.stringify(diagnostic)}`)
    }
    blocks.get(file).push(readBlock(file, sources.get(file), diagnostic))
  }
  return blocks
}

function readBlock(file, bytes, diagnostic) {
  if (diagnostic.code !== COMPLEXITY_CODE) {
    // Parse errors carry no code.
    const what = diagnostic.code ? `unexpected ${diagnostic.code}` : 'could not parse'
    throw new Error(`${file}: oxlint ${what}: ${diagnostic.message} ${describeSpan(diagnostic)}`)
  }

  const match = COMPLEXITY_MESSAGE.exec(diagnostic.message)
  const span = diagnostic.labels?.[0]?.span
  if (!match || !Number.isInteger(span?.offset) || !Number.isInteger(span?.length)) {
    throw new Error(`${file}: unreadable complexity diagnostic: ${JSON.stringify(diagnostic)}`)
  }

  // Spans are UTF-8 byte offsets; blocks use 1-based lines and UTF-16 columns, as ESLint did.
  const start = positionAt(file, bytes, span.offset)
  const end = positionAt(file, bytes, span.offset + span.length)
  if (start.line !== span.line) {
    throw new Error(`${file}: span offset ${span.offset} is line ${start.line}, oxlint says ${span.line}`)
  }

  const position = { line: start.line, column: start.column, endLine: end.line, endColumn: end.column }
  const fingerprint = sourceFingerprint(bytes.toString('utf8'), position)
  return { name: match[1], complexity: Number(match[2]), ...position, fingerprint }
}

function positionAt(file, bytes, offset) {
  const prefix = bytes.subarray(0, offset)
  const before = prefix.toString('utf8')
  // A split character decodes to U+FFFD, which does not encode back to the same bytes.
  if (offset > bytes.length || !Buffer.from(before, 'utf8').equals(prefix)) {
    throw new Error(`${file}: span offset ${offset} is not a character boundary`)
  }
  const lineStart = before.lastIndexOf('\n') + 1
  return { line: before.split('\n').length, column: before.length - lineStart + 1 }
}

function describeSpan(diagnostic) {
  const span = diagnostic.labels?.[0]?.span
  return span ? `(line ${span.line}, column ${span.column})` : ''
}
