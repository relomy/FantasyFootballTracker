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
    /// A failed build can still emit S1541 warnings for the projects it compiled; comparing
    /// that partial output would pass or fail on incomplete data. <paramref name="output"/> is
    /// standard output and standard error together; with no error line, the last 40 non-empty
    /// lines are shown instead.
    /// </summary>
    public static void EnsureBuildSucceeded(int exitCode, string output, string label)
    {
        if (exitCode == 0)
        {
            return;
        }

        var errors = output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => line.Contains(": error ", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .Take(20)
            .ToList();
        if (errors.Count == 0)
        {
            errors = output
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .TakeLast(40)
                .ToList();
        }

        throw new InvalidOperationException(
            $"[{label}] the build failed with exit code {exitCode}, so its complexity "
                + $"measurements are incomplete:\n{string.Join('\n', errors)}"
        );
    }

    /// <summary>
    /// One score per key. Symbols that still resolve to the same key (for example explicit
    /// interface implementations of the same method name and parameters) keep the highest
    /// score, so the result never depends on the order of the analyzer's warnings.
    /// </summary>
    public static Dictionary<string, int> Combine(IEnumerable<KeyValuePair<string, int>> measured)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (key, complexity) in measured)
        {
            result[key] = result.TryGetValue(key, out var existing)
                ? Math.Max(existing, complexity)
                : complexity;
        }

        return result;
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
