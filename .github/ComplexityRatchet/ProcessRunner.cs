using System.Diagnostics;

namespace ComplexityRatchet;

/// <summary>Runs a child process to completion and returns its standard output.</summary>
public static class ProcessRunner
{
    public static string Run(
        string workingDirectory,
        string fileName,
        string arguments,
        bool allowNonZeroExit = false,
        IReadOnlyDictionary<string, string>? environment = null
    )
    {
        var psi = new ProcessStartInfo(fileName, arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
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

        if (process.ExitCode != 0 && !allowNonZeroExit)
        {
            throw new InvalidOperationException(
                $"{fileName} {arguments} failed with exit code {process.ExitCode}:\n{stdout}\n{stderr}"
            );
        }

        return stdout;
    }
}
