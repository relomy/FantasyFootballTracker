namespace ComplexityRatchet.Tests;

/// <summary>
/// End-to-end canary for the backend complexity ratchet (scripts/verify-backend.sh). The ratchet
/// prints "Ratchet passes" when it finds no changed files, so a git diff or source-root filter
/// that silently matches nothing would pass every change unmeasured. ChangedFilesTests passes
/// its own roots; this runs the built ratchet, with Program's real roots, on a temp repo where
/// a commit grows one method under FantasyFootball.Api/ and expects it to fail.
/// </summary>
public sealed class RatchetCanaryTests : IDisposable
{
    // The analyzer setup the ratchet measures with, copied from the real repo.
    private static readonly string[] ConfigFiles =
    [
        "Directory.Build.props",
        "NuGetAudit.props",
        "SonarLint.xml",
        ".editorconfig",
        "BannedSymbols.txt",
        "global.json",
    ];

    private const string Project = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>
        </Project>
        """;

    private const string ProjectGuid = "{11111111-1111-1111-1111-111111111111}";

    private const string Solution = $$"""
        Microsoft Visual Studio Solution File, Format Version 12.00
        Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Canary", "FantasyFootball.Api\Canary.csproj", "{{ProjectGuid}}"
        EndProject
        Global
        	GlobalSection(SolutionConfigurationPlatforms) = preSolution
        		Release|Any CPU = Release|Any CPU
        	EndGlobalSection
        	GlobalSection(ProjectConfigurationPlatforms) = postSolution
        		{{ProjectGuid}}.Release|Any CPU.ActiveCfg = Release|Any CPU
        		{{ProjectGuid}}.Release|Any CPU.Build.0 = Release|Any CPU
        	EndGlobalSection
        EndGlobal

        """;

    private readonly TempGitRepo _repo = new();

    public void Dispose() => _repo.Dispose();

    [Fact]
    public void AMethodThatGrowsUnderASourceRoot_FailsTheRatchet()
    {
        var realRoot = ProcessRunner
            .Git(AppContext.BaseDirectory, "rev-parse", "--show-toplevel")
            .Trim();
        foreach (var file in ConfigFiles)
        {
            _repo.Write(file, File.ReadAllText(Path.Combine(realRoot, file)));
        }

        _repo.Write("Canary.sln", Solution);
        _repo.Write("FantasyFootball.Api/Canary.csproj", Project);
        _repo.Write("FantasyFootball.Api/Canary.cs", Source(ifCount: 1));
        var baseCommit = _repo.Commit("base");
        _repo.Write("FantasyFootball.Api/Canary.cs", Source(ifCount: 2));
        var headCommit = _repo.Commit("head");

        var ratchet = Path.Combine(AppContext.BaseDirectory, "ComplexityRatchet.dll");
        var result = ProcessRunner.Run(
            _repo.Root,
            "dotnet",
            [ratchet, "--base", baseCommit, "--head", headCommit]
        );
        var output = result.Stdout + result.Stderr;

        Assert.True(result.ExitCode != 0, output);
        Assert.Contains(
            "Complexity ratchet FAILED (1 violation(s))",
            output,
            StringComparison.Ordinal
        );
        Assert.Contains("FantasyFootball.Api/Canary.cs::", output, StringComparison.Ordinal);
    }

    /// <summary>One method of complexity ifCount + 1.</summary>
    private static string Source(int ifCount)
    {
        var ifs = string.Concat(
            Enumerable.Range(1, ifCount).Select(i => $"        if (n == {i}) return {i};\n")
        );
        return "namespace Canary;\n\npublic static class Grower\n{\n"
            + "    public static int Pick(int n)\n    {\n"
            + ifs
            + "        return 0;\n    }\n}\n";
    }
}
