namespace ComplexityRatchet.Tests;

/// <summary>
/// Canary for the script build step (scripts/verify-backend.sh): a nullable violation in a
/// file-based app must fail the build. The step passes silently if Directory.Build.props stops
/// applying to such apps. The file is built under the test output folder, inside the repo.
/// </summary>
public class ScriptBuildCanaryTests
{
    [Fact]
    public void ANullableViolationInAFileBasedApp_FailsTheBuild()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, $"script-canary-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(
                Path.Combine(dir, "canary.cs"),
                "string name = null;\nSystem.Console.Write(name);\n"
            );

            var result = ProcessRunner.Run(
                dir,
                "dotnet",
                ["build", "canary.cs", "--configuration", "Release"]
            );
            var output = result.Stdout + result.Stderr;

            Assert.True(result.ExitCode != 0, output);
            Assert.Contains("error CS8600", output, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
