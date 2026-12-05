// Pure comparison logic for the frontend complexity ratchet — no I/O, so it can be unit
// tested without git, npm, or oxlint. Mirrors .github/ComplexityRatchet/RatchetComparer.cs.

export const NEW_BLOCK_COMPLEXITY_CEILING = 10

/**
 * One measured block as plain data. Positions are 1-based; the end is just past the block.
 * The fingerprint is the block's source text from `sourceFingerprint`.
 * @typedef {{ name: string, complexity: number, line: number, column: number, endLine: number, endColumn: number, fingerprint: string }} Block
 */

/**
 * A block's source text, sliced by its start and end positions, with each whitespace run
 * collapsed to one space. Reformatting a block or moving it keeps its fingerprint.
 *
 * @param {string} content the whole file
 * @param {{ line: number, column: number, endLine: number, endColumn: number }} position
 * @returns {string}
 */
export function sourceFingerprint(content, { line, column, endLine, endColumn }) {
  const lines = content.split('\n').slice(line - 1, endLine)
  lines[lines.length - 1] = lines.at(-1).slice(0, endColumn - 1)
  lines[0] = lines[0].slice(column - 1)
  return lines.join('\n').replace(/\s+/g, ' ').trim()
}

/**
 * Keys the blocks of one file at base and head that may have changed, so `evaluate` compares
 * them block by block.
 *
 * Matching rule, in two passes. First, a head block and a base block with the same fingerprint
 * are unchanged: identical text has identical complexity, so the pair is dropped and never
 * compared with any other block's baseline. Repeated texts pair in source order, as many times
 * as both sides have them. Second, the unpaired blocks on each side are keyed by `keyBlocks`,
 * counting enclosing blocks and ordinals among the unpaired blocks only, and match when their
 * keys are equal.
 *
 * So inserting or removing a callback never shifts an unchanged sibling onto another
 * baseline. Limit: an edited block is keyed by ordinal, so if a same-named sibling in the
 * same enclosing block is also added or removed, the edited block is compared with that
 * sibling's baseline, or treated as new.
 *
 * @param {string} file
 * @param {Block[]} baseBlocks
 * @param {Block[]} headBlocks
 * @returns {{ base: Record<string, number>, head: Record<string, number> }}
 */
export function keyChangedBlocks(file, baseBlocks, headBlocks) {
  return {
    base: keyBlocks(file, withoutPaired(baseBlocks, headBlocks)),
    head: keyBlocks(file, withoutPaired(headBlocks, baseBlocks)),
  }
}

/** `blocks` minus, per fingerprint, the first as many as `others` has, in source order. */
function withoutPaired(blocks, others) {
  const available = new Map()
  for (const other of others) {
    available.set(other.fingerprint, (available.get(other.fingerprint) ?? 0) + 1)
  }

  return [...blocks].sort(compareStarts).filter((block) => {
    const left = available.get(block.fingerprint) ?? 0
    if (left === 0) {
      return true
    }
    available.set(block.fingerprint, left - 1)
    return false
  })
}

/**
 * Keys every given block of one file.
 *
 * A key is `<file>::` plus the path of enclosing given blocks down to the block, one
 * `<name>#<ordinal>` step per level, joined by ` > `. A block's enclosing block is the
 * innermost other block whose range contains its start. The ordinal counts the earlier blocks
 * with the same name and the same enclosing block, from 1, in source order.
 *
 * So code added above or inside a block moves positions but not keys. Only given blocks
 * enclose, so a block whose enclosing function is not measured, or was paired as unchanged,
 * is keyed under the next one out, or the file.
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
