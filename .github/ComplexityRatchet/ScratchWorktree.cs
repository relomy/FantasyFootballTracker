namespace ComplexityRatchet;

/// <summary>A detached worktree of one revision under the canonical temp directory.</summary>
public sealed class ScratchWorktree : IDisposable
{
    private readonly string _repoRoot;
    private readonly TextWriter _log;

    private ScratchWorktree(string repoRoot, string root, TextWriter log)
    {
        _repoRoot = repoRoot;
        Root = root;
        _log = log;
    }

    public string Root { get; }

    /// <summary>
    /// Canonical, so MSBuild's real-path view of the sources matches the worktree's
    /// .editorconfig and the paths in its warnings.
    /// </summary>
    public static ScratchWorktree Add(
        string repoRoot,
        string revision,
        string label,
        TextWriter? log = null
    )
    {
        var root = Path.Combine(
            CanonicalPath.Resolve(Path.GetTempPath()),
            $"complexity-ratchet-{label}-{Guid.NewGuid():N}"
        );
        ProcessRunner.Git(repoRoot, "worktree", "add", "--detach", root, revision);
        return new ScratchWorktree(repoRoot, root, log ?? Console.Out);
    }

    /// <summary>Removes the worktree; on failure, warns, deletes it and prunes git's record.</summary>
    public void Dispose()
    {
        try
        {
            ProcessRunner.Git(_repoRoot, "worktree", "remove", "--force", Root);
        }
        catch (InvalidOperationException ex)
        {
            _log.WriteLine($"::warning::could not remove ratchet worktree {Root}: {ex.Message}");
            DeleteAndPrune();
        }
    }

    private void DeleteAndPrune()
    {
        try
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }

            ProcessRunner.Git(_repoRoot, "worktree", "prune");
        }
        catch (Exception ex)
            when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _log.WriteLine($"::warning::could not prune ratchet worktree {Root}: {ex.Message}");
        }
    }
}
