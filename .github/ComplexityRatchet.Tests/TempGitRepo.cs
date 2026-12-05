namespace ComplexityRatchet.Tests;

/// <summary>A throwaway Git repository with one committed file, a.txt.</summary>
public sealed class TempGitRepo : IDisposable
{
    public TempGitRepo()
    {
        Git("init", "--quiet");
        Write("a.txt", "one");
        Commit("base");
    }

    public string Root { get; } = Directory.CreateTempSubdirectory("ratchet-repo-").FullName;

    public void Dispose() => Directory.Delete(Root, recursive: true);

    public void Write(string relativePath, string content)
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public string Commit(string message)
    {
        Git("add", "--all");
        Git(
            "-c",
            "user.name=test",
            "-c",
            "user.email=test@example.com",
            "-c",
            "commit.gpgsign=false",
            "commit",
            "--quiet",
            "--no-verify",
            "-m",
            message
        );
        return Git("rev-parse", "HEAD");
    }

    public string Git(params string[] arguments) =>
        ProcessRunner.Git(Root, arguments).TrimEnd('\n');
}
