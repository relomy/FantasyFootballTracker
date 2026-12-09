using System.Text.Json;

namespace FantasyFootball.Api.Tests;

// How a ranked player is matched to a canonical player: Sportradar id, a team defense's team code,
// then the name, team and position; an Unmatched player stays in the ranking.
public sealed partial class WaiverRanksApiTests
{
    private const string UnmatchedLeague = """{"state":"unknown","reason":"unmatchedPlayer"}""";

    [Fact]
    public async Task An_unmatched_player_stays_ranked_with_every_league_Unknown()
    {
        await using var host = new Host(leagues: "L1,L2");

        var unmatched = Rbs(await host.ReadAsync())[1];

        Assert.False(unmatched.TryGetProperty("player", out _));
        Assert.Equal(
            """{"fullName":"Nobody Atall","position":"RB","nflTeam":"SF"}""",
            unmatched.GetProperty("unmatched").GetRawText()
        );
        Assert.Equal("RB2", unmatched.GetProperty("waiverRank").GetString());
        Assert.Equal(
            "Invented note about nobody.",
            unmatched.GetProperty("expertNote").GetString()
        );
        Assert.Equal(UnmatchedLeague, Availability(unmatched, "L1"));
        Assert.Equal(UnmatchedLeague, Availability(unmatched, "L2"));
        Assert.Equal("unknown", unmatched.GetProperty("ownershipHeadline").GetString());
    }

    private static string? PlayerId(JsonElement entry) =>
        entry.TryGetProperty("player", out var player)
            ? player.GetProperty("playerId").GetString()
            : null;

    [Fact]
    public async Task A_team_defense_matches_by_its_team_code_in_Sleepers_spelling()
    {
        await using var host = new Host();

        var defenses = Entries(await host.ReadAsync(), "DST");

        Assert.Equal(["JAX", "WAS", "HOU"], defenses.Select(PlayerId));
        Assert.Equal(["DST1", "DST2", "DST3"], Strings(defenses, "waiverRank"));
        Assert.Equal("""{"state":"freeAgent"}""", Availability(defenses[0], "L1"));
    }

    [Fact]
    public async Task A_defense_has_No_roster_slot_in_a_league_without_a_DEF_slot()
    {
        await using var host = new Host(leagues: "L1,L2");
        host.Stubs.SleeperProvider.LineupPositions["L1"] = new HashSet<string> { "QB", "RB" };
        host.Stubs.SleeperProvider.LineupPositions["L2"] = new HashSet<string> { "RB", "DEF" };

        var jax = Entries(await host.ReadAsync(), "DST")[0];

        Assert.Equal("""{"state":"noRosterSlot"}""", Availability(jax, "L1"));
        Assert.Equal("""{"state":"freeAgent"}""", Availability(jax, "L2"));
    }

    private const string NoSuchId = "00000000-0000-4000-8000-00000000ffff";

    // The RB entries when FantasyPros ranks exactly these.
    private static async Task<JsonElement[]> RankedAsync(params string[] players)
    {
        await using var host = new Host();
        host.Stubs.FantasyPros.Json = FantasyProsStub.List("RB", players);
        return Rbs(await host.ReadAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(NoSuchId)]
    public async Task Without_a_Sportradar_match_the_name_team_and_position_match(
        string? sportsdataId
    )
    {
        var ranked = await RankedAsync(
            FantasyProsStub.Player(1, "ZOE OFALLBACK", sportsdataId, "JAC")
        );

        Assert.Equal("p5", PlayerId(ranked[0]));
    }

    [Fact]
    public async Task A_Sportradar_match_wins_over_the_name()
    {
        var ranked = await RankedAsync(
            FantasyProsStub.Player(1, "Player One", "00000000-0000-4000-8000-00000000000d")
        );

        Assert.Equal("p4", PlayerId(ranked[0]));
    }

    [Theory]
    [InlineData("Player Two", "MIN", "RB")] // p2 is a WR
    [InlineData("Player Four", "MIN", "RB")] // p4 plays for SF
    [InlineData("Twin Namesake", "SF", "RB")] // two players answer to it
    [InlineData("Teamless Runner", "FA", "RB")] // no team to tell namesakes apart
    public async Task A_name_that_does_not_pin_down_one_player_stays_unmatched(
        string name,
        string team,
        string position
    )
    {
        var ranked = await RankedAsync(FantasyProsStub.Player(1, name, NoSuchId, team, position));

        Assert.Null(PlayerId(ranked[0]));
    }

    [Fact]
    public async Task A_name_never_claims_a_player_another_entry_matched_by_Sportradar_id()
    {
        var ranked = await RankedAsync(
            FantasyProsStub.Player(1, "Player Four", NoSuchId),
            FantasyProsStub.Player(2, "Player Four", "00000000-0000-4000-8000-00000000000d")
        );

        Assert.Equal([null, "p4"], ranked.Select(PlayerId));
    }
}
