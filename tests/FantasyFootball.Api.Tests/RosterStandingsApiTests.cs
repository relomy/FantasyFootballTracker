using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Infrastructure.Providers.Espn;

namespace FantasyFootball.Api.Tests;

// A team's overall record and points for reach the wire as camelCase numbers, null when unreported.
public sealed class RosterStandingsApiTests
{
    [Fact]
    public async Task Roster_carries_standings_as_numbers_and_null_when_unreported()
    {
        await using var factory = new ApiTestFactory
        {
            EspnEnabled = true,
            EspnRosters =
            [
                new EspnTeamRoster
                {
                    TeamId = "1",
                    TeamName = "Team 1",
                    Wins = 7,
                    Losses = 3,
                    Ties = 0,
                    PointsFor = 1141.5m,
                },
                new EspnTeamRoster { TeamId = "2", TeamName = "Team 2" },
            ],
        };

        var roster = await factory
            .CreateClient()
            .GetFromJsonAsync<JsonElement>("/api/leagues/espn/123/roster");

        var teams = roster.GetProperty("teams");
        var reported = teams[0].GetProperty("team");
        Assert.Equal(7, reported.GetProperty("wins").GetInt32());
        Assert.Equal(3, reported.GetProperty("losses").GetInt32());
        Assert.Equal(0, reported.GetProperty("ties").GetInt32());
        Assert.Equal(1141.5m, reported.GetProperty("pointsFor").GetDecimal());
        var missing = teams[1].GetProperty("team");
        Assert.Equal(JsonValueKind.Null, missing.GetProperty("wins").ValueKind);
        Assert.Equal(JsonValueKind.Null, missing.GetProperty("pointsFor").ValueKind);
    }
}
