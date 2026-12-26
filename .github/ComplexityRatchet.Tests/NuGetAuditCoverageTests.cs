using System.Text.Json;
using System.Xml.Linq;

namespace ComplexityRatchet.Tests;

/// <summary>
/// The audit policy only protects what it applies to and what scripts/verify-backend.sh restores:
/// every project and file-based script, against the repo's audit source.
/// </summary>
public class NuGetAuditCoverageTests
{
    private const string Solution = "FantasyFootballTracker.sln";
    private const string ToolingTests =
        ".github/ComplexityRatchet.Tests/ComplexityRatchet.Tests.csproj";

    private static readonly string RepoRoot = ProcessRunner
        .Git(AppContext.BaseDirectory, "rev-parse", "--show-toplevel")
        .Trim();

    [Fact]
    public void EveryProject_HasTheAuditPolicy()
    {
        foreach (var project in TrackedFiles("*.csproj"))
        {
            var result = ProcessRunner.Run(
                RepoRoot,
                "dotnet",
                [
                    "msbuild",
                    project,
                    "-getProperty:NuGetAudit,NuGetAuditMode,NuGetAuditLevel,WarningsAsErrors,WarningsNotAsErrors",
                ]
            );
            Assert.True(result.ExitCode == 0, result.Stdout + result.Stderr);
            using var json = JsonDocument.Parse(result.Stdout);
            var properties = json.RootElement.GetProperty("Properties");
            string Value(string name) => properties.GetProperty(name).GetString() ?? "";

            Assert.Equal("true", Value("NuGetAudit"));
            Assert.Equal("all", Value("NuGetAuditMode"));
            Assert.Equal("low", Value("NuGetAuditLevel"));
            Assert.Superset(
                new HashSet<string> { "NU1900", "NU1903", "NU1904", "NU1905" },
                Codes(Value("WarningsAsErrors"))
            );
            Assert.Superset(
                new HashSet<string> { "NU1901", "NU1902" },
                Codes(Value("WarningsNotAsErrors"))
            );
        }
    }

    [Fact]
    public void EveryProject_IsInTheSolutionOrTheToolingRestore()
    {
        var solution = File.ReadAllText(Path.Combine(RepoRoot, Solution)).Replace('\\', '/');

        var uncovered = TrackedFiles("*.csproj")
            .Where(p => !p.StartsWith(".github/ComplexityRatchet", StringComparison.Ordinal))
            .Where(p => !solution.Contains($"\"{p}\"", StringComparison.Ordinal));

        Assert.Empty(uncovered);
    }

    [Fact]
    public void TheRepoNamesItsAuditSource()
    {
        var sources = XDocument
            .Load(Path.Combine(RepoRoot, "nuget.config"))
            .Descendants("auditSources")
            .Elements("add")
            .Select(e => (string?)e.Attribute("value"));

        Assert.Equal(["https://api.nuget.org/v3/index.json"], sources);
    }

    [Fact]
    public void VerifyBackend_ForcesAFreshAuditOfEveryRestoreRoot()
    {
        var (exitCode, calls) = RunVerifyBackend(failOn: "");

        Assert.Equal(0, exitCode);
        string[] roots = [Solution, ToolingTests, .. TrackedFiles("scripts/*.cs")];
        Assert.Equal(
            roots.Select(root => $"restore {root} --force | empty-cache"),
            calls.Where(call => call.StartsWith("restore ", StringComparison.Ordinal))
        );
    }

    [Theory]
    [InlineData(Solution)]
    [InlineData(ToolingTests)]
    public void VerifyBackend_StopsWhenARestoreFails(string root)
    {
        var (exitCode, calls) = RunVerifyBackend(failOn: $"restore {root} --force");

        Assert.NotEqual(0, exitCode);
        Assert.DoesNotContain(calls, call => call.StartsWith("build ", StringComparison.Ordinal));
    }

    /// <summary>
    /// Runs the script with a fake dotnet that records each call and whether the HTTP cache it was
    /// given was empty, and fails the call named by <paramref name="failOn"/>.
    /// </summary>
    private static (int ExitCode, string[] Calls) RunVerifyBackend(string failOn)
    {
        var bin = Directory.CreateTempSubdirectory("fake-dotnet-").FullName;
        try
        {
            var log = Path.Combine(bin, "calls.log");
            var fake = Path.Combine(bin, "dotnet");
            File.WriteAllText(
                fake,
                """
                #!/bin/sh
                cache=no-cache
                if [ -d "$NUGET_HTTP_CACHE_PATH" ] && [ -z "$(ls -A "$NUGET_HTTP_CACHE_PATH")" ]; then
                    cache=empty-cache
                fi
                printf '%s | %s\n' "$*" "$cache" >>"$FAKE_DOTNET_LOG"
                [ "$*" != "$FAKE_DOTNET_FAIL_ON" ]
                """
            );
            Assert.Equal(0, ProcessRunner.Run(bin, "chmod", ["+x", fake]).ExitCode);

            var result = ProcessRunner.Run(
                RepoRoot,
                "sh",
                ["scripts/verify-backend.sh"],
                new Dictionary<string, string>
                {
                    ["PATH"] = $"{bin}:{Environment.GetEnvironmentVariable("PATH")}",
                    ["VERIFY_BASE_REF"] = "HEAD",
                    ["FAKE_DOTNET_LOG"] = log,
                    ["FAKE_DOTNET_FAIL_ON"] = failOn,
                }
            );
            return (result.ExitCode, File.ReadAllLines(log));
        }
        finally
        {
            Directory.Delete(bin, recursive: true);
        }
    }

    private static HashSet<string> Codes(string list) =>
        [.. list.Split([';', ','], StringSplitOptions.RemoveEmptyEntries)];

    private static string[] TrackedFiles(string pattern) =>
        ProcessRunner
            .Git(RepoRoot, "ls-files", "--cached", "--others", "--exclude-standard", "--", pattern)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
