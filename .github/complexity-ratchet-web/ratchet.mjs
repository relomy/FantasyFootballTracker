#!/usr/bin/env node
// Touched-code complexity ratchet for the frontend (web/). New code must be grade B or
// better (complexity <= 10); changed existing code cannot become more complex than it was
// at the merge-base. Mirrors .github/ComplexityRatchet (the C# backend ratchet), but is much
// lighter: ESLint's 'complexity' rule is purely syntactic, so files are linted directly via
// stdin from `git show` output — no worktree checkout or npm install per revision needed.
import { execFileSync } from 'node:child_process'
import path from 'node:path'
import { evaluate, keyChangedBlocks, sourceFingerprint } from './comparer.mjs'

const sourceRoot = 'web/'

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

function tryRun(command, args, options = {}) {
  try {
    return { ok: true, stdout: run(command, args, options) }
  } catch (err) {
    return { ok: false, stdout: err.stdout ?? '', stderr: err.stderr ?? String(err) }
  }
}

function gitShow(repoRoot, revision, filePath) {
  const result = tryRun('git', ['show', `${revision}:${filePath}`], { cwd: repoRoot })
  return result.ok ? result.stdout : null
}

function lintContent(webDir, ratchetConfigPath, relativePath, content) {
  const result = tryRun(
    'node_modules/.bin/eslint',
    [
      '--no-config-lookup',
      '--config',
      ratchetConfigPath,
      '--format',
      'json',
      '--stdin',
      '--stdin-filename',
      relativePath,
    ],
    { cwd: webDir, input: content }
  )

  // ESLint exits non-zero when it reports any message (even at 'warn' severity via --max-warnings
  // handling elsewhere), so both branches may carry valid JSON on stdout.
  const raw = result.stdout.trim()
  if (!raw) {
    return []
  }

  try {
    const parsed = JSON.parse(raw)
    return parsed.flatMap((fileResult) => fileResult.messages ?? [])
  } catch {
    return []
  }
}

function measureBlocks(repoRoot, webDir, ratchetConfigPath, revision, relativePath) {
  const content = gitShow(repoRoot, revision, relativePath)
  if (content === null) {
    return [] // file did not exist at this revision
  }

  const webRelativePath = path.relative(webDir, path.join(repoRoot, relativePath))
  const messages = lintContent(webDir, ratchetConfigPath, webRelativePath, content)
  const blocks = []

  for (const message of messages) {
    if (message.ruleId !== 'complexity') {
      continue
    }

    const match = /^(.*) has a complexity of (\d+)\./.exec(message.message)
    if (!match) {
      continue
    }

    // ESLint names every anonymous callback alike, so keyChangedBlocks pairs unchanged blocks
    // by source text, then keys the rest by enclosing block and ordinal. The report spans the
    // whole function, which gives both the text and the enclosing ranges.
    const [, name, complexityStr] = match
    const { line, column, endLine, endColumn } = message
    const fingerprint = sourceFingerprint(content, message)
    blocks.push({ name, complexity: Number(complexityStr), line, column, endLine, endColumn, fingerprint })
  }

  return blocks
}

function buildComplexityMaps(repoRoot, webDir, ratchetConfigPath, base, head, changedFiles) {
  const maps = { base: {}, head: {} }

  for (const relativePath of changedFiles) {
    const keyed = keyChangedBlocks(
      relativePath,
      measureBlocks(repoRoot, webDir, ratchetConfigPath, base, relativePath),
      measureBlocks(repoRoot, webDir, ratchetConfigPath, head, relativePath)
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
  const ratchetConfigPath = path.join(webDir, 'eslint.ratchet.config.mjs')

  const head = headArg ?? run('git', ['rev-parse', 'HEAD'], { cwd: repoRoot }).trim()
  const base =
    baseArg ?? run('git', ['merge-base', 'origin/main', 'HEAD'], { cwd: repoRoot }).trim()

  console.log(`Complexity ratchet (web): base=${base} head=${head}`)

  const diffOutput = run(
    'git',
    ['diff', '--name-only', base, head, '--', 'web/**/*.ts', 'web/**/*.tsx'],
    { cwd: repoRoot }
  )
  const changedFiles = diffOutput
    .split('\n')
    .map((f) => f.trim())
    .filter((f) => f.length > 0 && f.startsWith(sourceRoot))

  if (changedFiles.length === 0) {
    console.log('No changed TS/TSX files under web/. Ratchet passes.')
    process.exit(0)
  }

  console.log(`Changed files (${changedFiles.length}):`)
  for (const f of changedFiles) {
    console.log(`  ${f}`)
  }

  const { base: baseComplexities, head: headComplexities } = buildComplexityMaps(
    repoRoot,
    webDir,
    ratchetConfigPath,
    base,
    head,
    changedFiles
  )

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
