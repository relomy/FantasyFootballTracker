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
/// (3) a symbol that exists only at head, in a file where symbols disappeared, whose
///     complexity exceeds the most complex disappeared symbol. Keys carry no history, so a
///     rename looks like a removal plus an addition; this holds the "new" name to the old one.
///
/// Keys are "relative/path.cs::Qualified.Name". Pure comparison logic with no I/O, so it can
/// be unit tested without git or a build.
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
            var violation = baseComplexities.TryGetValue(qualifiedName, out var baseComplexity)
                ? CheckExisting(qualifiedName, headComplexity, baseComplexity)
                : CheckNew(qualifiedName, headComplexity, baseComplexities, headComplexities);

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
        IReadOnlyDictionary<string, int> headComplexities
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
        var removed = baseComplexities
            .Where(entry => FileOf(entry.Key) == file && !headComplexities.ContainsKey(entry.Key))
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .FirstOrDefault();

        if (removed.Key is null || headComplexity <= removed.Value)
        {
            return null;
        }

        return new RatchetViolation(
            qualifiedName,
            headComplexity,
            removed.Value,
            Reason: $"new block has complexity {headComplexity}, above {removed.Value} of "
                + $"{removed.Key}, which disappeared from the same file; a renamed block "
                + "may not grow"
        );
    }

    private static string FileOf(string key)
    {
        var separator = key.IndexOf("::", StringComparison.Ordinal);
        return separator < 0 ? string.Empty : key[..separator];
    }
}
