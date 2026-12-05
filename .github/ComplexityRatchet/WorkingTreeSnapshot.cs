namespace ComplexityRatchet;

/// <summary>
/// Captures the working tree as a commit so the ratchet measures what is on disk, not only
/// what is committed. Uses a throwaway index file, so the real index, stash, branch and
/// working tree are untouched; the commit is unreferenced and left for git gc.
/// </summary>
public static class WorkingTreeSnapshot
{
    /// <summary>
    /// Returns a commit parented on HEAD holding tracked edits, deletions and untracked
    /// non-ignored files, or HEAD itself when the working tree is clean.
    /// </summary>
    public static string Create(string repoRoot)
    {
        var head = Git(repoRoot, "rev-parse HEAD");
        if (Git(repoRoot, "status --porcelain --untracked-files=all").Length == 0)
        {
            return head;
        }

        var indexFile = Path.Combine(
            Path.GetTempPath(),
            $"complexity-ratchet-index-{Guid.NewGuid():N}"
        );
        var environment = new Dictionary<string, string>
        {
            ["GIT_INDEX_FILE"] = indexFile,
            ["GIT_AUTHOR_NAME"] = "complexity-ratchet",
            ["GIT_AUTHOR_EMAIL"] = "complexity-ratchet@localhost",
            ["GIT_COMMITTER_NAME"] = "complexity-ratchet",
            ["GIT_COMMITTER_EMAIL"] = "complexity-ratchet@localhost",
        };

        try
        {
            Git(repoRoot, "read-tree HEAD", environment);
            Git(repoRoot, "add --all", environment);
            var tree = Git(repoRoot, "write-tree", environment);
            return Git(
                repoRoot,
                $"-c commit.gpgsign=false commit-tree {tree} -p {head} -m \"complexity ratchet working-tree snapshot\"",
                environment
            );
        }
        finally
        {
            File.Delete(indexFile);
        }
    }

    private static string Git(
        string repoRoot,
        string arguments,
        IReadOnlyDictionary<string, string>? environment = null
    ) => ProcessRunner.Run(repoRoot, "git", arguments, environment: environment).Trim();
}
