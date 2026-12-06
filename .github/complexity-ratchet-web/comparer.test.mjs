import { test } from 'node:test'
import assert from 'node:assert/strict'
import { evaluate, keyBlocks, keyChangedBlocks, sourceFingerprint } from './comparer.mjs'

/**
 * A block as the oxlint adapter builds it from one complexity report. Without a fingerprint it
 * gets one unique to its name, position and complexity, so no two distinct blocks pair.
 */
function block(name, complexity, [line, column], [endLine, endColumn], fingerprint) {
  const text = fingerprint ?? `${name} ${complexity} @${line}:${column}-${endLine}:${endColumn}`
  return { name, complexity, line, column, endLine, endColumn, fingerprint: text }
}

/** An anonymous callback alone on line `line`, with `text` as its source. */
function arrow(complexity, line, text) {
  return block('Arrow function', complexity, [line, 26], [line, 26 + text.length], text)
}

const simple = '(y) => (y ? 1 : 0)'
const nested = '(x) => (x ? (x > 1 ? 1 : 2) : 0)'

/** The complexity reports for #151's base revision: two anonymous callbacks, in source order. */
function issueBase() {
  return [arrow(3, 1, nested), arrow(2, 2, simple)]
}

/** Runs one file's base and head blocks through the ratchet's comparison. */
function ratchet(baseBlocks, headBlocks) {
  const { base, head } = keyChangedBlocks('src/x.ts', baseBlocks, headBlocks)
  return evaluate(base, head)
}

test('two anonymous callbacks in one file get their own keys (#151)', () => {
  assert.deepEqual(keyBlocks('src/x.ts', issueBase()), {
    'src/x.ts::Arrow function#1': 3,
    'src/x.ts::Arrow function#2': 2,
  })
})

test('removing one anonymous callback does not regress the other (the #151 reproduction)', () => {
  const [first] = issueBase()

  assert.deepEqual(ratchet(issueBase(), [first]), [])
})

test('removing an earlier anonymous sibling leaves an unchanged later one un-flagged', () => {
  const base = [arrow(2, 1, simple), arrow(3, 2, nested)]
  const head = [arrow(3, 1, nested)]

  // By ordinal alone, `nested` would take `simple`'s baseline of 2 and read as increased.
  assert.deepEqual(ratchet(base, head), [])
})

test('inserting an earlier anonymous sibling leaves unchanged later ones un-flagged', () => {
  const base = [arrow(3, 1, nested), arrow(1, 2, '(z) => z')]
  const head = [arrow(1, 1, '(w) => w'), arrow(3, 2, nested), arrow(1, 3, '(z) => z')]

  // By ordinal alone, `nested` would move to #2 and take `(z) => z`'s baseline of 1.
  assert.deepEqual(ratchet(base, head), [])
})

test('a regression in a shifted sibling is checked against its own baseline', () => {
  const busy = '(b) => busy(b)'
  const grown = '(x) => (x ? (x > 1 ? (x > 2 ? 1 : 2) : 3) : 0)'
  // `busy` moves above `nested` unchanged, and `nested` grows from 3 to 5.
  const base = [arrow(3, 1, nested), arrow(9, 2, busy)]
  const head = [arrow(9, 1, busy), arrow(5, 2, grown)]

  const violations = ratchet(base, head)

  // By ordinal alone, `grown` would take `busy`'s baseline of 9 and pass; without recounting
  // the unpaired blocks, it would read as new and pass under the ceiling.
  assert.equal(violations.length, 1)
  assert.equal(violations[0].baseComplexity, 3)
  assert.equal(violations[0].headComplexity, 5)
})

test('known limit: deleting a sibling while editing another compares the edit with the deleted baseline', () => {
  const busy = '(b) => busy(b)'
  const grown = '(y) => (y ? (y > 1 ? 1 : 2) : 0)'
  // `busy` is deleted and `simple` grows from 2 to 3 in the same enclosing block.
  const base = [arrow(9, 1, busy), arrow(2, 2, simple)]
  const head = [arrow(3, 1, grown)]

  // The regression goes uncaught: `grown` is #1 among the unpaired blocks, so it takes
  // `busy`'s baseline of 9. See the "Limit" in `keyChangedBlocks`.
  assert.deepEqual(ratchet(base, head), [])
})

test('a copied callback pairs once, so the copy is checked as new', () => {
  const messy = '(x) => messy(x)'

  const violations = ratchet([arrow(12, 1, messy)], [arrow(12, 1, messy), arrow(12, 2, messy)])

  assert.equal(violations.length, 1)
  assert.equal(violations[0].baseComplexity, null)
  assert.equal(violations[0].headComplexity, 12)
})

test('a fingerprint is the block\'s source text with whitespace collapsed', () => {
  const oneLine = 'const a = [1].map((x) => { return x ? 1 : 0 })\n'
  const reflowed = 'const a = [1].map((x) => {\n  return x ?\n    1 : 0\n})\n'

  // Block positions for these sources: 1-based lines and columns, end column exclusive.
  const inline = sourceFingerprint(oneLine, { line: 1, column: 19, endLine: 1, endColumn: 46 })
  const spread = sourceFingerprint(reflowed, { line: 1, column: 19, endLine: 4, endColumn: 2 })

  assert.equal(inline, '(x) => { return x ? 1 : 0 }')
  assert.equal(spread, inline)
})

test('a callback that is not last in its file is still compared', () => {
  const base = keyBlocks('src/x.ts', [
    block('Arrow function', 2, [1, 26], [1, 44]),
    block('Arrow function', 2, [2, 26], [2, 44]),
  ])
  const head = keyBlocks('src/x.ts', [
    block('Arrow function', 4, [1, 26], [1, 70]),
    block('Arrow function', 2, [2, 26], [2, 44]),
  ])

  const violations = evaluate(base, head)

  assert.equal(violations.length, 1)
  assert.equal(violations[0].qualifiedName, 'src/x.ts::Arrow function#1')
  assert.equal(violations[0].baseComplexity, 2)
})

test('a callback is keyed under the block that encloses it', () => {
  const keyed = keyBlocks('A.tsx', [
    block("Function 'Outer'", 3, [1, 1], [5, 2]),
    block('Arrow function', 2, [2, 10], [2, 30]),
  ])

  assert.deepEqual(keyed, {
    "A.tsx::Function 'Outer'#1": 3,
    "A.tsx::Function 'Outer'#1 > Arrow function#1": 2,
  })
})

test('ordinals count per enclosing block, so lines added above keep keys', () => {
  const blocks = (shift) => [
    block("Function 'One'", 2, [1 + shift, 1], [3 + shift, 2]),
    block('Arrow function', 2, [2 + shift, 10], [2 + shift, 30]),
    block("Function 'Two'", 2, [4 + shift, 1], [6 + shift, 2]),
    block('Arrow function', 2, [5 + shift, 10], [5 + shift, 30]),
  ]

  const base = keyBlocks('A.tsx', blocks(0))
  const head = keyBlocks('A.tsx', blocks(7))

  assert.deepEqual(head, base)
  assert.ok(Object.hasOwn(base, "A.tsx::Function 'Two'#1 > Arrow function#1"))
})

test('a block on the line where the previous one ends is its sibling, not its child', () => {
  // `xs.map((x) => ...).filter((y) => ...)` on one line.
  const keyed = keyBlocks('A.tsx', [
    block('Arrow function', 2, [1, 8], [1, 20]),
    block('Arrow function', 3, [1, 29], [1, 41]),
  ])

  assert.deepEqual(keyed, {
    'A.tsx::Arrow function#1': 2,
    'A.tsx::Arrow function#2': 3,
  })
})

test('a block that starts on its enclosing block\'s last line, before its end, is its child', () => {
  // `f((x) => g((y) => (y ? 1 : 0)))` on one line.
  const keyed = keyBlocks('A.tsx', [
    block('Arrow function', 2, [1, 3], [1, 31]),
    block('Arrow function', 2, [1, 12], [1, 30]),
  ])

  assert.deepEqual(keyed, {
    'A.tsx::Arrow function#1': 2,
    'A.tsx::Arrow function#1 > Arrow function#1': 2,
  })
})

test('keys follow source order whatever order the reports arrive in', () => {
  const [first, second] = issueBase()

  const left = block('Arrow function', 2, [3, 8], [3, 20])
  const right = block('Arrow function', 3, [3, 29], [3, 41])

  assert.deepEqual(keyBlocks('src/x.ts', [second, first]), keyBlocks('src/x.ts', [first, second]))
  assert.deepEqual(keyBlocks('src/x.ts', [right, left]), {
    'src/x.ts::Arrow function#1': 2,
    'src/x.ts::Arrow function#2': 3,
  })
})

test('new block above grade B fails', () => {
  const violations = evaluate({}, { 'Foo.tsx::Function \'Messy\'': 15 })

  assert.equal(violations.length, 1)
  assert.equal(violations[0].qualifiedName, "Foo.tsx::Function 'Messy'")
  assert.equal(violations[0].baseComplexity, null)
  assert.equal(violations[0].headComplexity, 15)
})

test('new block at or below grade B passes', () => {
  const violations = evaluate({}, { 'Foo.tsx::Function \'Simple\'': 10 })

  assert.deepEqual(violations, [])
})

test('existing block complexity increases fails', () => {
  const base = { 'Foo.tsx::Function \'Bar\'': 11 }
  const head = { 'Foo.tsx::Function \'Bar\'': 15 }

  const violations = evaluate(base, head)

  assert.equal(violations.length, 1)
  assert.equal(violations[0].baseComplexity, 11)
  assert.equal(violations[0].headComplexity, 15)
})

test('existing block same letter grade but higher complexity still fails', () => {
  // C11 -> C15: same rough band, still a numeric regression.
  const base = { 'Foo.tsx::Function \'Bar\'': 11 }
  const head = { 'Foo.tsx::Function \'Bar\'': 15 }

  const violations = evaluate(base, head)

  assert.equal(violations.length, 1)
})

test('existing block improves passes', () => {
  const base = { 'Foo.tsx::Function \'Bar\'': 30 }
  const head = { 'Foo.tsx::Function \'Bar\'': 12 }

  const violations = evaluate(base, head)

  assert.deepEqual(violations, [])
})

test('unrelated change leaving complexity unchanged passes', () => {
  const base = {
    'Foo.tsx::Function \'Bar\'': 8,
    'Foo.tsx::Function \'Baz\'': 3,
  }
  const head = {
    'Foo.tsx::Function \'Bar\'': 8,
    'Foo.tsx::Function \'Baz\'': 3,
  }

  const violations = evaluate(base, head)

  assert.deepEqual(violations, [])
})

test('each block in a file is evaluated independently', () => {
  const base = {
    'Foo.tsx::Function \'Improved\'': 20,
    'Foo.tsx::Function \'Regressed\'': 5,
  }
  const head = {
    'Foo.tsx::Function \'Improved\'': 5,
    'Foo.tsx::Function \'Regressed\'': 12,
    'Foo.tsx::Function \'New\'': 20,
  }

  const violations = evaluate(base, head)

  assert.equal(violations.length, 2)
  assert.ok(violations.some((v) => v.qualifiedName === "Foo.tsx::Function 'Regressed'"))
  assert.ok(violations.some((v) => v.qualifiedName === "Foo.tsx::Function 'New'"))
})

test('qualified names distinguish same-named functions in different files', () => {
  const base = {}
  const head = {
    'A.tsx::Function \'handleClick\'': 12,
    'B.tsx::Function \'handleClick\'': 5,
  }

  const violations = evaluate(base, head)

  assert.equal(violations.length, 1)
  assert.equal(violations[0].qualifiedName, "A.tsx::Function 'handleClick'")
})
