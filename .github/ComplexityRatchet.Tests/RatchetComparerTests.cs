namespace ComplexityRatchet.Tests;

public class RatchetComparerTests
{
    [Fact]
    public void NewBlockAboveGradeB_Fails()
    {
        var baseline = new Dictionary<string, int>();
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Messy"] = 15 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        var violation = Assert.Single(violations);
        Assert.Equal("Foo.cs::Ns.Foo.Messy", violation.QualifiedName);
        Assert.Null(violation.BaseComplexity);
        Assert.Equal(15, violation.HeadComplexity);
    }

    [Fact]
    public void NewBlockAtOrBelowGradeB_Passes()
    {
        var baseline = new Dictionary<string, int>();
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Simple"] = 10 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Empty(violations);
    }

    [Fact]
    public void ExistingBlockComplexityIncreases_Fails()
    {
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Bar"] = 11 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Bar"] = 15 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        var violation = Assert.Single(violations);
        Assert.Equal("Foo.cs::Ns.Foo.Bar", violation.QualifiedName);
        Assert.Equal(11, violation.BaseComplexity);
        Assert.Equal(15, violation.HeadComplexity);
    }

    [Fact]
    public void ExistingBlockSameGradeButHigherComplexity_Fails()
    {
        // C11 -> C15: same letter grade, still a numeric regression.
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Bar"] = 11 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Bar"] = 15 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Single(violations);
    }

    [Fact]
    public void ExistingBlockImproves_Passes()
    {
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Bar"] = 30 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Bar"] = 12 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Empty(violations);
    }

    [Fact]
    public void UnchangedBlock_Passes()
    {
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Bar"] = 12 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Bar"] = 12 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Empty(violations);
    }

    [Fact]
    public void UnrelatedLineChangesLeavingComplexityUnchanged_Passes()
    {
        // Simulates a file where unrelated code moved (e.g. a comment added above), but the
        // measured block's own complexity is identical — the qualified-name key, not the line
        // number, is what matching relies on, so this must pass.
        var baseline = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Bar"] = 8,
            ["Foo.cs::Ns.Foo.Baz"] = 3,
        };
        var head = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Bar"] = 8,
            ["Foo.cs::Ns.Foo.Baz"] = 3,
        };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Empty(violations);
    }

    [Fact]
    public void MultipleBlocksInSameFile_EachEvaluatedIndependently()
    {
        var baseline = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Improved"] = 20,
            ["Foo.cs::Ns.Foo.Regressed"] = 5,
        };
        var head = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Improved"] = 5,
            ["Foo.cs::Ns.Foo.Regressed"] = 12,
            ["Foo.cs::Ns.Foo.New"] = 20,
        };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Equal(2, violations.Count);
        Assert.Contains(violations, v => v.QualifiedName == "Foo.cs::Ns.Foo.Regressed");
        Assert.Contains(violations, v => v.QualifiedName == "Foo.cs::Ns.Foo.New");
    }
}
