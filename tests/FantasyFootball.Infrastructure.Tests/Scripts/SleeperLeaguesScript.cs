using System.Diagnostics;

namespace FantasyFootball.Infrastructure.Tests.Scripts;

/// <summary>Builds <c>scripts/sleeper-leagues.cs</c> once and runs the built program.</summary>
public sealed class SleeperLeaguesScript : IAsyncLifetime
{
    private string _program = "";

    public async Task InitializeAsync()
    {
        // Tests run from bin/<configuration>/<framework>/, inside the repository.
        var output = new DirectoryInfo(AppContext.BaseDirectory);
        var root = output;
        while (!File.Exists(Path.Combine(root.FullName, "FantasyFootballTracker.sln")))
            root = root.Parent ?? throw new InvalidOperationException("Repository root not found.");

        var build = await RunDotnetAsync(
            root.FullName,
            "build",
            "scripts/sleeper-leagues.cs",
            "--configuration",
            output.Parent!.Name,
            "-t:Build",
            "-getProperty:TargetPath"
        );
        Assert.True(build.ExitCode == 0, build.Stdout + build.Stderr);
        _program = build.Stdout.Trim();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public Task<(int ExitCode, string Stdout, string Stderr)> RunAsync(
        string workingDirectory,
        params string[] args
    ) => RunDotnetAsync(workingDirectory, [_program, .. args]);

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunDotnetAsync(
        string workingDirectory,
        params string[] args
    )
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await stdout, await stderr);
    }
}
