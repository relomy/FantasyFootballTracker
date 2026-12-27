using System.Text;
using System.Text.RegularExpressions;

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
/// A symbol whose parameters or generic arity changed has a new key. It is matched by name to
/// the symbols of the same file that disappeared, and may not exceed the highest of them,
/// whatever else changed in the file; the new-block limit and rule (3) do not apply to it.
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
        var file = FileOf(qualifiedName);
        var removed = baseComplexities
            .Where(entry =>
                FileOf(entry.Key) == file
                && !headComplexities.ContainsKey(entry.Key)
                && declaredAtHead?.Contains(entry.Key) != true
            )
            .ToList();
        var stem = StemOf(qualifiedName);
        var replaced = removed.Where(entry => StemOf(entry.Key) == stem).ToList();
        if (replaced.Count > 0)
        {
            return CheckChangedSignature(qualifiedName, headComplexity, replaced);
        }

        var added = headComplexities.Keys.Where(key =>
            FileOf(key) == file && !baseComplexities.ContainsKey(key)
        );
        return CheckAdded(qualifiedName, headComplexity, removed, added.ToList());
    }

    // A block whose signature changed shows up as a removal plus an addition, but it is the same
    // block: it is held to the highest score of the signatures it replaced, whatever else was
    // added or removed in the file, so editing the parameters cannot raise its ceiling.
    private static RatchetViolation? CheckChangedSignature(
        string qualifiedName,
        int headComplexity,
        List<KeyValuePair<string, int>> replaced
    )
    {
        var (oldName, oldComplexity) = replaced
            .OrderByDescending(entry => entry.Value)
            .ThenBy(entry => entry.Key, StringComparer.Ordinal)
            .First();
        return headComplexity > oldComplexity
            ? new RatchetViolation(
                qualifiedName,
                headComplexity,
                oldComplexity,
                Reason: $"complexity {headComplexity}, above {oldComplexity} of {oldName}, the "
                    + "signature it replaced; a block whose parameters changed may not grow"
            )
            : null;
    }

    private static RatchetViolation? CheckAdded(
        string qualifiedName,
        int headComplexity,
        List<KeyValuePair<string, int>> removed,
        List<string> added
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

        // Blocks that only changed signature are paired off above; they do not count here.
        var addedStems = added.Select(StemOf).ToHashSet(StringComparer.Ordinal);
        var removedStems = removed
            .Select(entry => StemOf(entry.Key))
            .ToHashSet(StringComparer.Ordinal);
        var disappeared = removed.Where(entry => !addedStems.Contains(StemOf(entry.Key))).ToList();
        var appeared = added.Count(key => !removedStems.Contains(StemOf(key)));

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

    /// <summary>
    /// The key without its parameter lists, indexer brackets and generic arity, so the old and
    /// new signature of one block share a stem.
    /// </summary>
    private static string StemOf(string key)
    {
        var stem = new StringBuilder();
        var depth = 0;
        foreach (var ch in key)
        {
            if (ch is '(' or '[')
            {
                depth++;
            }
            else if (ch is ')' or ']')
            {
                depth--;
            }
            else if (depth == 0)
            {
                stem.Append(ch);
            }
        }

        return Regex.Replace(
            stem.ToString(),
            @"`\d+",
            "",
            RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1)
        );
    }

    private static string FileOf(string key)
    {
        var separator = key.IndexOf("::", StringComparison.Ordinal);
        return separator < 0 ? string.Empty : key[..separator];
    }
}
