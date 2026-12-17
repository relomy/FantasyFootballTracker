namespace ComplexityRatchet.Tests;

public class MeasurementBuildTests
{
    [Fact]
    public void SingleNode_AppendsTheSingleNodeFlags()
    {
        var arguments = MeasurementBuild.Arguments("App.sln", singleNode: true);

        Assert.Equal(
            ["-m:1", "-nodeReuse:false", "-p:UseSharedCompilation=false"],
            arguments.TakeLast(3)
        );
        Assert.Equal(
            ["build", "App.sln", "--configuration", "Release", "-p:TreatWarningsAsErrors=false"],
            arguments.Take(5)
        );
    }

    [Fact]
    public void Parallel_IsTheUnchangedArgumentList()
    {
        Assert.Equal(
            ["build", "App.sln", "--configuration", "Release", "-p:TreatWarningsAsErrors=false"],
            MeasurementBuild.Arguments("App.sln", singleNode: false)
        );
    }
}
