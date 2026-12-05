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
///     (i.e. greater than 10),
/// (2) a symbol that exists at both revisions whose complexity increased at head, and
/// (3) a rename that grew: exactly one symbol appeared and exactly one disappeared in a file,
///     and the new one is more complex than the old. Keys carry no history, so a rename looks
///     like a removal plus an addition. Any other mix of removals and additions is ambiguous
///     and falls back to rule (1), so a rename alongside an unrelated removal is not caught.
///
/// A symbol at complexity 1 draws no S1541 warning, so it is missing from the maps; passing
/// every symbol declared at head keeps one that fell to 1 from counting as disappeared.
/// Keys are "relative/path.cs::Qualified.Name". Pure comparison logic with no I/O, so it can
/// be unit tested without git or a build.
/// </summary>
public static class RatchetComparer
{
    public const int NewBlockComplexityCeiling = 10;

    public static IReadOnlyList<RatchetViolation> Evaluate(
        IReadOnlyDictionary<string, int> baseComplexities,
        IReadOnlyDictionary<string, int> headComplexities,
        IReadOnlySet<string>? declaredAtHead = null
    )
    {
        var violations = new List<RatchetViolation>();

        foreach (var (qualifiedName, headComplexity) in headComplexities)
        {
            var violation = baseComplexities.TryGetValue(qualifiedName, out var baseComplexity)
                ? CheckExisting(qualifiedName, headComplexity, baseComplexity)
                : CheckNew(
                    qualifiedName,
                    headComplexity,
                    baseComplexities,
                    headComplexities,
                    declaredAtHead
                );

            if (violation is not null)
            {
                violations.Add(violation);
            }
        }

        return violations;
    }

    private static RatchetViolation? CheckExisting(
        string qualifiedName,
        int headComplexity,
        int baseComplexity
    ) =>
        headComplexity > baseComplexity
            ? new RatchetViolation(
                qualifiedName,
                headComplexity,
                baseComplexity,
                Reason: $"complexity increased from {baseComplexity} to {headComplexity}"
            )
            : null;

    private static RatchetViolation? CheckNew(
        string qualifiedName,
        int headComplexity,
        IReadOnlyDictionary<string, int> baseComplexities,
        IReadOnlyDictionary<string, int> headComplexities,
        IReadOnlySet<string>? declaredAtHead
    )
    {
        if (headComplexity > NewBlockComplexityCeiling)
        {
            return new RatchetViolation(
                qualifiedName,
                headComplexity,
                BaseComplexity: null,
                Reason: $"new block has complexity {headComplexity}, worse than grade B "
                    + $"(must be <= {NewBlockComplexityCeiling})"
            );
        }

        var file = FileOf(qualifiedName);
        var appeared = headComplexities.Keys.Count(key =>
            FileOf(key) == file && !baseComplexities.ContainsKey(key)
        );
        var disappeared = baseComplexities
            .Where(entry =>
                FileOf(entry.Key) == file
                && !headComplexities.ContainsKey(entry.Key)
                && declaredAtHead?.Contains(entry.Key) != true
            )
            .ToList();

        // Only a one-for-one swap is read as a rename; anything else is plain new code.
        if (appeared != 1 || disappeared.Count != 1 || headComplexity <= disappeared[0].Value)
        {
            return null;
        }

        var (oldName, oldComplexity) = disappeared[0];
        return new RatchetViolation(
            qualifiedName,
            headComplexity,
            oldComplexity,
            Reason: $"new block has complexity {headComplexity}, above {oldComplexity} of "
                + $"{oldName}, the only block that disappeared from the same file; a renamed "
                + "block may not grow"
        );
    }

    private static string FileOf(string key)
    {
        var separator = key.IndexOf("::", StringComparison.Ordinal);
        return separator < 0 ? string.Empty : key[..separator];
    }
}
