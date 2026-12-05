namespace ComplexityRatchet.Tests;

public sealed class ScratchWorktreeTests : IDisposable
{
    private readonly TempGitRepo _repo = new();

    public void Dispose() => _repo.Dispose();

    [Fact]
    public void Dispose_RemovesTheWorktree()
    {
        using var log = new StringWriter();
        var worktree = ScratchWorktree.Add(_repo.Root, "HEAD", "base", log);
        Assert.True(File.Exists(Path.Combine(worktree.Root, "a.txt")));

        worktree.Dispose();

        Assert.False(Directory.Exists(worktree.Root));
        Assert.DoesNotContain(worktree.Root, _repo.Git("worktree", "list", "--porcelain"));
        Assert.Equal(string.Empty, log.ToString());
    }

    [Fact]
    public void Dispose_WhenRemoveFails_WarnsAndPrunes()
    {
        // A swallowed failure left stale worktree entries behind with no trace.
        using var log = new StringWriter();
        var worktree = ScratchWorktree.Add(_repo.Root, "HEAD", "base", log);
        // Without its .git link file, `git worktree remove` fails validation.
        File.Delete(Path.Combine(worktree.Root, ".git"));

        worktree.Dispose();

        Assert.Contains("::warning::", log.ToString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(worktree.Root));
        Assert.DoesNotContain(worktree.Root, _repo.Git("worktree", "list", "--porcelain"));
    }
}
