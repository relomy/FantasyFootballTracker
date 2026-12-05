// Pure comparison logic for the frontend complexity ratchet — no I/O, so it can be unit
// tested without git, npm, or eslint. Mirrors .github/ComplexityRatchet/RatchetComparer.cs.

export const NEW_BLOCK_COMPLEXITY_CEILING = 10

/**
 * One measured block as plain data. Positions are 1-based; the end is just past the block.
 * @typedef {{ name: string, complexity: number, line: number, column: number, endLine: number, endColumn: number }} Block
 */

/**
 * Keys every measured block of one file, so base and head are compared block by block.
 *
 * Matching rule: a key is `<file>::` plus the path of enclosing measured blocks down to the
 * block, one `<name>#<ordinal>` step per level, joined by ` > `. A block's enclosing block is
 * the innermost other block whose range contains its start. The ordinal counts the earlier
 * blocks with the same name and the same enclosing block, from 1, in source order. Base and
 * head blocks match when their keys are equal.
 *
 * So code added above or inside a block moves positions but not keys, and removing one
 * anonymous callback leaves callbacks in other enclosing blocks alone. Limits: a same-named
 * block added before a sibling shifts that sibling's ordinal, so it is compared with its
 * neighbour's baseline. Only reported blocks enclose, so a block whose enclosing function is
 * not measured is keyed under the next measured one out, or the file.
 *
 * @param {string} file
 * @param {Block[]} blocks
 * @returns {Record<string, number>}
 */
export function keyBlocks(file, blocks) {
  const keyed = {}
  const root = { steps: [], seen: new Map() }
  const open = []

  for (const block of [...blocks].sort(compareStarts)) {
    while (open.length > 0 && !startsBefore(block, open.at(-1))) {
      open.pop()
    }

    const parent = open.at(-1) ?? root
    const ordinal = (parent.seen.get(block.name) ?? 0) + 1
    parent.seen.set(block.name, ordinal)

    const steps = [...parent.steps, `${block.name}#${ordinal}`]
    keyed[`${file}::${steps.join(' > ')}`] = block.complexity
    open.push({ ...block, steps, seen: new Map() })
  }

  return keyed
}

function compareStarts(a, b) {
  return a.line - b.line || a.column - b.column
}

/** True when `block` starts before `enclosing` ends, i.e. inside it (blocks never overlap). */
function startsBefore(block, enclosing) {
  return (
    block.line < enclosing.endLine ||
    (block.line === enclosing.endLine && block.column < enclosing.endColumn)
  )
}

/**
 * @param {Record<string, number>} baseComplexities
 * @param {Record<string, number>} headComplexities
 * @returns {{ qualifiedName: string, headComplexity: number, baseComplexity: number | null, reason: string }[]}
 */
export function evaluate(baseComplexities, headComplexities) {
  const violations = []

  for (const [qualifiedName, headComplexity] of Object.entries(headComplexities)) {
    const hasBase = Object.hasOwn(baseComplexities, qualifiedName)

    if (!hasBase) {
      if (headComplexity > NEW_BLOCK_COMPLEXITY_CEILING) {
        violations.push({
          qualifiedName,
          headComplexity,
          baseComplexity: null,
          reason: `new block has complexity ${headComplexity}, worse than grade B (must be <= ${NEW_BLOCK_COMPLEXITY_CEILING})`,
        })
      }
      continue
    }

    const baseComplexity = baseComplexities[qualifiedName]
    if (headComplexity > baseComplexity) {
      violations.push({
        qualifiedName,
        headComplexity,
        baseComplexity,
        reason: `complexity increased from ${baseComplexity} to ${headComplexity}`,
      })
    }
  }

  return violations
}
