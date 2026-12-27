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

    [Fact]
    public void RenamedBlockWithHigherComplexity_Fails()
    {
        // PR #83: renaming a block let its complexity rise 4 -> 9 under the grade-B ceiling.
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.OldName"] = 4 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.NewName"] = 9 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        var violation = Assert.Single(violations);
        Assert.Equal("Foo.cs::Ns.Foo.NewName", violation.QualifiedName);
        Assert.Equal(4, violation.BaseComplexity);
        Assert.Equal(9, violation.HeadComplexity);
        Assert.Contains("Ns.Foo.OldName", violation.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void RenamedBlockWithoutHigherComplexity_Passes()
    {
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.OldName"] = 4 };
        var head = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.NewName"] = 4,
            ["Foo.cs::Ns.Foo.ExtractedHelper"] = 2,
        };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Empty(violations);
    }

    [Fact]
    public void RemovedBlockInAnotherFile_DoesNotLimitNewBlock()
    {
        var baseline = new Dictionary<string, int> { ["Bar.cs::Ns.Bar.Removed"] = 2 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Added"] = 9 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Empty(violations);
    }

    [Fact]
    public void ExtractedHelperWhileOriginalDropsToComplexityOne_Passes()
    {
        // The original drops to complexity 1, so S1541 no longer measures it, but it is still
        // declared at head: it did not disappear, and the helper is plain new code.
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Original"] = 3 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Helper"] = 6 };
        var declaredAtHead = new HashSet<string>
        {
            "Foo.cs::Ns.Foo.Original",
            "Foo.cs::Ns.Foo.Helper",
        };

        var violations = RatchetComparer.Evaluate(baseline, head, declaredAtHead);

        Assert.Empty(violations);
    }

    [Fact]
    public void RemovedBlockAndTwoNewBlocks_UsesNewCodeRule()
    {
        // Extract-method into two helpers: no one-to-one pairing, so neither is a rename.
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Original"] = 3 };
        var head = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.First"] = 6,
            ["Foo.cs::Ns.Foo.Second"] = 5,
        };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Empty(violations);
    }

    [Fact]
    public void RenameAlongsideUnrelatedRemoval_IsAmbiguousAndUsesNewCodeRule()
    {
        // Documented limitation: two blocks disappeared, so the rename 4 -> 9 cannot be told
        // apart from replacing the 12, and the new block is only held to <= 10.
        var baseline = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.OldName"] = 4,
            ["Foo.cs::Ns.Foo.Unrelated"] = 12,
        };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.NewName"] = 9 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        Assert.Empty(violations);
    }

    [Fact]
    public void RenamedBlockAboveGradeB_ReportsOneViolation()
    {
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.OldName"] = 4 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.NewName"] = 15 };

        var violations = RatchetComparer.Evaluate(baseline, head);

        var violation = Assert.Single(violations);
        Assert.Null(violation.BaseComplexity);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RaisedOverloadFailsAndNamesItWhicheverIsReportedLast(bool reverse)
    {
        const string a = "Foo.cs::Ns.Foo.Map(string)";
        const string b = "Foo.cs::Ns.Foo.Map(string,int)";
        var baseline = MeasurementCheck.Combine(Order([new(a, 6), new(b, 4)], reverse));
        var head = MeasurementCheck.Combine(Order([new(a, 6), new(b, 5)], reverse));

        var violation = Assert.Single(RatchetComparer.Evaluate(baseline, head));

        Assert.Equal(b, violation.QualifiedName);
        Assert.Equal("complexity increased from 4 to 5", violation.Reason);
    }

    [Fact]
    public void SameKeyWarningsCombineToTheHighestScoreInEitherOrder()
    {
        KeyValuePair<string, int>[] warnings = [new("F.cs::A.M()", 3), new("F.cs::A.M()", 7)];

        Assert.Equal(7, MeasurementCheck.Combine(warnings)["F.cs::A.M()"]);
        Assert.Equal(7, MeasurementCheck.Combine(warnings.Reverse())["F.cs::A.M()"]);
    }

    [Fact]
    public void ChangingParametersOfAGrownMethodStillFails()
    {
        // The signature change makes a new key, held to the score of the signature it replaced.
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Map(string)"] = 4 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Map(string,int)"] = 9 };

        var violation = Assert.Single(RatchetComparer.Evaluate(baseline, head));

        Assert.Equal("Foo.cs::Ns.Foo.Map(string,int)", violation.QualifiedName);
        Assert.Equal(4, violation.BaseComplexity);
    }

    [Fact]
    public void ChangingParametersOfAGrownMethodFailsEvenWithAnotherNewMemberInTheFile()
    {
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Map(string)"] = 4 };
        var head = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Map(string,int)"] = 10,
            ["Foo.cs::Ns.Foo.Extra()"] = 2,
        };

        var violation = Assert.Single(RatchetComparer.Evaluate(baseline, head));

        Assert.Equal("Foo.cs::Ns.Foo.Map(string,int)", violation.QualifiedName);
        Assert.Equal(4, violation.BaseComplexity);
        Assert.Contains("Map(string)", violation.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ChangingParametersOfTwoMethodsInOneFileChecksEachAgainstItsOwnBase()
    {
        var baseline = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Map(string)"] = 4,
            ["Foo.cs::Ns.Foo.Load(int)"] = 6,
        };
        var head = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Map(string,int)"] = 9,
            ["Foo.cs::Ns.Foo.Load(long)"] = 6,
        };

        var violation = Assert.Single(RatchetComparer.Evaluate(baseline, head));

        Assert.Equal("Foo.cs::Ns.Foo.Map(string,int)", violation.QualifiedName);
    }

    [Fact]
    public void ChangingParametersOfAComplexMethodWithoutGrowingItPasses()
    {
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Map(string)"] = 12 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Map(string,int)"] = 12 };

        Assert.Empty(RatchetComparer.Evaluate(baseline, head));
    }

    [Fact]
    public void ChangingTheParametersOfAMethodWithALocalFunctionComparesTheLocalFunctionToo()
    {
        var baseline = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Map(string).Local(int)"] = 3,
        };
        var head = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Map(string,int).Local(int)"] = 6,
        };

        var violation = Assert.Single(RatchetComparer.Evaluate(baseline, head));

        Assert.Equal("Foo.cs::Ns.Foo.Map(string,int).Local(int)", violation.QualifiedName);
    }

    [Fact]
    public void ChangingTheGenericArityOfAGrownMethodFails()
    {
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Map(int)"] = 4 };
        var head = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Map`1(int)"] = 8 };

        Assert.Single(RatchetComparer.Evaluate(baseline, head));
    }

    [Fact]
    public void AddingAnOverloadBesideAnExistingOneIsOnlyHeldToTheNewBlockLimit()
    {
        var baseline = new Dictionary<string, int> { ["Foo.cs::Ns.Foo.Map(string)"] = 4 };
        var head = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Map(string)"] = 4,
            ["Foo.cs::Ns.Foo.Map(string,int)"] = 9,
        };

        Assert.Empty(RatchetComparer.Evaluate(baseline, head));
    }

    [Fact]
    public void ASignatureChangeDoesNotHideAnUnrelatedRenameThatGrew()
    {
        var baseline = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Map(string)"] = 4,
            ["Foo.cs::Ns.Foo.Old()"] = 3,
        };
        var head = new Dictionary<string, int>
        {
            ["Foo.cs::Ns.Foo.Map(string,int)"] = 4,
            ["Foo.cs::Ns.Foo.New()"] = 6,
        };

        var violation = Assert.Single(RatchetComparer.Evaluate(baseline, head));

        Assert.Equal("Foo.cs::Ns.Foo.New()", violation.QualifiedName);
    }

    private static IEnumerable<KeyValuePair<string, int>> Order(
        KeyValuePair<string, int>[] items,
        bool reverse
    ) => reverse ? items.Reverse() : items;
}
