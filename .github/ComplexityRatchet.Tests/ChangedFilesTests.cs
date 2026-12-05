namespace ComplexityRatchet.Tests;

public sealed class ChangedFilesTests : IDisposable
{
    private readonly TempGitRepo _repo = new();

    public void Dispose() => _repo.Dispose();

    [Fact]
    public void ListsCSharpFilesUnderSourceRoots_WithUnusualNamesIntact()
    {
        // Newline-separated, quoted output dropped or mangled paths like these.
        var baseCommit = _repo.Git("rev-parse", "HEAD");
        string[] expected =
        [
            "Api/plain.cs",
            "Api/with space.cs",
            "Api/quo\"te.cs",
            "Api/naïve.cs",
            "Api/new\nline.cs",
        ];
        foreach (var path in expected)
        {
            _repo.Write(path, "class C { }");
        }

        _repo.Write("Api/notes.txt", "not C#");
        _repo.Write("Tests/Outside.cs", "class D { }");
        var headCommit = _repo.Commit("head");

        var changed = ChangedFiles.Between(_repo.Root, baseCommit, headCommit, ["Api/"]);

        Assert.Equal(expected.Order(StringComparer.Ordinal), changed.Order(StringComparer.Ordinal));
    }
}
