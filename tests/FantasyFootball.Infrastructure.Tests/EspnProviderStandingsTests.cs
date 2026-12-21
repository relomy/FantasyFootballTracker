using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Infrastructure.Tests;

// GetRostersAsync carries each team's overall record and points for.
public sealed partial class EspnProviderTests
{
    [Fact]
    public async Task GetRosters_Carries_Standings_On_The_Right_Team()
    {
        var client = new FakeEspnClient(
            rosters: new[]
            {
                new EspnTeamRoster
                {
                    TeamId = "t1",
                    TeamName = "Alpha",
                    Wins = 7,
                    Losses = 3,
                    Ties = 1,
                    PointsFor = 1141.5m,
                },
                new EspnTeamRoster { TeamId = "t2", TeamName = "Beta" },
            }
        );

        var roster = await CreateProvider(client: client)
            .GetRostersAsync("L-1", CancellationToken.None);

        var a = roster.Teams[0].Team;
        var b = roster.Teams[1].Team;
        Assert.Equal((7, 3, 1, 1141.5m), (a.Wins, a.Losses, a.Ties, a.PointsFor));
        Assert.Equal((null, null, null, null), (b.Wins, b.Losses, b.Ties, b.PointsFor));
    }
}
