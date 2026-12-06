#!/usr/bin/env node
// Touched-code complexity ratchet for the frontend (web/). New code must be grade B or
// better (complexity <= 10); changed existing code cannot become more complex than it was
// at the merge-base. Mirrors .github/ComplexityRatchet (the C# backend ratchet), but is much
// lighter: oxlint's 'complexity' rule is purely syntactic, so files are linted straight from
// `git show` output (base) and the working tree (head), with no worktree checkout or npm
// install per revision. Like the backend ratchet, head is the working tree, staged, unstaged
// and untracked files included, so `npm run verify` before committing answers as CI will.
// `--head <rev>` compares a committed revision instead.
import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import path from 'node:path'
import { evaluate, keyChangedBlocks } from './comparer.mjs'
import { measureFiles } from './oxlint-adapter.mjs'

const sourceRoot = 'web/'
// Deliberate violations that lint-rules/*.test.js lints; `npm run lint` and tsc skip them too.
const fixtureRoot = 'web/lint-rules/fixtures/'

function parseArgs(argv) {
  const args = { base: null, head: null }
  for (let i = 0; i < argv.length - 1; i++) {
    if (argv[i] === '--base') args.base = argv[i + 1]
    if (argv[i] === '--head') args.head = argv[i + 1]
  }
  return args
}

function run(command, args, options = {}) {
  return execFileSync(command, args, {
    encoding: 'utf8',
    maxBuffer: 64 * 1024 * 1024,
    stdio: ['pipe', 'pipe', 'pipe'],
    ...options,
  })
}

/** The file's bytes at `revision`, or null when it did not exist there. */
function gitShow(repoRoot, revision, filePath) {
  try {
    return execFileSync('git', ['show', `${revision}:${filePath}`], {
      cwd: repoRoot,
      maxBuffer: 64 * 1024 * 1024,
      stdio: ['pipe', 'pipe', 'pipe'],
    })
  } catch {
    return null
  }
}

/** The file's bytes in the working tree, or null when it is not there (deleted). Other errors
 * (permissions, a directory in the way) propagate rather than pass as a deletion. */
function readWorkingTree(repoRoot, filePath) {
  try {
    return readFileSync(path.join(repoRoot, filePath))
  } catch (err) {
    if (err.code === 'ENOENT') return null
    throw err
  }
}

const sourcePathspec = ['web/**/*.ts', 'web/**/*.tsx']

/** Output lines of a git command run in `repoRoot`. */
function gitLines(repoRoot, ...args) {
  return run('git', args, { cwd: repoRoot }).split('\n')
}

/**
 * How head is read, chosen once. Without `--head` it is the working tree: tracked files that
 * differ from base (staged or not) plus new untracked, non-ignored files. With `--head <rev>`
 * it is that committed revision.
 */
function headStrategy(repoRoot, base, headArg) {
  if (headArg) {
    return {
      label: headArg,
      listChanged: () => gitLines(repoRoot, 'diff', '--name-only', base, headArg, '--', ...sourcePathspec),
      readHead: (filePath) => gitShow(repoRoot, headArg, filePath),
    }
  }
  return {
    label: 'working tree',
    listChanged: () => [
      ...gitLines(repoRoot, 'diff', '--name-only', base, '--', ...sourcePathspec),
      ...gitLines(repoRoot, 'ls-files', '--others', '--exclude-standard', '--', ...sourcePathspec),
    ],
    readHead: (filePath) => readWorkingTree(repoRoot, filePath),
  }
}

/** Blocks of every changed file `readFile` can supply, keyed by repo-relative path. */
function measureSide(webDir, readFile, changedFiles) {
  const sources = new Map()
  for (const relativePath of changedFiles) {
    const bytes = readFile(relativePath)
    if (bytes !== null) {
      sources.set(relativePath, bytes)
    }
  }
  return measureFiles(webDir, sources)
}

function buildComplexityMaps(webDir, readBase, readHead, changedFiles) {
  const maps = { base: {}, head: {} }
  const baseBlocks = measureSide(webDir, readBase, changedFiles)
  const headBlocks = measureSide(webDir, readHead, changedFiles)

  for (const relativePath of changedFiles) {
    // oxlint names every anonymous function alike, so keyChangedBlocks pairs unchanged blocks
    // by source text, then keys the rest by enclosing block and ordinal. The span covers the
    // whole function, which gives both the text and the enclosing ranges.
    const keyed = keyChangedBlocks(
      relativePath,
      baseBlocks.get(relativePath) ?? [],
      headBlocks.get(relativePath) ?? []
    )
    Object.assign(maps.base, keyed.base)
    Object.assign(maps.head, keyed.head)
  }

  return maps
}

function main() {
  const { base: baseArg, head: headArg } = parseArgs(process.argv.slice(2))

  const repoRoot = run('git', ['rev-parse', '--show-toplevel']).trim()
  const webDir = path.join(repoRoot, 'web')

  const base =
    baseArg ?? run('git', ['merge-base', 'origin/main', 'HEAD'], { cwd: repoRoot }).trim()
  const { label, listChanged, readHead } = headStrategy(repoRoot, base, headArg)
  const changedFiles = [...new Set(listChanged())]
    .map((f) => f.trim())
    .filter((f) => f.length > 0 && f.startsWith(sourceRoot) && !f.startsWith(fixtureRoot))

  console.log(`Complexity ratchet (web): base=${base} head=${label}`)

  if (changedFiles.length === 0) {
    console.log('No changed TS/TSX files under web/. Ratchet passes.')
    process.exit(0)
  }

  console.log(`Changed files (${changedFiles.length}):`)
  for (const f of changedFiles) {
    console.log(`  ${f}`)
  }

  let maps
  try {
    const readBase = (filePath) => gitShow(repoRoot, base, filePath)
    maps = buildComplexityMaps(webDir, readBase, readHead, changedFiles)
  } catch (err) {
    console.log(`Complexity ratchet FAILED: could not measure changed files: ${err.message}`)
    console.log('::error::complexity ratchet (web) could not measure changed files; see log above')
    process.exit(1)
  }
  const { base: baseComplexities, head: headComplexities } = maps

  console.log(`[base] ${Object.keys(baseComplexities).length} changed or removed symbol(s) in changed files.`)
  console.log(`[head] ${Object.keys(headComplexities).length} changed or new symbol(s) in changed files.`)

  const violations = evaluate(baseComplexities, headComplexities)

  if (violations.length === 0) {
    console.log('Complexity ratchet passed: no new or regressed blocks in changed files.')
    process.exit(0)
  }

  console.log()
  console.log(`Complexity ratchet FAILED (${violations.length} violation(s)):`)
  for (const v of violations) {
    console.log(`  ${v.qualifiedName}: ${v.reason}`)
  }
  console.log('::error::complexity ratchet (web) found new-or-regressed blocks; see log above')
  process.exit(1)
}

main()
