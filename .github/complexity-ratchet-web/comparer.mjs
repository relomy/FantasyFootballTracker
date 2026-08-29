// Pure comparison logic for the frontend complexity ratchet — no I/O, so it can be unit
// tested without git, npm, or eslint. Mirrors .github/ComplexityRatchet/RatchetComparer.cs.

export const NEW_BLOCK_COMPLEXITY_CEILING = 10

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
