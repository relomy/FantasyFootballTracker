namespace ComplexityRatchet;

/// <summary>The command line of the ratchet's own measurement build.</summary>
public static class MeasurementBuild
{
    /// <summary>
    /// Stopgap until software_factory #1033 is fixed: in the factory's model sandbox parallel
    /// MSBuild nodes hang, so with <paramref name="singleNode"/> the single-node flags that
    /// scripts/verify-backend.sh uses are appended. Once #1033 is fixed, remove this method and
    /// the VERIFY_SINGLE_NODE variable.
    /// </summary>
    public static IReadOnlyList<string> Arguments(string solutionFile, bool singleNode)
    {
        // The measurement build lowers S1541 to 1, so it warns on nearly every method. Warnings are
        // errors repo-wide, which would fail that build; the global property wins over the repo's.
        List<string> arguments =
        [
            "build",
            solutionFile,
            "--configuration",
            "Release",
            "-p:TreatWarningsAsErrors=false",
        ];
        if (singleNode)
        {
            arguments.AddRange(["-m:1", "-nodeReuse:false", "-p:UseSharedCompilation=false"]);
        }

        return arguments;
    }
}
