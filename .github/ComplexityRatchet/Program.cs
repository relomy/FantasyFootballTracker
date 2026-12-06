using ComplexityRatchet;

// Every git or build failure, including the working-tree snapshot, surfaces as ::error::.
try
{
    return Run(args);
}
catch (InvalidOperationException ex)
{
    Console.WriteLine($"::error::complexity ratchet could not measure: {ex.Message}");
    return 1;
}

static int Run(string[] args)
{
    // Source roots the whole-codebase floor gate covers (Phase 1). The ratchet only looks at
    // changes within these — test code and CI tooling itself are out of scope.
    string[] sourceRoots =
    [
        "FantasyFootball.Api/",
        "FantasyFootball.Application/",
        "FantasyFootball.Infrastructure/",
    ];

    string? baseRef = null;
    string? headRef = null;
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (args[i] == "--base")
            baseRef = args[i + 1];
        else if (args[i] == "--head")
            headRef = args[i + 1];
    }

    var repoRoot = ProcessRunner.Git(".", "rev-parse", "--show-toplevel").Trim();

    // Without --head, measure the working tree (uncommitted and untracked files included).
    headRef ??= WorkingTreeSnapshot.Create(repoRoot);
    baseRef ??= ProcessRunner.Git(repoRoot, "merge-base", "origin/main", "HEAD").Trim();

    Console.WriteLine($"Complexity ratchet: base={baseRef} head={headRef}");

    var changedFiles = ChangedFiles.Between(repoRoot, baseRef, headRef, sourceRoots);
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

    var (baseComplexities, _) = Measure(repoRoot, baseRef, changedFiles, "base");
    var (headComplexities, declaredAtHead) = Measure(repoRoot, headRef, changedFiles, "head");
    var violations = RatchetComparer.Evaluate(baseComplexities, headComplexities, declaredAtHead);

    if (violations.Count == 0)
    {
        Console.WriteLine(
            "Complexity ratchet passed: no new or regressed blocks in changed files."
        );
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
}

// Measured complexity of each S1541-reported symbol in the changed files, plus every symbol
// declared in them (complexity 1 included). Keys are "relative/path.cs::Qualified.Name".
static (Dictionary<string, int> Complexities, HashSet<string> Declared) Measure(
    string repoRoot,
    string revision,
    IReadOnlySet<string> changedFiles,
    string label
)
{
    using var worktree = ScratchWorktree.Add(repoRoot, revision, label);

    // Lower the floor gate's threshold so every method's real complexity is reported,
    // not just violations of the (much higher) whole-codebase floor.
    var sonarLintPath = Path.Combine(worktree.Root, "SonarLint.xml");
    if (File.Exists(sonarLintPath))
    {
        var xml = File.ReadAllText(sonarLintPath);
        xml = xml.Replace("<Value>20</Value>", "<Value>1</Value>", StringComparison.Ordinal);
        File.WriteAllText(sonarLintPath, xml);
    }

    var solutionFile = Directory
        .GetFiles(worktree.Root, "*.sln", SearchOption.TopDirectoryOnly)
        .FirstOrDefault();
    if (solutionFile is null)
    {
        Console.WriteLine($"[{label}] No .sln found at {revision}; treating as empty.");
        return ([], []);
    }

    var build = ProcessRunner.Run(
        worktree.Root,
        "dotnet",
        // The measurement build lowers S1541 to 1, so it warns on nearly every method. Warnings are
        // errors repo-wide, which would fail that build; the global property wins over the repo's.
        ["build", solutionFile, "--configuration", "Release", "-p:TreatWarningsAsErrors=false"]
    );
    MeasurementCheck.EnsureBuildSucceeded(build.ExitCode, build.Stdout, label);
    var allWarnings = SonarWarningParser.Parse(build.Stdout.Split('\n')).ToList();
    MeasurementCheck.EnsureAnalyzerRan(allWarnings.Count, label);

    var complexities = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var warning in allWarnings)
    {
        var absolutePath = Path.IsPathRooted(warning.FilePath)
            ? warning.FilePath
            : Path.Combine(worktree.Root, warning.FilePath);
        var relativePath = MakeRelative(worktree.Root, absolutePath);
        if (!changedFiles.Contains(relativePath) || !File.Exists(absolutePath))
        {
            continue;
        }

        var qualifiedName = QualifiedNameResolver.Resolve(
            File.ReadAllText(absolutePath),
            Path.GetFileName(absolutePath),
            warning.Line,
            warning.Column
        );

        // Prefix with the relative file path so identically-named members in different
        // files (e.g. two "IsSuffix" local functions) never collide.
        complexities[$"{relativePath}::{qualifiedName}"] = warning.Complexity;
    }

    Console.WriteLine($"[{label}] {complexities.Count} symbol(s) measured in changed files.");
    foreach (var file in MeasurementCheck.UnmeasuredFiles(changedFiles, complexities.Keys))
    {
        Console.WriteLine($"[{label}] no symbol above complexity 1 measured in {file}");
    }

    return (complexities, DeclaredSymbols(worktree.Root, changedFiles));
}

static HashSet<string> DeclaredSymbols(string root, IReadOnlySet<string> changedFiles)
{
    var declared = new HashSet<string>(StringComparer.Ordinal);
    foreach (var file in changedFiles)
    {
        var path = Path.Combine(root, file);
        if (!File.Exists(path))
        {
            continue;
        }

        var names = QualifiedNameResolver.DeclaredNames(
            File.ReadAllText(path),
            Path.GetFileName(path)
        );
        declared.UnionWith(names.Select(name => $"{file}::{name}"));
    }

    return declared;
}

static string MakeRelative(string root, string path)
{
    var full = Path.GetFullPath(path);
    var rootFull = Path.GetFullPath(root);
    return Path.GetRelativePath(rootFull, full).Replace('\\', '/');
}
