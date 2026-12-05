namespace ComplexityRatchet.Tests;

public class ProcessRunnerTests
{
    [Fact]
    public void ArgumentsReachTheChildVerbatim()
    {
        // Single-string arguments needed hand quoting, which spaces and quotes broke.
        var result = ProcessRunner.Run(".", "printf", ["%s|", "a b", "quo\"te", "it's", ""]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("a b|quo\"te|it's||", result.Stdout);
    }

    [Fact]
    public void NonZeroExit_IsReturnedNotThrown()
    {
        var result = ProcessRunner.Run(".", "git", ["--no-such-option"]);

        Assert.NotEqual(0, result.ExitCode);
    }

    [Fact]
    public void FailedGitCommand_Throws()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            ProcessRunner.Git(".", "rev-parse", "--verify", "no-such-ref-for-ratchet-test")
        );

        Assert.Contains("no-such-ref-for-ratchet-test", error.Message, StringComparison.Ordinal);
    }
}
