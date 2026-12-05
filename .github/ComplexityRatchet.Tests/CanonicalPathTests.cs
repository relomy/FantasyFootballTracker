namespace ComplexityRatchet.Tests;

public sealed class CanonicalPathTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("canonical-path-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void SymlinkedAncestor_ResolvesToPathWithoutLinks()
    {
        // On macOS the temp dir sits under /var -> /private/var. MSBuild compiled the worktree
        // through the real path, so the worktree's .editorconfig (which enables S1541) never
        // applied and the ratchet measured 0 symbols.
        var real = Directory.CreateDirectory(Path.Combine(_root, "real")).FullName;
        var link = Path.Combine(_root, "link");
        Directory.CreateSymbolicLink(link, real);

        var resolved = CanonicalPath.Resolve(Path.Combine(link, "not-yet-created"));

        Assert.EndsWith(
            $"{Path.DirectorySeparatorChar}real{Path.DirectorySeparatorChar}not-yet-created",
            resolved,
            StringComparison.Ordinal
        );
        AssertNoSymlinkedComponents(resolved);
    }

    [Fact]
    public void RelativeSymlinkTarget_ResolvesAgainstLinkDirectory()
    {
        Directory.CreateDirectory(Path.Combine(_root, "real"));
        var link = Path.Combine(_root, "relative-link");
        Directory.CreateSymbolicLink(link, "real");

        var resolved = CanonicalPath.Resolve(link);

        Assert.Equal(Path.Combine(CanonicalPath.Resolve(_root), "real"), resolved);
    }

    [Fact]
    public void ResolvedPath_IsStableUnderSecondResolve()
    {
        var resolved = CanonicalPath.Resolve(_root);

        Assert.Equal(resolved, CanonicalPath.Resolve(resolved));
        AssertNoSymlinkedComponents(resolved);
    }

    private static void AssertNoSymlinkedComponents(string path)
    {
        for (var current = path; current is not null; current = Path.GetDirectoryName(current))
        {
            Assert.Null(new FileInfo(current).LinkTarget);
        }
    }
}
