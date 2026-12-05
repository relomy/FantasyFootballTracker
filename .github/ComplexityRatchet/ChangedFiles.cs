namespace ComplexityRatchet;

/// <summary>Lists the C# files that differ between two revisions.</summary>
public static class ChangedFiles
{
    /// <summary>
    /// Repository-relative C# paths changed between the revisions under any source root.
    /// NUL-separated output keeps paths with spaces, quotes, newlines or non-ASCII intact.
    /// </summary>
    public static IReadOnlySet<string> Between(
        string repoRoot,
        string baseRef,
        string headRef,
        IReadOnlyList<string> sourceRoots
    ) =>
        ProcessRunner
            .Git(repoRoot, "diff", "--name-only", "-z", baseRef, headRef, "--", "*.cs")
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(f => sourceRoots.Any(root => f.StartsWith(root, StringComparison.Ordinal)))
            .ToHashSet(StringComparer.Ordinal);
}
