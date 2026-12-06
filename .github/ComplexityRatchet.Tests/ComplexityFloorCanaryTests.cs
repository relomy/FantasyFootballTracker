namespace ComplexityRatchet.Tests;

/// <summary>
/// Canary for the backend complexity floor (scripts/verify-backend.sh): a method one over the
/// limit must fail the build. The floor passes silently if SonarAnalyzer.CSharp leaves
/// Directory.Build.props, S1541 is turned off in .editorconfig, or SonarLint.xml's threshold
/// stops applying. The project is built under the test output folder, inside the repo, so all
/// three apply to it as they do to the solution.
/// </summary>
public class ComplexityFloorCanaryTests
{
    private const string Project = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>
        </Project>
        """;

    [Fact]
    public void AMethodOfComplexity21_FailsTheFloorBuild()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, $"floor-canary-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "Canary.csproj"), Project);
            File.WriteAllText(Path.Combine(dir, "Canary.cs"), OverFloorSource());

            // The same build flag as the floor step in scripts/verify-backend.sh.
            var result = ProcessRunner.Run(
                dir,
                "dotnet",
                ["build", "Canary.csproj", "--configuration", "Release", "-warnaserror:S1541"]
            );
            var output = result.Stdout + result.Stderr;

            Assert.True(result.ExitCode != 0, output);
            Assert.Contains(
                "error S1541: The Cyclomatic Complexity of this method is 21 which is greater than 20 authorized.",
                output,
                StringComparison.Ordinal
            );
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>One method of complexity 21: 1 for the method and 1 for each of 20 ifs.</summary>
    private static string OverFloorSource()
    {
        var ifs = string.Concat(
            Enumerable.Range(1, 20).Select(i => $"        if (n == {i}) return {i};\n")
        );
        return "namespace Canary;\n\npublic static class OverFloor\n{\n"
            + "    public static int Pick(int n)\n    {\n"
            + ifs
            + "        return 0;\n    }\n}\n";
    }
}
