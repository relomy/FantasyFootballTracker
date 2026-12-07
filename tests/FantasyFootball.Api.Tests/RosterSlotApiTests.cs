using System.Net.Http.Json;
using System.Text.Json;
using FantasyFootball.Application.Dtos;

namespace FantasyFootball.Api.Tests;

// The roster slot (GLOSSARY.md "Roster slot") reaches the wire as a camelCase string.
public sealed class RosterSlotApiTests
{
    [Fact]
    public async Task Roster_carries_each_players_slot_as_a_camelCase_string()
    {
        await using var factory = new ApiTestFactory();
        factory.SleeperProvider.RosterPlayers.Clear();
        factory.SleeperProvider.RosterPlayers.AddRange([
            new PlayerDto("p1", "Player One", "RB", "SF") { Slot = RosterSlot.Starter },
            new PlayerDto("p2", "Player Two", "WR", "MIN") { Slot = RosterSlot.Bench },
            new PlayerDto("p3", "Player Three", "TE", "KC") { Slot = RosterSlot.Reserve },
            new PlayerDto("p4", "Player Four", "QB", "DAL"),
        ]);

        var roster = await factory
            .CreateClient()
            .GetFromJsonAsync<JsonElement>("/api/leagues/sleeper/123/roster");

        Assert.Equal(
            ["starter", "bench", "reserve", "unknown"],
            roster
                .GetProperty("teams")[0]
                .GetProperty("players")
                .EnumerateArray()
                .Select(p => p.GetProperty("slot").GetString())
        );
    }
}
