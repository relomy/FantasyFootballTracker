namespace ComplexityRatchet.Tests;

public sealed class WorkingTreeSnapshotTests : IDisposable
{
    private readonly string _repo = Directory
        .CreateTempSubdirectory("working-tree-snapshot-")
        .FullName;

    public WorkingTreeSnapshotTests()
    {
        Git("init --quiet");
        File.WriteAllText(Path.Combine(_repo, "a.txt"), "one");
        Git("add a.txt");
        Git(
            "-c user.name=test -c user.email=test@example.com -c commit.gpgsign=false "
                + "commit --quiet --no-verify -m base"
        );
    }

    public void Dispose() => Directory.Delete(_repo, recursive: true);

    [Fact]
    public void CleanTree_ReturnsHead()
    {
        Assert.Equal(Git("rev-parse HEAD"), WorkingTreeSnapshot.Create(_repo));
    }

    [Fact]
    public void DirtyTree_SnapshotHoldsUncommittedAndUntrackedFiles()
    {
        // #111: the ratchet compared committed history only, so uncommitted edits passed.
        File.WriteAllText(Path.Combine(_repo, "a.txt"), "two");
        File.WriteAllText(Path.Combine(_repo, "b.txt"), "new");

        var snapshot = WorkingTreeSnapshot.Create(_repo);

        Assert.Equal("two", Git($"show {snapshot}:a.txt"));
        Assert.Equal("new", Git($"show {snapshot}:b.txt"));
        Assert.Equal(Git("rev-parse HEAD"), Git($"rev-parse {snapshot}^"));
    }

    [Fact]
    public void DirtyTree_SnapshotOmitsDeletedFiles()
    {
        File.Delete(Path.Combine(_repo, "a.txt"));
        File.WriteAllText(Path.Combine(_repo, "c.txt"), "added");

        var snapshot = WorkingTreeSnapshot.Create(_repo);

        Assert.Equal("c.txt", Git($"ls-tree --name-only {snapshot}"));
    }

    [Fact]
    public void DirtyTree_LeavesIndexAndBranchUntouched()
    {
        File.WriteAllText(Path.Combine(_repo, "a.txt"), "two");
        File.WriteAllText(Path.Combine(_repo, "b.txt"), "new");
        var headBefore = Git("rev-parse HEAD");
        var statusBefore = Git("status --porcelain");

        WorkingTreeSnapshot.Create(_repo);

        Assert.Equal(headBefore, Git("rev-parse HEAD"));
        Assert.Equal(statusBefore, Git("status --porcelain"));
    }

    private string Git(string arguments) =>
        ProcessRunner.Run(_repo, "git", arguments).TrimEnd('\n');
}
