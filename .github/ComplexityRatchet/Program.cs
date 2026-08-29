using System.Diagnostics;
using ComplexityRatchet;

// Source roots the whole-codebase floor gate covers (Phase 1). The ratchet only looks at
// changes within these — test code and CI tooling itself are out of scope.
var sourceRoots = new[]
{
    "FantasyFootball.Api/",
    "FantasyFootball.Application/",
    "FantasyFootball.Infrastructure/",
};

string? baseRef = null;
string? headRef = null;
for (var i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--base")
        baseRef = args[i + 1];
    else if (args[i] == "--head")
        headRef = args[i + 1];
}

var repoRoot = RunGit(".", "rev-parse --show-toplevel").Trim();
headRef ??= RunGit(repoRoot, "rev-parse HEAD").Trim();
baseRef ??= RunGit(repoRoot, "merge-base origin/main HEAD").Trim();

Console.WriteLine($"Complexity ratchet: base={baseRef} head={headRef}");

var changedFiles = RunGit(repoRoot, $"diff --name-only {baseRef} {headRef} -- \"*.cs\"")
    .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Where(f => sourceRoots.Any(root => f.StartsWith(root, StringComparison.Ordinal)))
    .ToHashSet(StringComparer.Ordinal);

if (changedFiles.Count == 0)
{
    Console.WriteLine("No changed C# files under the tracked source roots. Ratchet passes.");
    return 0;
}

Console.WriteLine($"Changed files ({changedFiles.Count}):");
foreach (var f in changedFiles)
{
    Console.WriteLine($"  {f}");
}

var baseComplexities = BuildComplexityMap(repoRoot, baseRef, changedFiles, "base");
var headComplexities = BuildComplexityMap(repoRoot, headRef, changedFiles, "head");

var violations = RatchetComparer.Evaluate(baseComplexities, headComplexities);

if (violations.Count == 0)
{
    Console.WriteLine("Complexity ratchet passed: no new or regressed blocks in changed files.");
    return 0;
}

Console.WriteLine();
Console.WriteLine($"Complexity ratchet FAILED ({violations.Count} violation(s)):");
foreach (var v in violations)
{
    Console.WriteLine($"  {v.QualifiedName}: {v.Reason}");
}

Console.WriteLine("::error::complexity ratchet found new-or-regressed blocks; see log above");
return 1;

static Dictionary<string, int> BuildComplexityMap(
    string repoRoot,
    string revision,
    HashSet<string> changedFiles,
    string label
)
{
    var worktreePath = Path.Combine(
        Path.GetTempPath(),
        $"complexity-ratchet-{label}-{Guid.NewGuid():N}"
    );

    try
    {
        RunGit(repoRoot, $"worktree add --detach \"{worktreePath}\" {revision}");

        // Lower the floor gate's threshold so every method's real complexity is reported,
        // not just violations of the (much higher) whole-codebase floor.
        var sonarLintPath = Path.Combine(worktreePath, "SonarLint.xml");
        if (File.Exists(sonarLintPath))
        {
            var xml = File.ReadAllText(sonarLintPath);
            xml = xml.Replace("<Value>20</Value>", "<Value>1</Value>", StringComparison.Ordinal);
            File.WriteAllText(sonarLintPath, xml);
        }

        var solutionFile = Directory
            .GetFiles(worktreePath, "*.sln", SearchOption.TopDirectoryOnly)
            .FirstOrDefault();
        if (solutionFile is null)
        {
            Console.WriteLine($"[{label}] No .sln found at {revision}; treating as empty.");
            return new Dictionary<string, int>();
        }

        var buildOutput = RunDotnet(
            worktreePath,
            $"build \"{solutionFile}\" --configuration Release"
        );
        var warnings = SonarWarningParser
            .Parse(buildOutput.Split('\n'))
            .Where(w => changedFiles.Contains(MakeRelative(worktreePath, w.FilePath)))
            .ToList();

        var complexities = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var warning in warnings)
        {
            var absolutePath = Path.IsPathRooted(warning.FilePath)
                ? warning.FilePath
                : Path.Combine(worktreePath, warning.FilePath);

            if (!File.Exists(absolutePath))
            {
                continue;
            }

            var source = File.ReadAllText(absolutePath);
            var qualifiedName = QualifiedNameResolver.Resolve(
                source,
                Path.GetFileName(absolutePath),
                warning.Line,
                warning.Column
            );

            // Prefix with the relative file path so identically-named members in different
            // files (e.g. two "IsSuffix" local functions) never collide.
            var key = $"{MakeRelative(worktreePath, absolutePath)}::{qualifiedName}";
            complexities[key] = warning.Complexity;
        }

        Console.WriteLine($"[{label}] {complexities.Count} symbol(s) measured in changed files.");
        return complexities;
    }
    finally
    {
        try
        {
            RunGit(repoRoot, $"worktree remove --force \"{worktreePath}\"");
        }
        catch
        {
            // best-effort cleanup
        }
    }
}

static string MakeRelative(string root, string path)
{
    var full = Path.GetFullPath(path);
    var rootFull = Path.GetFullPath(root);
    return Path.GetRelativePath(rootFull, full).Replace('\\', '/');
}

static string RunGit(string workingDirectory, string arguments) =>
    RunProcess(workingDirectory, "git", arguments);

static string RunDotnet(string workingDirectory, string arguments) =>
    RunProcess(workingDirectory, "dotnet", arguments, allowNonZeroExit: true);

static string RunProcess(
    string workingDirectory,
    string fileName,
    string arguments,
    bool allowNonZeroExit = false
)
{
    var psi = new ProcessStartInfo(fileName, arguments)
    {
        WorkingDirectory = workingDirectory,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
    };

    using var process =
        Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {fileName}");
    var stdout = process.StandardOutput.ReadToEnd();
    var stderr = process.StandardError.ReadToEnd();
    process.WaitForExit();

    if (process.ExitCode != 0 && !allowNonZeroExit)
    {
        throw new InvalidOperationException(
            $"{fileName} {arguments} failed with exit code {process.ExitCode}:\n{stdout}\n{stderr}"
        );
    }

    return stdout;
}
