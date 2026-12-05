namespace ComplexityRatchet.Tests;

public sealed class WorkingTreeSnapshotTests : IDisposable
{
    private readonly TempGitRepo _repo = new();

    public void Dispose() => _repo.Dispose();

    [Fact]
    public void CleanTree_ReturnsHead()
    {
        Assert.Equal(_repo.Git("rev-parse", "HEAD"), WorkingTreeSnapshot.Create(_repo.Root));
    }

    [Fact]
    public void DirtyTree_SnapshotHoldsUncommittedAndUntrackedFiles()
    {
        // #111: the ratchet compared committed history only, so uncommitted edits passed.
        _repo.Write("a.txt", "two");
        _repo.Write("b.txt", "new");

        var snapshot = WorkingTreeSnapshot.Create(_repo.Root);

        Assert.Equal("two", _repo.Git("show", $"{snapshot}:a.txt"));
        Assert.Equal("new", _repo.Git("show", $"{snapshot}:b.txt"));
        Assert.Equal(_repo.Git("rev-parse", "HEAD"), _repo.Git("rev-parse", $"{snapshot}^"));
    }

    [Fact]
    public void DirtyTree_SnapshotOmitsDeletedFiles()
    {
        File.Delete(Path.Combine(_repo.Root, "a.txt"));
        _repo.Write("c.txt", "added");

        var snapshot = WorkingTreeSnapshot.Create(_repo.Root);

        Assert.Equal("c.txt", _repo.Git("ls-tree", "--name-only", snapshot));
    }

    [Fact]
    public void DirtyTree_LeavesIndexAndBranchUntouched()
    {
        _repo.Write("a.txt", "two");
        _repo.Write("b.txt", "new");
        var headBefore = _repo.Git("rev-parse", "HEAD");
        var statusBefore = _repo.Git("status", "--porcelain");

        WorkingTreeSnapshot.Create(_repo.Root);

        Assert.Equal(headBefore, _repo.Git("rev-parse", "HEAD"));
        Assert.Equal(statusBefore, _repo.Git("status", "--porcelain"));
    }
}
