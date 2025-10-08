using FantasyFootball.Infrastructure.Providers.Sleeper;
using System.Threading.Tasks;
using Xunit;

namespace FantasyFootball.Infrastructure.Tests;

public class SleeperProviderTests
{
    [Fact]
    public async Task GetLeagueAsync_Returns_Deterministic_League()
    {
        var sut = new SleeperProvider();

        var a = await sut.GetLeagueAsync("demo-league");
        var b = await sut.GetLeagueAsync("demo-league");

        Assert.NotNull(a);
        Assert.NotNull(b);
        Assert.Equal(a!.LeagueId, b!.LeagueId);
        Assert.Equal(a.Name, b.Name);         // deterministic name suffix
        Assert.Equal("sleeper", a.Platform);
        Assert.Equal("nfl", a.Sport);
    }

    [Fact]
    public async Task GetRostersAsync_Returns_Two_Teams_With_Players()
    {
        var sut = new SleeperProvider();

        var roster = await sut.GetRostersAsync("demo-league");

        Assert.Equal("demo-league", roster.LeagueId);
        Assert.NotNull(roster.Teams);
        Assert.Equal(2, roster.Teams.Count);
        Assert.True(roster.Teams[0].Players.Count > 0);
        Assert.True(roster.Teams[1].Players.Count > 0);
    }

    [Fact]
    public async Task GetWaiversAsync_Returns_Pool_With_Available_And_Claimed()
    {
        var sut = new SleeperProvider();

        var waivers = await sut.GetWaiversAsync("demo-league");

        Assert.NotNull(waivers);
        Assert.Contains(waivers, w => w.Status == "available");
        Assert.Contains(waivers, w => w.Status == "claimed");
    }
}