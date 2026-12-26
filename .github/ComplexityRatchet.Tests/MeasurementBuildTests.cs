namespace ComplexityRatchet.Tests;

public class MeasurementBuildTests
{
    [Fact]
    public void Parallel_IsTheUnchangedArgumentList()
    {
        Assert.Equal(
            [
                "build",
                "App.sln",
                "--configuration",
                "Release",
                "-p:TreatWarningsAsErrors=false",
                "-p:NuGetAudit=false",
            ],
            MeasurementBuild.Arguments("App.sln")
        );
    }
}
