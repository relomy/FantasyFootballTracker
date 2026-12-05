namespace ComplexityRatchet;

/// <summary>
/// Resolves every symbolic link in a path, like POSIX realpath, but tolerates trailing
/// components that don't exist yet. The ratchet builds worktrees from canonical paths because
/// MSBuild compiles through real paths: a worktree reached via a link (macOS temp dirs sit
/// under /var -> /private/var) has an .editorconfig that never matches its own sources.
/// </summary>
public static class CanonicalPath
{
    private const int MaxLinkHops = 40;

    public static string Resolve(string path) => Resolve(path, MaxLinkHops);

    private static string Resolve(string path, int hopsLeft)
    {
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        var resolved = root;
        var segments = full[root.Length..]
            .Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

        foreach (var segment in segments)
        {
            var candidate = Path.Combine(resolved, segment);
            var target = new FileInfo(candidate).LinkTarget;
            if (target is null)
            {
                resolved = candidate;
                continue;
            }

            if (hopsLeft == 0)
            {
                throw new IOException($"Too many levels of symbolic links in {path}");
            }

            // An absolute target replaces the prefix; a relative one is relative to the link's
            // directory. Resolve again: the target may itself pass through links.
            resolved = Resolve(Path.Combine(resolved, target), hopsLeft - 1);
        }

        return resolved;
    }
}
