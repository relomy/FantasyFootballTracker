using System.Threading;
using System.Threading.Tasks;
using FantasyFootball.Infrastructure.Providers.Espn;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public sealed class EspnProviderTests
{
    [Fact]
    public async Task GetLeague_ReturnsStubMetadata()
    {
        var p = new EspnProvider(NullLogger<EspnProvider>.Instance);
        var league = await p.GetLeagueAsync("12345", CancellationToken.None);
        Assert.NotNull(league);
        Assert.Equal("espn", league!.Platform);
        Assert.Equal("12345", league!.LeagueId);
        Assert.Contains("stub", league.Name);
    }

    [Fact]
    public async Task GetRosters_ReturnsEmpty()
    {
        var p = new EspnProvider(NullLogger<EspnProvider>.Instance);
        var rosters = await p.GetRostersAsync("12345", CancellationToken.None);
        Assert.Empty(rosters!.Teams);
    }

    [Fact]
    public async Task GetWaivers_ReturnsEmpty()
    {
        var p = new EspnProvider(NullLogger<EspnProvider>.Instance);
        var waivers = await p.GetWaiversAsync("12345", CancellationToken.None);
        Assert.Empty(waivers);
    }
}
