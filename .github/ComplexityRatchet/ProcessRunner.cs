using System.Diagnostics;

namespace ComplexityRatchet;

public sealed record ProcessResult(int ExitCode, string Stdout, string Stderr);

/// <summary>Runs child processes; the one wrapper for both git and dotnet.</summary>
public static class ProcessRunner
{
    /// <summary>Runs to completion and returns the exit code and output, failed or not.</summary>
    public static ProcessResult Run(
        string workingDirectory,
        string fileName,
        IEnumerable<string> arguments,
        IReadOnlyDictionary<string, string>? environment = null
    )
    {
        var psi = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            psi.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment ?? new Dictionary<string, string>())
        {
            psi.Environment[name] = value;
        }

        using var process =
            Process.Start(psi)
            ?? throw new InvalidOperationException($"Failed to start {fileName}");
        var stderrTask = process.StandardError.ReadToEndAsync();
        var stdout = process.StandardOutput.ReadToEnd();
        var stderr = stderrTask.GetAwaiter().GetResult();
        process.WaitForExit();
        return new ProcessResult(process.ExitCode, stdout, stderr);
    }

    /// <summary>Runs git and returns its standard output; throws when git fails.</summary>
    public static string Git(string workingDirectory, params string[] arguments) =>
        GitWithEnvironment(workingDirectory, environment: null, arguments);

    public static string GitWithEnvironment(
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment,
        params string[] arguments
    )
    {
        var result = Run(workingDirectory, "git", arguments, environment);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"git {string.Join(' ', arguments)} failed with exit code {result.ExitCode}: "
                    + result.Stderr.Trim()
            );
        }

        return result.Stdout;
    }
}
