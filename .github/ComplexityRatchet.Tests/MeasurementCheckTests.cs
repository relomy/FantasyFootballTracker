namespace ComplexityRatchet.Tests;

public class MeasurementCheckTests
{
    [Fact]
    public void BuildWithNoComplexityWarnings_Fails()
    {
        // #111: with the analyzer silently off, both revisions measured 0 symbols and the
        // ratchet passed without checking anything.
        var error = Assert.Throws<InvalidOperationException>(() =>
            MeasurementCheck.EnsureAnalyzerRan(warningCount: 0, label: "head")
        );

        Assert.Contains("[head]", error.Message, StringComparison.Ordinal);
        Assert.Contains("S1541", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildWithComplexityWarnings_Passes()
    {
        MeasurementCheck.EnsureAnalyzerRan(warningCount: 1, label: "head");
    }

    [Fact]
    public void FailedBuild_FailsAndNamesTheErrors()
    {
        // A build with compile errors can still emit some S1541 warnings; measuring that
        // partial output would compare incomplete maps.
        const string output = """
            Foo.cs(3,9): warning S1541: The Cyclomatic Complexity of this method is 2 which is greater than 1 authorized.
            Foo.cs(7,5): error CS1002: ; expected
            """;

        var error = Assert.Throws<InvalidOperationException>(() =>
            MeasurementCheck.EnsureBuildSucceeded(exitCode: 1, output, label: "head")
        );

        Assert.Contains("[head]", error.Message, StringComparison.Ordinal);
        Assert.Contains("CS1002", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("S1541", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FailedBuildWithoutErrorLines_ShowsTheLastLinesOfOutput()
    {
        var output = string.Join('\n', Enumerable.Range(1, 60).Select(i => $"line {i}"));

        var error = Assert.Throws<InvalidOperationException>(() =>
            MeasurementCheck.EnsureBuildSucceeded(exitCode: 1, output, label: "base")
        );

        Assert.Contains("line 60", error.Message, StringComparison.Ordinal);
        Assert.Contains("line 21", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("line 20\n", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void FailedBuild_NamesAnErrorThatCameFromStandardError()
    {
        const string stdout = "Build started";
        const string stderr = "Bar.cs(1,1): error MSB4018: task failed";

        var error = Assert.Throws<InvalidOperationException>(() =>
            MeasurementCheck.EnsureBuildSucceeded(
                exitCode: 1,
                stdout + "\n" + stderr,
                label: "base"
            )
        );

        Assert.Contains("MSB4018", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SucceededBuild_Passes()
    {
        MeasurementCheck.EnsureBuildSucceeded(exitCode: 0, output: string.Empty, label: "head");
    }

    [Fact]
    public void ChangedFileWithoutMeasuredSymbols_IsNamed()
    {
        var changed = new[] { "Api/Measured.cs", "Api/Interface.cs" };
        var measured = new[] { "Api/Measured.cs::Ns.Measured.Run" };

        var unmeasured = MeasurementCheck.UnmeasuredFiles(changed, measured);

        Assert.Equal(["Api/Interface.cs"], unmeasured);
    }
}
