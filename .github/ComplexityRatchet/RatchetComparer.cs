namespace ComplexityRatchet;

/// <summary>
/// A single cyclomatic-complexity violation surfaced by the ratchet.
/// </summary>
public sealed record RatchetViolation(
    string QualifiedName,
    int HeadComplexity,
    int? BaseComplexity,
    string Reason
);

/// <summary>
/// Compares per-symbol cyclomatic complexity between two revisions and flags:
/// (1) a symbol that exists only at head with complexity worse than radon-equivalent grade B
///     (i.e. greater than 10), and
/// (2) a symbol that exists at both revisions whose complexity increased at head.
///
/// Pure comparison logic with no I/O, so it can be unit tested without git or a build.
/// </summary>
public static class RatchetComparer
{
    public const int NewBlockComplexityCeiling = 10;

    public static IReadOnlyList<RatchetViolation> Evaluate(
        IReadOnlyDictionary<string, int> baseComplexities,
        IReadOnlyDictionary<string, int> headComplexities
    )
    {
        var violations = new List<RatchetViolation>();

        foreach (var (qualifiedName, headComplexity) in headComplexities)
        {
            if (!baseComplexities.TryGetValue(qualifiedName, out var baseComplexity))
            {
                if (headComplexity > NewBlockComplexityCeiling)
                {
                    violations.Add(
                        new RatchetViolation(
                            qualifiedName,
                            headComplexity,
                            BaseComplexity: null,
                            Reason: $"new block has complexity {headComplexity}, worse than grade B "
                                + $"(must be <= {NewBlockComplexityCeiling})"
                        )
                    );
                }

                continue;
            }

            if (headComplexity > baseComplexity)
            {
                violations.Add(
                    new RatchetViolation(
                        qualifiedName,
                        headComplexity,
                        baseComplexity,
                        Reason: $"complexity increased from {baseComplexity} to {headComplexity}"
                    )
                );
            }
        }

        return violations;
    }
}
