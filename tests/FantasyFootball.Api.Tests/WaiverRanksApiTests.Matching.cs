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

    [Theory]
    [InlineData("Milt Thirdman III", "p9")] // the catalog has no suffix
    [InlineData("Milt Thirdman, III", "p9")]
    [InlineData("Rex Suffixton", "p10")] // the catalog has the suffix
    [InlineData("REX SUFFIXTON SR.", "p10")] // a different suffix is still only a suffix
    [InlineData("Dup Name", "p11")] // an exact name still beats its suffixed namesake
    [InlineData("Dup Name Jr.", "p12")]
    [InlineData("Iva Junior", "p13")] // a name that is a suffix word is not stripped to nothing
    public async Task A_name_differing_only_by_a_suffix_matches(string name, string playerId)
    {
        var ranked = await RankedAsync(FantasyProsStub.Player(1, name, NoSuchId));

        Assert.Equal(playerId, PlayerId(ranked[0]));
    }

    [Fact]
    public async Task A_suffix_that_leaves_two_players_answering_is_not_guessed()
    {
        // Dup Name and Dup Name Jr. both answer to it once suffixes are ignored.
        var ranked = await RankedAsync(FantasyProsStub.Player(1, "Dup Name II", NoSuchId));

        Assert.Null(PlayerId(ranked[0]));
        Assert.Equal(UnmatchedLeague, Availability(ranked[0], "L1"));
    }

    [Fact]
    public async Task A_suffixed_name_never_claims_a_player_an_earlier_entry_matched()
    {
        var ranked = await RankedAsync(
            FantasyProsStub.Player(1, "Milt Thirdman", NoSuchId),
            FantasyProsStub.Player(2, "Milt Thirdman III", NoSuchId)
        );

        Assert.Equal(["p9", null], ranked.Select(PlayerId));
    }

    [Fact]
    public async Task A_suffixed_name_without_a_team_is_not_matched()
    {
        var ranked = await RankedAsync(
            FantasyProsStub.Player(1, "Milt Thirdman III", NoSuchId, "FA")
        );

        Assert.Null(PlayerId(ranked[0]));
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
