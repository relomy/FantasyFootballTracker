import { test } from 'node:test'
import assert from 'node:assert/strict'
import { evaluate } from './comparer.mjs'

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
