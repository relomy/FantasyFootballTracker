using FantasyFootball.Infrastructure.Providers.Sleeper;

namespace FantasyFootball.Infrastructure.Tests;

// GetRostersAsync: a roster with no resolvable owner stays in the view as Unassigned.
public partial class SleeperProviderTests
{
    [Theory]
    [InlineData("null")]
    [InlineData("\"gone-user\"")]
    public async Task GetRostersAsync_Keeps_An_Ownerless_Roster_As_Unassigned_With_Its_Players(
        string ownerIdJson
    )
    {
        var (sut, _, http) = BuildProviderWithStub(
            new Dictionary<string, string>
            {
                ["v1/league/demo-league/users"] = """
                [ { "user_id":"u1", "display_name":"Alice" } ]
                """,
                ["v1/league/demo-league/rosters"] = $$"""
                [
                  { "roster_id":1, "owner_id":"u1", "players": ["p-101"] },
                  { "roster_id":2, "owner_id":{{ownerIdJson}}, "co_owners":["u1"], "players": ["p-201"] }
                ]
                """,
            }
        );
        using var ownedHttp = http;

        var roster = await sut.GetRostersAsync("demo-league");

        Assert.Equal(2, roster.Teams.Count);
        var team = roster.Teams[1];
        Assert.Equal("Unassigned", team.Team.Owner);
        Assert.Equal(TeamIds.FallbackName(2), team.Team.Name);
        Assert.Empty(team.Team.OwnerIdentityTokens);
        Assert.Equal("Bijan Robinson", Assert.Single(team.Players).FullName);
    }
}
