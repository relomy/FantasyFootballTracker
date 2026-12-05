namespace ComplexityRatchet;

/// <summary>Guards against the ratchet passing because it measured nothing.</summary>
public static class MeasurementCheck
{
    /// <summary>
    /// With the S1541 threshold lowered to 1, any build of this solution warns on every
    /// branching method. A build with no S1541 warning at all means the rule never ran, and
    /// comparing two empty maps would pass vacuously.
    /// </summary>
    public static void EnsureAnalyzerRan(int warningCount, string label)
    {
        if (warningCount == 0)
        {
            throw new InvalidOperationException(
                $"[{label}] the build reported no S1541 complexity warnings, so the rule did "
                    + "not run and nothing was measured. Check that the worktree's "
                    + ".editorconfig and SonarLint.xml apply to its sources."
            );
        }
    }

    /// <summary>
    /// Changed files with no measured symbol, so the log names what the ratchet could not see:
    /// files of complexity-1 members only, interfaces, records, or deleted files.
    /// </summary>
    public static IReadOnlyList<string> UnmeasuredFiles(
        IEnumerable<string> changedFiles,
        IEnumerable<string> measuredKeys
    )
    {
        var measuredFiles = measuredKeys
            .Select(key => key.Split("::", 2)[0])
            .ToHashSet(StringComparer.Ordinal);
        return changedFiles
            .Where(file => !measuredFiles.Contains(file))
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
