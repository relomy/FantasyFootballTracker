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
    public void ChangedFileWithoutMeasuredSymbols_IsNamed()
    {
        var changed = new[] { "Api/Measured.cs", "Api/Interface.cs" };
        var measured = new[] { "Api/Measured.cs::Ns.Measured.Run" };

        var unmeasured = MeasurementCheck.UnmeasuredFiles(changed, measured);

        Assert.Equal(["Api/Interface.cs"], unmeasured);
    }
}
