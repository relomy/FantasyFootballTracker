namespace ComplexityRatchet;

/// <summary>The command line of the ratchet's own measurement build.</summary>
public static class MeasurementBuild
{
    public static IReadOnlyList<string> Arguments(string solutionFile)
    {
        // The measurement build lowers S1541 to 1, so it warns on nearly every method. Warnings are
        // errors repo-wide, which would fail that build; the global property wins over the repo's.
        return
        [
            "build",
            solutionFile,
            "--configuration",
            "Release",
            "-p:TreatWarningsAsErrors=false",
        ];
    }
}
