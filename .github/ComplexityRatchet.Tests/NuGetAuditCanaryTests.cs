namespace ComplexityRatchet.Tests;

/// <summary>
/// Canary for the NuGet audit policy (NuGetAudit.props): a high or critical advisory, or audit data
/// that cannot be read, must fail the restore that scripts/verify-backend.sh runs.
/// </summary>
public class NuGetAuditCanaryTests
{
    [Theory]
    [InlineData(Severity.High, false, "error NU1903")]
    [InlineData(Severity.High, true, "error NU1903")]
    [InlineData(Severity.Critical, false, "error NU1904")]
    [InlineData(Severity.Critical, true, "error NU1904")]
    public void AHighOrCriticalAdvisory_FailsTheRestore(
        Severity severity,
        bool transitive,
        string expected
    )
    {
        using var fixture = new AuditFixture();
        var project = WriteProjectWithAdvisory(fixture, severity, transitive);

        var (exitCode, output) = fixture.Restore();

        Assert.True(exitCode != 0, $"{project}: {output}");
        Assert.Contains(expected, output, StringComparison.Ordinal);
        Assert.Contains("'Canary.Vulnerable'", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(Severity.Low, "warning NU1901")]
    [InlineData(Severity.Moderate, "warning NU1902")]
    public void ALowOrModerateAdvisory_WarnsAndPasses(Severity severity, string expected)
    {
        using var fixture = new AuditFixture();
        WriteProjectWithAdvisory(fixture, severity, transitive: true);

        var (exitCode, output) = fixture.Restore();

        Assert.True(exitCode == 0, output);
        Assert.Contains(expected, output, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnreachableAuditSource_FailsTheRestore()
    {
        using var fixture = new AuditFixture();
        WriteProjectWithAdvisory(fixture, Severity.High, transitive: false);
        fixture.TakeAuditSourceOffline();

        var (exitCode, output) = fixture.Restore();

        Assert.True(exitCode != 0, output);
        Assert.Contains("error NU1900", output, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAuditSourceWithoutVulnerabilityData_FailsTheRestore()
    {
        using var fixture = new AuditFixture();
        fixture.AddPackage("Canary.Vulnerable");
        fixture.PublishSourceWithoutAuditData();
        fixture.WriteProject("Canary.Vulnerable");

        var (exitCode, output) = fixture.Restore();

        Assert.True(exitCode != 0, output);
        Assert.Contains("error NU1905", output, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAdvisoryPublishedAfterARestore_FailsTheNextForcedRestore()
    {
        using var fixture = new AuditFixture();
        fixture.AddPackage("Canary.Vulnerable");
        fixture.PublishAdvisories();
        fixture.WriteProject("Canary.Vulnerable");
        var clean = fixture.Restore();
        Assert.True(clean.ExitCode == 0, clean.Output);

        fixture.PublishAdvisories(("Canary.Vulnerable", Severity.High));
        var (exitCode, output) = fixture.Restore();

        Assert.True(exitCode != 0, output);
        Assert.Contains("error NU1903", output, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRatchetMeasurementBuild_IgnoresAdvisories()
    {
        // The ratchet builds the base commit too: auditing it would block the PR that fixes the
        // vulnerable package.
        using var fixture = new AuditFixture();
        var project = WriteProjectWithAdvisory(fixture, Severity.Critical, transitive: false);

        var (exitCode, output) = fixture.Dotnet([.. MeasurementBuild.Arguments(project)]);

        Assert.True(exitCode == 0, output);
    }

    private static string WriteProjectWithAdvisory(
        AuditFixture fixture,
        Severity severity,
        bool transitive
    )
    {
        fixture.AddPackage("Canary.Vulnerable");
        fixture.AddPackage("Canary.Parent", dependsOn: "Canary.Vulnerable");
        fixture.PublishAdvisories(("Canary.Vulnerable", severity));
        return fixture.WriteProject(transitive ? "Canary.Parent" : "Canary.Vulnerable");
    }
}
