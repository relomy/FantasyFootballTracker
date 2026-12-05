using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FantasyFootball.Api.Tests;

// Roster teams carry owned-by-me from the server (docs/adr/0005), decided by the same matcher as
// the ownership endpoint. The fake Sleeper team r1 carries the tokens {1000000000000000001, u-alice}.
public sealed class RosterOwnedByMeApiTests
{
    private static async Task<JsonElement> RosterTeamAsync(string? sleeperIdentity)
    {
        await using var baseFactory = new ApiTestFactory();
        await using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        new Dictionary<string, string?> { ["MyTeams:sleeper"] = sleeperIdentity }
                    )
            )
        );
        var client = factory.CreateClient();

        var roster = await client.GetFromJsonAsync<JsonElement>("/api/leagues/sleeper/123/roster");

        return roster.GetProperty("teams")[0].GetProperty("team");
    }

    [Fact]
    public async Task Roster_team_is_owned_by_me_when_identity_matches_a_token()
    {
        var team = await RosterTeamAsync(sleeperIdentity: "1000000000000000001");

        Assert.Equal("r1", team.GetProperty("teamId").GetString());
        Assert.True(team.GetProperty("ownedByMe").GetBoolean());
    }

    [Fact]
    public async Task Roster_team_is_neutral_when_no_identity_is_configured()
    {
        var team = await RosterTeamAsync(sleeperIdentity: "");

        // Sent as a plain false, never omitted (docs/adr/0005 decision 5).
        Assert.False(team.GetProperty("ownedByMe").GetBoolean());
    }
}
