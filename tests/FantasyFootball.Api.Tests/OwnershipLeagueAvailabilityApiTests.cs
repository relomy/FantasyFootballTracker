using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace FantasyFootball.Api.Tests;

// The detail endpoint's leagueAvailability as the real app serializes it (camelCase string enums).
// The fake Sleeper provider rosters p1 on team r1 in every league; p2 is on no team.
public sealed class OwnershipLeagueAvailabilityApiTests
{
    private static async Task<Dictionary<string, JsonElement>> EntriesByLeagueAsync(string playerId)
    {
        await using var baseFactory = new ApiTestFactory();
        baseFactory.SleeperProvider.UnmappedRemainders["L-incomplete"] = 2;
        baseFactory.SleeperProvider.FailingLeagues.Add("L-down");
        await using var factory = baseFactory.WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration(
                (_, cfg) =>
                    cfg.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["Leagues:sleeper:0"] = "L-complete",
                            ["Leagues:sleeper:1"] = "L-incomplete",
                            ["Leagues:sleeper:2"] = "L-down",
                        }
                    )
            )
        );
        var client = factory.CreateClient();

        var body = await client.GetFromJsonAsync<JsonElement>($"/api/players/{playerId}/ownership");

        return body.GetProperty("ownerships")
            .EnumerateArray()
            .ToDictionary(e => e.GetProperty("leagueId").GetString()!, e => e.Clone());
    }

    [Fact]
    public async Task Owned_entry_sends_state_owned_with_no_reason_and_names_the_team()
    {
        var entries = await EntriesByLeagueAsync("p1");

        var complete = entries["L-complete"];
        Assert.Equal(
            """{"state":"owned"}""",
            complete.GetProperty("leagueAvailability").GetRawText()
        );
        Assert.Equal("r1", complete.GetProperty("teamId").GetString());
        Assert.False(complete.TryGetProperty("dataIncomplete", out _));
    }

    [Fact]
    public async Task Teamless_entries_send_free_agent_or_unknown_with_its_reason()
    {
        var entries = await EntriesByLeagueAsync("p2");

        Assert.Equal(
            """{"state":"freeAgent"}""",
            entries["L-complete"].GetProperty("leagueAvailability").GetRawText()
        );
        Assert.Equal(
            """{"state":"unknown","reason":"incompleteRoster"}""",
            entries["L-incomplete"].GetProperty("leagueAvailability").GetRawText()
        );
        Assert.Equal(
            """{"state":"unknown","reason":"unavailableLeague"}""",
            entries["L-down"].GetProperty("leagueAvailability").GetRawText()
        );
        Assert.All(
            entries.Values,
            e =>
            {
                Assert.Equal(JsonValueKind.Null, e.GetProperty("teamId").ValueKind);
                Assert.False(e.TryGetProperty("dataIncomplete", out _));
            }
        );
    }
}
